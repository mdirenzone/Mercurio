using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Catalog;

internal sealed class CounterProcedures(RegistryGateway gateway) : ICounterProcedures
{
    public Task<IReadOnlyList<CounterRow>> ListAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var rows = await database.Contatori.AsNoTracking().Where(row => row.Deleted != true).OrderBy(row => row.Id).ToListAsync(token).ConfigureAwait(false);
            var plants = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var actors = await database.Attori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var documents = await database.TipiDocumento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var plantById = plants.ToDictionary(row => row.Id);
            var actorById = actors.ToDictionary(row => row.Id);
            var documentById = documents.ToDictionary(row => row.Id);
            return (IReadOnlyList<CounterRow>)rows.Select(row =>
            {
                var plant = PlantLabel(plantById.GetValueOrDefault(row.PlantId));
                var actor = ActorLabel(actorById.GetValueOrDefault(row.ActorId));
                var document = DocumentLabel(documentById.GetValueOrDefault(row.DocTypeId));
                return new CounterRow(
                    row.Id,
                    row.PlantId,
                    row.ActorId,
                    row.DocTypeId,
                    plant.Label,
                    actor.Label,
                    document.Label,
                    row.Progressive,
                    plant.Inactive,
                    actor.Inactive,
                    document.Inactive);
            }).ToList();
        }, cancellationToken);

    public async Task UpdateAsync(int id, int progressive, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            async (database, token) => await database.Contatori.FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            throw new RegistryNotFoundException("Counter non trovato", "Nessun counter corrisponde all'id richiesto.");
        }

        row.Progressive = progressive;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private static (string Label, bool Inactive) PlantLabel(MrcStabilimento? row) =>
        row is null || row.Deleted == true ? ("", false) : (row.Code + " - " + row.Description, row.Active != true);

    private static (string Label, bool Inactive) ActorLabel(MrcAttore? row) =>
        row is null || row.Deleted == true ? ("", false) : (row.Code + " - " + row.Description, row.Active != true);

    private static (string Label, bool Inactive) DocumentLabel(MrcTipoDocumento? row) =>
        row is null || row.Deleted == true
            ? ("", false)
            : (string.IsNullOrWhiteSpace(row.Description) ? row.Code : row.Description, row.Active != true);
}
