using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Oracle.ManagedDataAccess.Client;

namespace Dem.Infrastructure.Oracle;

public enum OracleHealthStatus
{
    NotConfigured,
    Reachable,
    Unreachable,
}

public sealed class OracleHealthProbe(
    IOptions<OracleOptions> options,
    ILogger<OracleHealthProbe> logger)
{
    public async Task<OracleHealthStatus> CheckAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.IsConfigured)
        {
            return OracleHealthStatus.NotConfigured;
        }

        try
        {
            await using var connection = new OracleConnection(options.Value.ConnectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return OracleHealthStatus.Reachable;
        }
        catch (Exception exception) when (exception is OracleException or InvalidOperationException or ArgumentException)
        {
            logger.LogWarning(
                "Connessione Oracle non raggiungibile ({ExceptionType})",
                exception.GetType().Name);
            return OracleHealthStatus.Unreachable;
        }
    }
}
