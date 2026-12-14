using Dem.Anagrafiche.Actors;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Actors;

internal sealed class ActorProcedures(RegistryGateway gateway) : IActorProcedures
{
    public Task<IReadOnlyList<Actor>> ListAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var companies = await database.Compagnie.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var companyById = companies.ToDictionary(row => row.Id);
            var loaded = await database.Attori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var rows = loaded.Where(row => RegistryGateway.IsVisible(row.Deleted)).OrderBy(row => row.Code).ToList();
            return (IReadOnlyList<Actor>)rows
                .Select(row => new Actor(CompanyCode(companyById, row.IdCompany), row.Code, row.Description, row.Active == true))
                .ToList();
        }, cancellationToken);

    public Task<Actor?> FindAsync(string code, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var loaded = await database.Attori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var row = loaded.FirstOrDefault(item => RegistryGateway.SameCode(item.Code, code) && RegistryGateway.IsVisible(item.Deleted));
            if (row is null)
            {
                return null;
            }

            var companyCode = "";
            if (row.IdCompany is int companyId)
            {
                companyCode = await database.Compagnie.AsNoTracking()
                    .Where(company => company.Id == companyId)
                    .Select(company => company.Code)
                    .FirstOrDefaultAsync(token)
                    .ConfigureAwait(false) ?? "";
            }

            return new Actor(companyCode, row.Code, row.Description, row.Active == true);
        }, cancellationToken);

    public async Task CreateAsync(CreateActor command, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            var companyId = await ResolveCompanyIdAsync(database, command.CompanyCode, token).ConfigureAwait(false);
            var codes = await database.Attori.AsNoTracking().Select(row => row.Code).ToListAsync(token).ConfigureAwait(false);
            RegistryGateway.EnsureCodeAvailable(codes, command.Code);
            var row = new MrcAttore
            {
                Code = command.Code,
                Description = command.Description,
                IdCompany = companyId,
                Active = command.Active,
                Deleted = false,
                Hidden = false,
                IsSystem = false,
                LastUpd = gateway.Stamp().At,
            };
            RegistryGateway.TouchInsert(row, gateway.Stamp());
            database.Attori.Add(row);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(string code, UpdateActor command, CancellationToken cancellationToken)
    {
        var stamp = gateway.Stamp();
        var row = await gateway.ReadAsync(async (database, token) =>
        {
            var actors = await database.Attori.ToListAsync(token).ConfigureAwait(false);
            var actor = actors.FirstOrDefault(item => RegistryGateway.SameCode(item.Code, code) && RegistryGateway.IsVisible(item.Deleted));
            if (actor is null)
            {
                return null;
            }

            var companyId = await ResolveCompanyIdAsync(database, command.CompanyCode, token).ConfigureAwait(false);
            RegistryGateway.EnsureMutable(actor.IsSystem);
            actor.IdCompany = companyId;
            actor.Description = command.Description;
            actor.Active = command.Active;
            actor.LastUpd = stamp.At;
            RegistryGateway.TouchUpdate(actor, stamp);
            return actor;
        }, cancellationToken).ConfigureAwait(false);

        if (row is null)
        {
            throw new RegistryNotFoundException("Attore non trovato", "Nessun attore corrisponde al codice richiesto.");
        }

        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int?> ResolveCompanyIdAsync(
        MercurioDbContext database,
        string? code,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var companies = await database.Compagnie.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var company = companies.FirstOrDefault(row => RegistryGateway.SameCode(row.Code, code) && RegistryGateway.IsVisible(row.Deleted));
        if (company is null)
        {
            throw new RegistryConstraintException(
                "L'azienda indicata non esiste. Scegli un'azienda presente in anagrafica oppure lascia il campo vuoto.");
        }

        return company.Id;
    }

    private static string CompanyCode(Dictionary<int, MrcCompagnia> companies, int? id) =>
        id is int companyId && companies.TryGetValue(companyId, out var company) ? company.Code : "";
}
