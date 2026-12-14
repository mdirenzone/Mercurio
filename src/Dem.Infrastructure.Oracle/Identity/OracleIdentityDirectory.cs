using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;

namespace Dem.Infrastructure.Oracle.Identity;

/// <summary>
/// Accesso allo stesso archivio ASP.NET Identity usato da HumanWare: verifica password,
/// lockout e claim di ruolo/policy. Non passa dalle procedure DEM.
/// </summary>
public sealed class OracleIdentityDirectory(
    IOptions<IdentityStoreOptions> options,
    ILogger<OracleIdentityDirectory> logger) : IIdentityDirectory
{
    private const int MaxFailedAccessAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);

    private readonly PasswordHasher<DirectoryUser> _hasher = new();
    private readonly SemaphoreSlim _catalogGate = new(1, 1);
    private Catalog? _catalog;

    public async Task<IdentitySignInResult> PasswordSignInAsync(
        string userName,
        string password,
        CancellationToken cancellationToken)
    {
        var connectionString = NormalizeConnectionString(options.Value.ConnectionString);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return IdentitySignInResult.Unavailable("Archivio utenti non configurato.");
        }

        try
        {
            await using var connection = new OracleConnection(connectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var catalog = await GetCatalogAsync(connection, cancellationToken).ConfigureAwait(false);
            if (catalog.Users is null
                || !catalog.Users.Has("ID")
                || !catalog.Users.Has("USERNAME")
                || !catalog.Users.Has("PASSWORDHASH"))
            {
                return IdentitySignInResult.Unavailable("Archivio utenti non trovato.");
            }

            var stored = await FindUserAsync(connection, catalog.Users, userName, cancellationToken).ConfigureAwait(false);
            if (stored is null || string.IsNullOrEmpty(stored.PasswordHash))
            {
                return IdentitySignInResult.Failed("Credenziali non valide.");
            }

            if (stored.LockoutEnabled && stored.LockoutEnd is { } lockoutEnd && lockoutEnd >= DateTimeOffset.UtcNow)
            {
                return IdentitySignInResult.Locked("Account bloccato.");
            }

            var profile = stored.Profile;
            var verification = _hasher.VerifyHashedPassword(profile, stored.PasswordHash, password);
            var passwordOk = verification is PasswordVerificationResult.Success
                or PasswordVerificationResult.SuccessRehashNeeded;
            if (!passwordOk)
            {
                var locked = await RegisterFailureAsync(connection, catalog.Users, stored, cancellationToken)
                    .ConfigureAwait(false);
                return locked
                    ? IdentitySignInResult.Locked("Account bloccato.")
                    : IdentitySignInResult.Failed("Credenziali non valide.");
            }

            if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            {
                await TryUpdateHashAsync(
                    connection,
                    catalog.Users,
                    stored.Id,
                    _hasher.HashPassword(profile, password),
                    cancellationToken).ConfigureAwait(false);
            }

            await TryResetFailuresAsync(connection, catalog.Users, stored, cancellationToken).ConfigureAwait(false);

            if (stored.TwoFactorEnabled)
            {
                return IdentitySignInResult.Failed("Credenziali non valide.");
            }

            var roles = await LoadRolesAsync(connection, catalog, stored.Id, cancellationToken).ConfigureAwait(false);
            var policies = await LoadClaimRowsAsync(
                connection,
                catalog.Policies,
                "IDASPNETUSER",
                stored.Id,
                cancellationToken).ConfigureAwait(false);
            var contexts = await LoadClaimRowsAsync(
                connection,
                catalog.Contexts,
                "ASPNETUSERID",
                stored.Id,
                cancellationToken).ConfigureAwait(false);

            return IdentitySignInResult.Success(profile, roles, policies, contexts);
        }
        catch (OracleException exception)
        {
            logger.LogWarning("Accesso utenti fallito con ORA-{Number}.", exception.Number);
            var message = exception.Number is 904 or 942
                ? "Archivio utenti non trovato."
                : "Archivio utenti non raggiungibile.";
            return IdentitySignInResult.Unavailable(message);
        }
    }

    private async Task<Catalog> GetCatalogAsync(OracleConnection connection, CancellationToken cancellationToken)
    {
        if (_catalog is not null)
        {
            return _catalog;
        }

        await _catalogGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_catalog is not null)
            {
                return _catalog;
            }

            var catalog = new Catalog(
                await ResolveAsync(connection, "ASPNETUSERS", cancellationToken).ConfigureAwait(false),
                await ResolveAsync(connection, "ASPNETROLES", cancellationToken).ConfigureAwait(false),
                await ResolveAsync(connection, "ASPNETUSERROLES", cancellationToken).ConfigureAwait(false),
                await ResolveAsync(connection, "V_USER_POLICIES", cancellationToken).ConfigureAwait(false),
                await ResolveAsync(connection, "V_USER_CTX_FROM_POLICIES_V2", cancellationToken).ConfigureAwait(false));

            logger.LogInformation(
                "Archivio utenti: utenti {Users}, ruoli {Roles}, policy {Policies}.",
                catalog.Users?.Name ?? "-",
                catalog.Roles?.Name ?? "-",
                catalog.Policies?.Name ?? "-");

            _catalog = catalog;
            return catalog;
        }
        finally
        {
            _catalogGate.Release();
        }
    }

    private static async Task<StoredUser?> FindUserAsync(
        OracleConnection connection,
        DbObject users,
        string userName,
        CancellationToken cancellationToken)
    {
        var normalized = userName.Normalize().ToUpperInvariant();
        var where = users.Has("NORMALIZEDUSERNAME")
            ? $"{Quote(users.Col("NORMALIZEDUSERNAME"))} = :normalizedUserName"
            : $"UPPER({Quote(users.Col("USERNAME"))}) = :normalizedUserName";

        var sql = $"""
            SELECT {Quote(users.Col("ID"))},
                   {Quote(users.Col("USERNAME"))},
                   {Quote(users.Col("PASSWORDHASH"))},
                   {(users.Has("BUSINESSNAME") ? Quote(users.Col("BUSINESSNAME")) : "NULL")},
                   {(users.Has("LOCKOUTEND") ? Quote(users.Col("LOCKOUTEND")) : "NULL")},
                   {(users.Has("LOCKOUTENABLED") ? Quote(users.Col("LOCKOUTENABLED")) : "0")},
                   {(users.Has("ACCESSFAILEDCOUNT") ? Quote(users.Col("ACCESSFAILEDCOUNT")) : "0")},
                   {(users.Has("TWOFACTORENABLED") ? Quote(users.Col("TWOFACTORENABLED")) : "0")}
            FROM {Quote(users.Name)}
            WHERE {where}
            FETCH FIRST 1 ROW ONLY
            """;

        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = sql;
        command.Parameters.Add(new OracleParameter("normalizedUserName", OracleDbType.NVarchar2, 256)
        {
            Value = normalized,
        });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var name = ReadString(reader.GetValue(1));
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return new StoredUser(
            ReadInt64(reader.GetValue(0)),
            name,
            ReadString(reader.GetValue(3)),
            ReadString(reader.GetValue(2)) ?? "",
            ReadBool(reader.GetValue(5)),
            ReadTimestamp(reader.GetValue(4)),
            (int)Math.Clamp(ReadInt64(reader.IsDBNull(6) ? 0 : reader.GetValue(6)), 0, int.MaxValue),
            ReadBool(reader.GetValue(7)));
    }

    private async Task<bool> RegisterFailureAsync(
        OracleConnection connection,
        DbObject users,
        StoredUser user,
        CancellationToken cancellationToken)
    {
        if (!users.Has("ACCESSFAILEDCOUNT") || !users.Has("ID"))
        {
            return false;
        }

        var next = user.AccessFailedCount + 1;
        var lockOut = next >= MaxFailedAccessAttempts && users.Has("LOCKOUTEND");
        var assignments = new List<string> { $"{Quote(users.Col("ACCESSFAILEDCOUNT"))} = :accessFailedCount" };
        if (lockOut)
        {
            assignments.Add($"{Quote(users.Col("LOCKOUTEND"))} = :lockoutEnd");
        }

        var sql = $"""
            UPDATE {Quote(users.Name)}
            SET {string.Join(", ", assignments)}
            WHERE {Quote(users.Col("ID"))} = :id
            """;

        try
        {
            await using var command = connection.CreateCommand();
            command.BindByName = true;
            command.CommandText = sql;
            command.Parameters.Add(new OracleParameter("accessFailedCount", OracleDbType.Int32)
            {
                Value = lockOut ? 0 : next,
            });
            if (lockOut)
            {
                command.Parameters.Add(new OracleParameter("lockoutEnd", OracleDbType.TimeStamp)
                {
                    Value = DateTime.UtcNow.Add(LockoutDuration),
                });
            }

            command.Parameters.Add(new OracleParameter("id", OracleDbType.Int64) { Value = user.Id });
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OracleException exception)
        {
            logger.LogWarning("Aggiornamento lockout non riuscito, ORA-{Number}.", exception.Number);
            return false;
        }

        return lockOut && user.LockoutEnabled;
    }

    private async Task TryResetFailuresAsync(
        OracleConnection connection,
        DbObject users,
        StoredUser user,
        CancellationToken cancellationToken)
    {
        if (user.AccessFailedCount == 0 || !users.Has("ACCESSFAILEDCOUNT"))
        {
            return;
        }

        var sql = $"""
            UPDATE {Quote(users.Name)}
            SET {Quote(users.Col("ACCESSFAILEDCOUNT"))} = 0
            WHERE {Quote(users.Col("ID"))} = :id
            """;

        try
        {
            await using var command = connection.CreateCommand();
            command.BindByName = true;
            command.CommandText = sql;
            command.Parameters.Add(new OracleParameter("id", OracleDbType.Int64) { Value = user.Id });
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OracleException exception)
        {
            logger.LogWarning("Azzeramento tentativi non riuscito, ORA-{Number}.", exception.Number);
        }
    }

    private async Task TryUpdateHashAsync(
        OracleConnection connection,
        DbObject users,
        long id,
        string hash,
        CancellationToken cancellationToken)
    {
        var sql = $"""
            UPDATE {Quote(users.Name)}
            SET {Quote(users.Col("PASSWORDHASH"))} = :passwordHash
            WHERE {Quote(users.Col("ID"))} = :id
            """;

        try
        {
            await using var command = connection.CreateCommand();
            command.BindByName = true;
            command.CommandText = sql;
            command.Parameters.Add(new OracleParameter("passwordHash", OracleDbType.NVarchar2, 4000) { Value = hash });
            command.Parameters.Add(new OracleParameter("id", OracleDbType.Int64) { Value = id });
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OracleException exception)
        {
            logger.LogWarning("Aggiornamento hash password non riuscito, ORA-{Number}.", exception.Number);
        }
    }

    private static async Task<IReadOnlyList<string>> LoadRolesAsync(
        OracleConnection connection,
        Catalog catalog,
        long userId,
        CancellationToken cancellationToken)
    {
        if (catalog.Roles is null
            || catalog.UserRoles is null
            || !catalog.Roles.Has("ID")
            || !catalog.Roles.Has("NAME")
            || !catalog.UserRoles.Has("USERID")
            || !catalog.UserRoles.Has("ROLEID"))
        {
            return [];
        }

        var sql = $"""
            SELECT r.{Quote(catalog.Roles.Col("NAME"))}
            FROM {Quote(catalog.UserRoles.Name)} ur
            JOIN {Quote(catalog.Roles.Name)} r
              ON r.{Quote(catalog.Roles.Col("ID"))} = ur.{Quote(catalog.UserRoles.Col("ROLEID"))}
            WHERE ur.{Quote(catalog.UserRoles.Col("USERID"))} = :userId
            """;

        var roles = new List<string>();
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = sql;
        command.Parameters.Add(new OracleParameter("userId", OracleDbType.Int64) { Value = userId });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var role = ReadString(reader.GetValue(0));
            if (!string.IsNullOrWhiteSpace(role))
            {
                roles.Add(role);
            }
        }

        return roles;
    }

    private static async Task<string> LoadClaimRowsAsync(
        OracleConnection connection,
        DbObject? source,
        string userColumn,
        long userId,
        CancellationToken cancellationToken)
    {
        if (source is null || !source.Has(userColumn))
        {
            return "[]";
        }

        var sql = $"""
            SELECT *
            FROM {Quote(source.Name)}
            WHERE {Quote(source.Col(userColumn))} = :userId
            """;

        var rows = new List<Dictionary<string, object?>>();
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = sql;
        command.Parameters.Add(new OracleParameter("userId", OracleDbType.Int64) { Value = userId });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var row = new Dictionary<string, object?>(StringComparer.Ordinal);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : JsonValue(reader.GetValue(i));
            }

            rows.Add(row);
        }

        return JsonSerializer.Serialize(rows);
    }

    private static async Task<DbObject?> ResolveAsync(
        OracleConnection connection,
        string objectName,
        CancellationToken cancellationToken)
    {
        var local = await ScalarAsync(
            connection,
            """
            SELECT object_name
            FROM user_objects
            WHERE object_type IN ('TABLE', 'VIEW')
              AND UPPER(object_name) = :objectName
            FETCH FIRST 1 ROW ONLY
            """,
            cancellationToken,
            new OracleParameter("objectName", OracleDbType.Varchar2, 128) { Value = objectName }).ConfigureAwait(false);

        if (local is not null)
        {
            var columns = await ColumnNamesAsync(
                connection,
                """
                SELECT column_name
                FROM user_tab_columns
                WHERE table_name = :tableName
                """,
                cancellationToken,
                new OracleParameter("tableName", OracleDbType.Varchar2, 128) { Value = local }).ConfigureAwait(false);
            return columns.Count == 0 ? null : new DbObject(local, columns);
        }

        string? synonym = null;
        string? owner = null;
        string? target = null;
        try
        {
            await using var command = connection.CreateCommand();
            command.BindByName = true;
            command.CommandText = """
                SELECT synonym_name, table_owner, table_name
                FROM all_synonyms
                WHERE UPPER(synonym_name) = :objectName
                  AND owner IN (SYS_CONTEXT('USERENV', 'SESSION_USER'), 'PUBLIC')
                ORDER BY CASE WHEN owner = 'PUBLIC' THEN 1 ELSE 0 END
                FETCH FIRST 1 ROW ONLY
                """;
            command.Parameters.Add(new OracleParameter("objectName", OracleDbType.Varchar2, 128) { Value = objectName });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                synonym = ReadString(reader.GetValue(0));
                owner = ReadString(reader.GetValue(1));
                target = ReadString(reader.GetValue(2));
            }
        }
        catch (OracleException exception) when (exception.Number is 904 or 942 or 1031)
        {
            return null;
        }

        if (synonym is null || owner is null || target is null)
        {
            return null;
        }

        var synonymColumns = await ColumnNamesAsync(
            connection,
            """
            SELECT column_name
            FROM all_tab_columns
            WHERE owner = :owner AND table_name = :tableName
            """,
            cancellationToken,
            new OracleParameter("owner", OracleDbType.Varchar2, 128) { Value = owner },
            new OracleParameter("tableName", OracleDbType.Varchar2, 128) { Value = target }).ConfigureAwait(false);

        return synonymColumns.Count == 0 ? null : new DbObject(synonym, synonymColumns);
    }

    private static async Task<string?> ScalarAsync(
        OracleConnection connection,
        string sql,
        CancellationToken cancellationToken,
        params OracleParameter[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = sql;
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(parameter);
        }

        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return value is null or DBNull ? null : ReadString(value);
    }

    private static async Task<Dictionary<string, string>> ColumnNamesAsync(
        OracleConnection connection,
        string sql,
        CancellationToken cancellationToken,
        params OracleParameter[] parameters)
    {
        var columns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.BindByName = true;
        command.CommandText = sql;
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(parameter);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var name = ReadString(reader.GetValue(0));
            if (!string.IsNullOrWhiteSpace(name))
            {
                columns[name.ToUpperInvariant()] = name;
            }
        }

        return columns;
    }

    internal static string NormalizeConnectionString(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "";
        }

        var kept = new List<string>();
        foreach (var part in raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = part[..separator].Trim();
            if (key.Equals("License Key", StringComparison.OrdinalIgnoreCase)
                || key.Equals("Direct", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            kept.Add(part);
        }

        return string.Join(';', kept);
    }

    private static string Quote(string identifier)
    {
        if (identifier.Length is 0 or > 128
            || identifier.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '_' or '$' or '#')))
        {
            throw new InvalidOperationException("Identificatore Oracle non utilizzabile.");
        }

        return "\"" + identifier + "\"";
    }

    private static long ReadInt64(object value)
    {
        if (value is OracleDecimal decimalValue)
        {
            return decimalValue.IsNull ? 0 : decimalValue.ToInt64();
        }

        return Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    private static bool ReadBool(object value)
    {
        if (value is null or DBNull)
        {
            return false;
        }

        if (value is bool boolean)
        {
            return boolean;
        }

        if (value is string text)
        {
            return text.Equals("Y", StringComparison.OrdinalIgnoreCase)
                || text.Equals("T", StringComparison.OrdinalIgnoreCase)
                || text == "1";
        }

        try
        {
            return ReadInt64(value) != 0;
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException)
        {
            return false;
        }
    }

    private static string? ReadString(object value)
    {
        if (value is null or DBNull)
        {
            return null;
        }

        if (value is OracleString oracleString)
        {
            return oracleString.IsNull ? null : oracleString.Value;
        }

        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static DateTimeOffset? ReadTimestamp(object value)
    {
        if (value is null or DBNull)
        {
            return null;
        }

        if (value is DateTimeOffset offset)
        {
            return offset;
        }

        if (value is DateTime dateTime)
        {
            var kind = dateTime.Kind == DateTimeKind.Unspecified ? DateTimeKind.Utc : dateTime.Kind;
            return new DateTimeOffset(DateTime.SpecifyKind(dateTime, kind));
        }

        if (value is OracleTimeStamp timeStamp)
        {
            return timeStamp.IsNull ? null : new DateTimeOffset(DateTime.SpecifyKind(timeStamp.Value, DateTimeKind.Utc));
        }

        if (value is OracleTimeStampTZ timeStampTz)
        {
            return timeStampTz.IsNull ? null : timeStampTz.Value;
        }

        if (value is OracleTimeStampLTZ timeStampLtz)
        {
            return timeStampLtz.IsNull ? null : new DateTimeOffset(DateTime.SpecifyKind(timeStampLtz.Value, DateTimeKind.Utc));
        }

        if (value is OracleDate oracleDate)
        {
            return oracleDate.IsNull ? null : new DateTimeOffset(DateTime.SpecifyKind(oracleDate.Value, DateTimeKind.Utc));
        }

        return null;
    }

    private static object? JsonValue(object value)
    {
        switch (value)
        {
            case null or DBNull:
                return null;
            case OracleDecimal decimalValue when decimalValue.IsNull:
                return null;
            case OracleDecimal decimalValue:
                return decimalValue.IsInt ? decimalValue.ToInt64() : (double)decimalValue.Value;
            case OracleString oracleString:
                return oracleString.IsNull ? null : oracleString.Value;
            case OracleDate oracleDate:
                return oracleDate.IsNull ? null : oracleDate.Value;
            case OracleTimeStamp timeStamp:
                return timeStamp.IsNull ? null : timeStamp.Value;
            case bool or string or int or long or double or decimal or DateTime or DateTimeOffset:
                return value;
            default:
                return Convert.ToString(value, CultureInfo.InvariantCulture);
        }
    }

    private sealed record StoredUser(
        long Id,
        string UserName,
        string? BusinessName,
        string PasswordHash,
        bool LockoutEnabled,
        DateTimeOffset? LockoutEnd,
        int AccessFailedCount,
        bool TwoFactorEnabled)
    {
        public DirectoryUser Profile => new(Id, UserName, BusinessName);
    }

    private sealed record DbObject(string Name, IReadOnlyDictionary<string, string> Columns)
    {
        public bool Has(string column) => Columns.ContainsKey(column);

        public string Col(string column) => Columns[column];
    }

    private sealed record Catalog(
        DbObject? Users,
        DbObject? Roles,
        DbObject? UserRoles,
        DbObject? Policies,
        DbObject? Contexts);
}
