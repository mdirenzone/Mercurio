using Dem.Anagrafiche.Companies;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;
using OracleInternal.Common;

namespace Dem.Infrastructure.Oracle.Companies;

internal sealed class CompanyProcedures(RegistryGateway gateway) : ICompanyProcedures
{
    public Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var rows = await database.Compagnie
                .AsNoTracking()
                .ToListAsync(token)
                .ConfigureAwait(false);
            rows = rows.Where(row => RegistryGateway.IsVisible(row.Deleted)).OrderBy(row => row.Code).ToList();
            return (IReadOnlyList<Company>)rows
                .Select(row => new Company(row.Code, row.Description, row.Active == true))
                .ToList();
        }, cancellationToken);

    public Task<Company?> FindAsync(string code, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var row = await FindVisibleAsync(database, code, token).ConfigureAwait(false);
            return row is null ? null : new Company(row.Code, row.Description, row.Active == true);
        }, cancellationToken);

    public async Task CreateAsync(CreateCompany command, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            var codes = await database.Compagnie.AsNoTracking().Select(row => row.Code).ToListAsync(token).ConfigureAwait(false);
            RegistryGateway.EnsureCodeAvailable(codes, command.Code);
            var row = new MrcCompagnia
            {
                Code = command.Code,
                Description = command.Description,
                Active = command.Active,
                Deleted = false,
                Hidden = false,
                IsSystem = false,
            };
            RegistryGateway.TouchInsert(row, gateway.Stamp());
            database.Compagnie.Add(row);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(string code, UpdateCompany command, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            (database, token) => TrackVisibleAsync(database, code, token),
            cancellationToken).ConfigureAwait(false);

        if (row is null)
        {
            throw new RegistryNotFoundException("Azienda non trovata", "Nessuna azienda corrisponde al codice richiesto.");
        }

        RegistryGateway.EnsureMutable(row.IsSystem);
        row.Description = command.Description;
        row.Active = command.Active;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Task<MrcCompagnia?> FindVisibleAsync(MercurioDbContext database, string code, CancellationToken cancellationToken) =>
        VisibleAsync(database.Compagnie.AsNoTracking(), code, cancellationToken);

    private static Task<MrcCompagnia?> TrackVisibleAsync(MercurioDbContext database, string code, CancellationToken cancellationToken) =>
        VisibleAsync(database.Compagnie, code, cancellationToken);

    private static async Task<MrcCompagnia?> VisibleAsync(
        IQueryable<MrcCompagnia> query,
        string code,
        CancellationToken cancellationToken)
    {
        var rows = await query.ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.FirstOrDefault(row => RegistryGateway.SameCode(row.Code, code) && RegistryGateway.IsVisible(row.Deleted));
    }
}
