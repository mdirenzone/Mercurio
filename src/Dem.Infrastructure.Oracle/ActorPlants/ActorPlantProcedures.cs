using Dem.Anagrafiche.ActorPlants;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.ActorPlants;

internal sealed class ActorPlantProcedures(RegistryGateway gateway) : IActorPlantProcedures
{
    public Task<IReadOnlyList<ActorPlantIndexItem>> ListAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var actors = await database.Attori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var companies = await database.Compagnie.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var plants = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.AttoriStabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var companyById = companies.ToDictionary(row => row.Id);
            var plantCodeById = plants
                .Where(row => RegistryGateway.IsVisible(row.Deleted))
                .ToDictionary(row => row.Id, row => row.Code);
            var plantsByActor = links
                .Where(row => row.IdPlant != null && RegistryGateway.IsVisible(row.Deleted) && row.Active == true)
                .GroupBy(row => row.IdActor)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyList<string>)group
                        .Select(row => plantCodeById.GetValueOrDefault(row.IdPlant!.Value))
                        .Where(code => !string.IsNullOrWhiteSpace(code))
                        .Select(code => code!)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(code => code, StringComparer.OrdinalIgnoreCase)
                        .ToList());

            return (IReadOnlyList<ActorPlantIndexItem>)actors
                .Where(row => RegistryGateway.IsVisible(row.Deleted))
                .OrderBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
                .Select(row => new ActorPlantIndexItem(
                    row.Code,
                    row.IdCompany is int companyId && companyById.TryGetValue(companyId, out var company) ? company.Code : "",
                    row.Description,
                    row.Active == true,
                    plantsByActor.GetValueOrDefault(row.Id) ?? []))
                .ToList();
        }, cancellationToken);

    public Task<ActorPlantOverview> GetAsync(string actorCode, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var actor = await FindActorAsync(database, actorCode, token).ConfigureAwait(false);
            if (actor is null)
            {
                throw new RegistryNotFoundException("Attore non trovato", "Nessun attore corrisponde al codice richiesto.");
            }

            var loadedPlants = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var links = await database.AttoriStabilimenti
                .AsNoTracking()
                .Where(row => row.IdActor == actor.Id)
                .ToListAsync(token)
                .ConfigureAwait(false);
            var assigned = links
                .Where(row => row.IdPlant != null && RegistryGateway.IsVisible(row.Deleted) && row.Active == true)
                .Select(row => row.IdPlant!.Value)
                .ToList();
            var assignedIds = assigned.ToHashSet();
            var plants = loadedPlants
                .Where(row => RegistryGateway.IsVisible(row.Deleted) && (row.Active == true || assignedIds.Contains(row.Id)))
                .OrderBy(row => row.Code)
                .ToList();
            var overview = plants
                .Select(plant => new ActorPlantLink(
                    plant.Code,
                    plant.Description,
                    assignedIds.Contains(plant.Id),
                    plant.Active == true))
                .ToList();
            return new ActorPlantOverview(actor.Code, overview);
        }, cancellationToken);

    public async Task ReplaceAsync(string actorCode, IReadOnlyList<string> plantCodes, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        await gateway.ReadAsync(async (database, token) =>
        {
            var actors = await database.Attori.ToListAsync(token).ConfigureAwait(false);
            var actor = actors.FirstOrDefault(row => RegistryGateway.SameCode(row.Code, actorCode) && RegistryGateway.IsVisible(row.Deleted));
            if (actor is null)
            {
                throw new RegistryNotFoundException("Attore non trovato", "Nessun attore corrisponde al codice richiesto.");
            }

            var loadedPlants = await database.Stabilimenti.ToListAsync(token).ConfigureAwait(false);
            var plants = loadedPlants.Where(row => RegistryGateway.IsVisible(row.Deleted)).ToList();
            var plantsByCode = plants.ToDictionary(row => RegistryGateway.Fold(row.Code), row => row);
            var desired = new List<MrcStabilimento>(plantCodes.Count);
            var missing = new List<string>();
            foreach (var plantCode in plantCodes)
            {
                if (!plantsByCode.TryGetValue(RegistryGateway.Fold(plantCode), out var plant))
                {
                    missing.Add(plantCode);
                    continue;
                }

                desired.Add(plant);
            }

            if (missing.Count > 0)
            {
                var list = string.Join(", ", missing);
                throw new RegistryConstraintException(
                    missing.Count == 1
                        ? $"Lo stabilimento {list} non esiste. L'associazione può includere solo stabilimenti presenti in anagrafica."
                        : $"Questi stabilimenti non esistono: {list}. L'associazione può includere solo stabilimenti presenti in anagrafica.");
            }

            var links = await database.AttoriStabilimenti
                .Where(row => row.IdActor == actor.Id)
                .ToListAsync(token)
                .ConfigureAwait(false);
            var desiredIds = desired.Select(row => row.Id).ToHashSet();

            foreach (var plant in desired)
            {
                var current = links.Where(row => row.IdPlant == plant.Id).ToList();
                if (current.Count == 0)
                {
                    var created = new MrcAttoreStabilimento
                    {
                        IdActor = actor.Id,
                        IdPlant = plant.Id,
                        Active = true,
                        Deleted = false,
                        Hidden = false,
                        IsSystem = false,
                        LastUpd = stamp.At,
                    };
                    RegistryGateway.TouchInsert(created, stamp);
                    database.AttoriStabilimenti.Add(created);
                    continue;
                }

                var keeper = current[0];
                keeper.Active = true;
                keeper.Deleted = false;
                keeper.LastUpd = stamp.At;
                RegistryGateway.TouchUpdate(keeper, stamp);
                foreach (var extra in current.Skip(1))
                {
                    extra.Active = false;
                    extra.Deleted = true;
                    extra.LastUpd = stamp.At;
                    RegistryGateway.TouchUpdate(extra, stamp);
                }
            }

            foreach (var link in links.Where(row => row.IdPlant is null || !desiredIds.Contains(row.IdPlant.Value)))
            {
                if (link.Deleted == true && link.Active != true)
                {
                    continue;
                }

                link.Active = false;
                link.Deleted = true;
                link.LastUpd = stamp.At;
                RegistryGateway.TouchUpdate(link, stamp);
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Task<MrcAttore?> FindActorAsync(MercurioDbContext database, string code, CancellationToken cancellationToken) =>
        VisibleActorAsync(database, code, cancellationToken);

    private static async Task<MrcAttore?> VisibleActorAsync(MercurioDbContext database, string code, CancellationToken cancellationToken)
    {
        var rows = await database.Attori.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.FirstOrDefault(row => RegistryGateway.SameCode(row.Code, code) && RegistryGateway.IsVisible(row.Deleted));
    }
}
