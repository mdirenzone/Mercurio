using System.Globalization;
using System.Security.Claims;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Oracle.ManagedDataAccess.Client;

namespace Dem.Infrastructure.Oracle.Registry;

internal sealed class RegistryGateway(
    MercurioDbContext database,
    IOptions<OracleOptions> options,
    IHttpContextAccessor httpContextAccessor)
{
    public MercurioDbContext Database { get; } = database;

    public async Task<T> ReadAsync<T>(Func<MercurioDbContext, CancellationToken, Task<T>> read, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        try
        {
            return await read(Database, cancellationToken).ConfigureAwait(false);
        }
        catch (OracleException exception)
        {
            throw Map(exception);
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        EnsureConfigured();
        try
        {
            await Database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (FindOracle(exception) is { } oracle)
        {
            throw Map(oracle);
        }
        catch (OracleException exception)
        {
            throw Map(exception);
        }
    }

    public RegistryStamp Stamp()
    {
        var user = httpContextAccessor.HttpContext?.User;
        var name = FirstClaim(
            user,
            user?.Identity?.Name,
            user?.FindFirst(ClaimTypes.Name)?.Value,
            user?.FindFirst("unique_name")?.Value);

        if (string.IsNullOrWhiteSpace(name))
        {
            name = "system";
        }

        var pc = Environment.MachineName;
        return new RegistryStamp(Trim(name, RegistryLimits.AuditUser), Trim(pc, RegistryLimits.AuditUser), DateTime.Now);
    }

    public static void TouchInsert(IMrcAudit row, RegistryStamp stamp)
    {
        row.DataIns = stamp.At;
        row.UserIns = stamp.UserName;
        row.PcIns = stamp.PcName;
        row.Seq = 1;
    }

    public static void TouchUpdate(IMrcAudit row, RegistryStamp stamp)
    {
        row.DataUpd = stamp.At;
        row.UserUpd = stamp.UserName;
        row.PcUpd = stamp.PcName;
        row.Seq = (row.Seq ?? 0) + 1;
    }

    public static void EnsureMutable(bool? isSystem)
    {
        if (isSystem == true)
        {
            throw new RegistryConstraintException("Questa anagrafica è di sistema e non può essere modificata.");
        }
    }

    public static void EnsureCodeAvailable(IEnumerable<string> codes, string code)
    {
        var folded = Fold(code);
        if (codes.Any(existing => Fold(existing) == folded))
        {
            throw new RegistryConstraintException("Il codice è già presente. Non è possibile salvare due record con lo stesso codice.");
        }
    }

    public static string Fold(string code) => code.Trim().ToUpperInvariant();

    public static bool SameCode(string stored, string requested) =>
        string.Equals(stored.Trim(), requested.Trim(), StringComparison.OrdinalIgnoreCase);

    public static bool IsVisible(bool? deleted) => deleted != true;

    private void EnsureConfigured()
    {
        if (!options.Value.IsConfigured)
        {
            throw new RegistryStoreUnavailableException();
        }
    }

    private Exception Map(OracleException exception)
    {
        var blocked = ConstraintDetail(exception);
        if (blocked is not null)
        {
            throw new RegistryConstraintException(blocked);
        }

        return new RegistryProcedureException(
            PublicMessage(exception),
            exception.Number.ToString(CultureInfo.InvariantCulture),
            exception);
    }

    private string PublicMessage(OracleException exception)
    {
        var message = exception.Message?.Trim();
        var connectionString = options.Value.ConnectionString;
        if (string.IsNullOrWhiteSpace(message)
            || (!string.IsNullOrWhiteSpace(connectionString)
                && message.Contains(connectionString, StringComparison.Ordinal)))
        {
            return $"Errore Oracle ORA-{exception.Number}.";
        }

        return message;
    }

    private static string? ConstraintDetail(OracleException exception)
    {
        var message = exception.Message ?? "";
        return exception.Number switch
        {
            1 => UniqueConflict(message),
            2291 => ParentMissing(message),
            2292 => ChildBlocks(message),
            1400 or 1407 => NullBlocked(message),
            _ => null,
        };
    }

    private static string UniqueConflict(string message)
    {
        if (message.Contains("UX_MRC_UTENTI_USERID", StringComparison.OrdinalIgnoreCase))
        {
            return "Lo UserID è già presente. Non è possibile salvare due utenti con lo stesso UserID.";
        }

        if (message.Contains("UX_MRC_UTENTISTABILIMENTI_PAIR", StringComparison.OrdinalIgnoreCase)
            || message.Contains("UX_MRC_UTENTIATTORI_PAIR", StringComparison.OrdinalIgnoreCase)
            || message.Contains("UX_MRC_UTENTIFLUSSI_PAIR", StringComparison.OrdinalIgnoreCase)
            || message.Contains("UX_MRC_UTENTISTABILIMENTIATTORI_PAIR", StringComparison.OrdinalIgnoreCase))
        {
            return "Questa associazione è già presente.";
        }

        if (message.Contains("ATTORISTABILIMENTI", StringComparison.OrdinalIgnoreCase))
        {
            return "Questa associazione tra attore e stabilimento è già presente. Ogni stabilimento può essere legato una sola volta allo stesso attore.";
        }

        if (message.Contains("UK_MRC_CONFIGURAZIONI_KEY", StringComparison.OrdinalIgnoreCase))
        {
            return "La chiave di configurazione è già presente.";
        }

        if (message.Contains("UK_MRC_CONTATORI_CHIAVE", StringComparison.OrdinalIgnoreCase))
        {
            return "Esiste già un contatore per questo stabilimento, attore e tipo documento.";
        }

        if (message.Contains("UX_MRC_JSONPROFILI_NAME", StringComparison.OrdinalIgnoreCase))
        {
            return "Esiste già un profilo JSON con questo nome.";
        }

        if (message.Contains("MRC_JSONVERSIONI", StringComparison.OrdinalIgnoreCase))
        {
            return "Un altro utente ha modificato il profilo nel frattempo. Riaprilo e ripeti la modifica.";
        }

        if (message.Contains("UX_MRC_JSONCONTRATTI_DOC", StringComparison.OrdinalIgnoreCase))
        {
            return "Questo contratto è già presente.";
        }

        return "Il codice è già presente. Non è possibile salvare due record con lo stesso codice.";
    }

    private static string ParentMissing(string message)
    {
        if (message.Contains("FK_MRC_UTENTIREGOLE_REGOLE", StringComparison.OrdinalIgnoreCase))
        {
            return "La regola indicata non esiste.";
        }

        if (message.Contains("FK_MRC_UTENTISTABILIMENTI_UTENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTIATTORI_UTENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTIFLUSSI_UTENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTISTABILIMENTIATTORI_UTENTI", StringComparison.OrdinalIgnoreCase))
        {
            return "L'associazione fa riferimento a un utente che non esiste.";
        }

        if (message.Contains("FK_MRC_UTENTISTABILIMENTI_STABILIMENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTISTABILIMENTIATTORI_STABILIMENTI", StringComparison.OrdinalIgnoreCase))
        {
            return "L'associazione fa riferimento a uno stabilimento che non esiste.";
        }

        if (message.Contains("FK_MRC_UTENTIATTORI_ATTORI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTISTABILIMENTIATTORI_ATTORI", StringComparison.OrdinalIgnoreCase))
        {
            return "L'associazione fa riferimento a un attore che non esiste.";
        }

        if (message.Contains("FK_MRC_STABILIMENTI_COMPAGNIE", StringComparison.OrdinalIgnoreCase))
        {
            return "Lo stabilimento fa riferimento a un'azienda che non esiste.";
        }

        if (message.Contains("FK_MRC_ATTORI_COMPAGNIE", StringComparison.OrdinalIgnoreCase))
        {
            return "L'attore fa riferimento a un'azienda che non esiste.";
        }

        if (message.Contains("FK_MRC_ATTORISTABILIMENTI_ATTORI", StringComparison.OrdinalIgnoreCase))
        {
            return "L'associazione fa riferimento a un attore che non esiste.";
        }

        if (message.Contains("FK_MRC_ATTORISTABILIMENTI_STABILIMENTI", StringComparison.OrdinalIgnoreCase))
        {
            return "L'associazione fa riferimento a uno stabilimento che non esiste.";
        }

        if (message.Contains("FK_MRC_CONTATORI_ATTORI", StringComparison.OrdinalIgnoreCase))
        {
            return "Il contatore fa riferimento a un attore che non esiste.";
        }

        if (message.Contains("FK_MRC_CONTATORI_TIPIDOCUMENTO", StringComparison.OrdinalIgnoreCase))
        {
            return "Il contatore fa riferimento a un tipo documento che non esiste.";
        }

        if (message.Contains("FK_MRC_JSONPROFILI_SCHEMI", StringComparison.OrdinalIgnoreCase))
        {
            return "Il profilo fa riferimento a uno schema che non esiste.";
        }

        if (message.Contains("FK_MRC_JSONVERSIONI_CONTRATTI", StringComparison.OrdinalIgnoreCase))
        {
            return "Il profilo fa riferimento a un contratto che non esiste.";
        }

        return "Il collegamento punta a un dato che non esiste più.";
    }

    private static string ChildBlocks(string message)
    {
        if (message.Contains("FK_MRC_UTENTIREGOLE_REGOLE", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTISTABILIMENTI_UTENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTIATTORI_UTENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTIFLUSSI_UTENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTISTABILIMENTIATTORI_UTENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTISTABILIMENTI_STABILIMENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTIATTORI_ATTORI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTISTABILIMENTIATTORI_STABILIMENTI", StringComparison.OrdinalIgnoreCase)
            || message.Contains("FK_MRC_UTENTISTABILIMENTIATTORI_ATTORI", StringComparison.OrdinalIgnoreCase))
        {
            return "Non è possibile procedere: l'elemento è ancora collegato a utenti, regole, stabilimenti, attori o flussi.";
        }

        if (message.Contains("FK_MRC_STABILIMENTI_COMPAGNIE", StringComparison.OrdinalIgnoreCase))
        {
            return "Non è possibile procedere: esistono stabilimenti collegati a questa azienda.";
        }

        if (message.Contains("FK_MRC_ATTORI_COMPAGNIE", StringComparison.OrdinalIgnoreCase))
        {
            return "Non è possibile procedere: esistono attori collegati a questa azienda.";
        }

        if (message.Contains("FK_MRC_ATTORISTABILIMENTI_ATTORI", StringComparison.OrdinalIgnoreCase))
        {
            return "Non è possibile procedere: l'attore è associato a uno o più stabilimenti.";
        }

        if (message.Contains("FK_MRC_ATTORISTABILIMENTI_STABILIMENTI", StringComparison.OrdinalIgnoreCase))
        {
            return "Non è possibile procedere: lo stabilimento è associato a uno o più attori.";
        }

        if (message.Contains("FK_MRC_CONTATORI_ATTORI", StringComparison.OrdinalIgnoreCase))
        {
            return "Non è possibile procedere: esistono contatori collegati a questo attore.";
        }

        if (message.Contains("FK_MRC_CONTATORI_TIPIDOCUMENTO", StringComparison.OrdinalIgnoreCase))
        {
            return "Non è possibile procedere: esistono contatori collegati a questo tipo documento.";
        }

        return "Non è possibile procedere: altri dati dipendono da questo record.";
    }

    private static string NullBlocked(string message)
    {
        if (message.Contains("_CODE", StringComparison.OrdinalIgnoreCase))
        {
            return "Il codice è obbligatorio.";
        }

        if (message.Contains("_DESCRIPTION", StringComparison.OrdinalIgnoreCase))
        {
            return "La descrizione è obbligatoria.";
        }

        if (message.Contains("TDOC_ID_CATEGORY", StringComparison.OrdinalIgnoreCase))
        {
            return "La categoria del tipo documento è obbligatoria.";
        }

        if (message.Contains("ATTSTB_ID_ACTOR", StringComparison.OrdinalIgnoreCase))
        {
            return "L'attore è obbligatorio.";
        }

        if (message.Contains("UTE_USERID", StringComparison.OrdinalIgnoreCase))
        {
            return "Lo UserID è obbligatorio.";
        }

        if (message.Contains("UTE_USERNAME", StringComparison.OrdinalIgnoreCase))
        {
            return "Il nome è obbligatorio.";
        }

        if (message.Contains("CFG_KEY", StringComparison.OrdinalIgnoreCase))
        {
            return "La chiave di configurazione è obbligatoria.";
        }

        if (message.Contains("CFG_SORT", StringComparison.OrdinalIgnoreCase))
        {
            return "L'ordine della configurazione è obbligatorio.";
        }

        if (message.Contains("CNT_ID_PLANT", StringComparison.OrdinalIgnoreCase))
        {
            return "Lo stabilimento del contatore è obbligatorio.";
        }

        if (message.Contains("CNT_ID_ACTOR", StringComparison.OrdinalIgnoreCase))
        {
            return "L'attore del contatore è obbligatorio.";
        }

        if (message.Contains("CNT_ID_DOC_TYPE", StringComparison.OrdinalIgnoreCase))
        {
            return "Il tipo documento del contatore è obbligatorio.";
        }

        if (message.Contains("CNT_PROGR", StringComparison.OrdinalIgnoreCase))
        {
            return "Il progressivo del contatore è obbligatorio.";
        }

        return "Un campo obbligatorio non è valorizzato.";
    }

    private static OracleException? FindOracle(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is OracleException oracle)
            {
                return oracle;
            }
        }

        return null;
    }

    private static string? FirstClaim(ClaimsPrincipal? user, params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string Trim(string value, int max) =>
        value.Length <= max ? value : value[..max];
}

internal readonly record struct RegistryStamp(string UserName, string PcName, DateTime At);
