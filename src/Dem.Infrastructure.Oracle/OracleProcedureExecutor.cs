using System.Data;
using System.Globalization;
using Dem.Anagrafiche.Registry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;

namespace Dem.Infrastructure.Oracle;

public sealed class OracleProcedureExecutor(
    IOptions<OracleOptions> options,
    IOptions<ConsoleRuntimeOptions> runtime,
    ILogger<OracleProcedureExecutor> logger)
{
    private readonly OracleOptions _options = options.Value;
    private readonly ConsoleRuntimeOptions _runtime = runtime.Value;

    public Task PendingAsync(string? procedureName, string operation, CancellationToken cancellationToken)
    {
        Gate(procedureName, operation);
        cancellationToken.ThrowIfCancellationRequested();
        throw new ProcedureContractMissingException(
            $"{operation}: il nome «{procedureName}» è indicato, ma i parametri non sono ancora mappati.");
    }

    public Task<T> PendingAsync<T>(string? procedureName, string operation, CancellationToken cancellationToken)
    {
        Gate(procedureName, operation);
        cancellationToken.ThrowIfCancellationRequested();
        throw new ProcedureContractMissingException(
            $"{operation}: il nome «{procedureName}» è indicato, ma i parametri non sono ancora mappati.");
    }

    public async Task ExecuteAsync(
        string procedureName,
        Action<OracleCommand> bind,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(procedureName);
        RejectRealExecution();
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = CreateCommand(connection, procedureName);
        bind(command);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OracleException exception)
        {
            throw Map(procedureName, exception);
        }
    }

    public async Task<IReadOnlyList<T>> QueryRefCursorAsync<T>(
        string procedureName,
        string cursorParameterName,
        Action<OracleCommand> bind,
        Func<OracleDataReader, T> map,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(procedureName);
        ArgumentException.ThrowIfNullOrWhiteSpace(cursorParameterName);
        RejectRealExecution();

        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = CreateCommand(connection, procedureName);
        bind(command);

        var cursor = new OracleParameter(cursorParameterName, OracleDbType.RefCursor)
        {
            Direction = ParameterDirection.Output,
        };
        command.Parameters.Add(cursor);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OracleException exception)
        {
            throw Map(procedureName, exception);
        }

        if (cursor.Value is not OracleRefCursor refCursor)
        {
            throw new RegistryProcedureException(
                $"La procedura {procedureName} non ha restituito un cursore.",
                oracleCode: null,
                innerException: null);
        }

        using (refCursor)
        {
            await using var reader = refCursor.GetDataReader();
            var rows = new List<T>();
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                rows.Add(map(reader));
            }

            return rows;
        }
    }

    private static void Gate(string? procedureName, string operation)
    {
        if (string.IsNullOrWhiteSpace(procedureName))
        {
            throw new ProcedureContractMissingException(operation);
        }
    }

    private void RejectRealExecution()
    {
        if (!_runtime.AllowRealExecution)
        {
            throw new RegistryConstraintException("L'esecuzione reale è disabilitata.");
        }
    }

    private async Task<OracleConnection> OpenAsync(CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
        {
            throw new ProcedureContractMissingException(
                "connessione Oracle. Valorizzare Oracle:ConnectionString nei user secrets, senza scriverla nel repository.");
        }

        var connection = new OracleConnection(_options.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch (OracleException exception)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw Map("apertura connessione", exception);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static OracleCommand CreateCommand(OracleConnection connection, string procedureName)
    {
        var command = connection.CreateCommand();
        command.CommandType = CommandType.StoredProcedure;
        command.CommandText = procedureName;
        command.BindByName = true;
        return command;
    }

    private RegistryProcedureException Map(string procedureName, OracleException exception)
    {
        logger.LogWarning(
            "Procedura {Procedure} fallita con ORA-{Number}",
            procedureName,
            exception.Number);

        return new RegistryProcedureException(
            PublicMessage(exception),
            exception.Number.ToString(CultureInfo.InvariantCulture),
            exception);
    }

    private string PublicMessage(OracleException exception)
    {
        var message = exception.Message?.Trim();
        if (string.IsNullOrWhiteSpace(message))
        {
            return $"Errore Oracle ORA-{exception.Number}.";
        }

        if (!string.IsNullOrWhiteSpace(_options.ConnectionString)
            && message.Contains(_options.ConnectionString, StringComparison.Ordinal))
        {
            return $"Errore Oracle ORA-{exception.Number}.";
        }

        return message;
    }
}
