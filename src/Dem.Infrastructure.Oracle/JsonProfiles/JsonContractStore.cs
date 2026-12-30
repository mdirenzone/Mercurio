using Dem.Anagrafiche.JsonProfiles;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.JsonProfiles;

internal sealed class JsonContractStore(RegistryGateway gateway) : IJsonContractStore
{
    public Task<IReadOnlyList<JsonContractSummary>> ListAsync(CancellationToken cancellationToken) =>
        gateway.QueryAsync<IReadOnlyList<JsonContractSummary>>(
            async (database, token) => await database.JsonContratti.AsNoTracking()
                .Where(row => row.Deleted != true)
                .OrderBy(row => row.Name).ThenByDescending(row => row.Id)
                .Select(row => new JsonContractSummary(row.Id, row.Name, row.Version, row.Fingerprint, row.DataIns, row.UserIns))
                .ToListAsync(token).ConfigureAwait(false),
            cancellationToken);

    public Task<JsonStoredContract?> FindAsync(int id, CancellationToken cancellationToken) =>
        gateway.QueryAsync(
            async (database, token) =>
            {
                var row = await database.JsonContratti.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false);
                return row is null ? null : new JsonStoredContract(new JsonContractSummary(row.Id, row.Name, row.Version, row.Fingerprint, row.DataIns, row.UserIns), row.Document);
            },
            cancellationToken);

    public Task<int> AddAsync(string name, string? version, byte[] document, string fingerprint, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                var row = new MrcJsonContratto { Name = name, Version = version, Document = document, Fingerprint = fingerprint, Active = true, Deleted = false, Hidden = false, IsSystem = false };
                RegistryGateway.TouchInsert(row, gateway.Stamp());
                database.JsonContratti.Add(row);
                await gateway.SaveAsync(token).ConfigureAwait(false);
                return row.Id;
            },
            cancellationToken);

    public Task<IReadOnlyList<string>> UsedByAsync(int id, CancellationToken cancellationToken) =>
        gateway.QueryAsync<IReadOnlyList<string>>(
            async (database, token) => await UsedBy(database, id).ToListAsync(token).ConfigureAwait(false),
            cancellationToken);

    public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
        gateway.TransactionAsync(
            async (database, token) =>
            {
                var row = await database.JsonContratti.FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false)
                    ?? throw new RegistryNotFoundException("Contratto non trovato", "Nessun contratto corrisponde all'id richiesto.");
                RegistryGateway.EnsureMutable(row.IsSystem);
                row.Deleted = true;
                RegistryGateway.TouchUpdate(row, gateway.Stamp());
                return 0;
            },
            cancellationToken);

    internal static IQueryable<string> UsedBy(MercurioDbContext database, int id) =>
        (from version in database.JsonVersioni
         where version.ContractId == id
         join profile in database.JsonProfili on version.ProfileId equals profile.Id
         where profile.Deleted != true
         select profile.Name).Distinct().OrderBy(name => name);
}
