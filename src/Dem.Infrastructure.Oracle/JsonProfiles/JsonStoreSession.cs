using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.JsonProfiles;

/// <summary>Letture e transazioni sulle tabelle dei profili, con gli errori propri di questa parte.</summary>
internal static class JsonStoreSession
{
    private const string TableMissing = "942";

    public static Task<T> QueryAsync<T>(this RegistryGateway gateway, Func<MercurioDbContext, CancellationToken, Task<T>> read, CancellationToken cancellationToken) =>
        TranslateAsync(() => gateway.ReadAsync(read, cancellationToken));

    /// <summary>Tutto o niente: se un passaggio fallisce, la transazione non confermata viene annullata.</summary>
    public static Task<T> TransactionAsync<T>(this RegistryGateway gateway, Func<MercurioDbContext, CancellationToken, Task<T>> write, CancellationToken cancellationToken) =>
        TranslateAsync(() => gateway.ReadAsync(
            async (database, token) =>
            {
                await using var transaction = await database.Database.BeginTransactionAsync(token).ConfigureAwait(false);
                var result = await write(database, token).ConfigureAwait(false);
                await gateway.SaveAsync(token).ConfigureAwait(false);
                await transaction.CommitAsync(token).ConfigureAwait(false);
                return result;
            },
            cancellationToken));

    public static RegistryConstraintException Changed() => new("Un altro utente ha modificato il profilo nel frattempo. Riaprilo e ripeti la modifica.");

    private static async Task<T> TranslateAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed();
        }
        catch (RegistryProcedureException exception) when (exception.OracleCode == TableMissing)
        {
            throw new RegistryProcedureException("Le tabelle dei profili JSON non esistono ancora: va eseguito lo script docs/proposta-tabelle-profili-json-oracle.sql.", TableMissing, exception);
        }
    }
}
