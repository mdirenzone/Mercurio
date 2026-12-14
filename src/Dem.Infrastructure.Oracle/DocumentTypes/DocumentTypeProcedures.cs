using Dem.Anagrafiche.DocumentTypes;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.DocumentTypes;

internal sealed class DocumentTypeProcedures(RegistryGateway gateway) : IDocumentTypeProcedures
{
    /// <summary>
    /// In esercizio la categoria non è in maschera ed è sempre 1.
    /// </summary>
    private const int UnassignedCategory = 1;

    public Task<IReadOnlyList<DocumentType>> ListAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var rows = await database.TipiDocumento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            rows = rows.Where(row => RegistryGateway.IsVisible(row.Deleted)).OrderBy(row => row.Code).ToList();
            return (IReadOnlyList<DocumentType>)rows
                .Select(row => new DocumentType(row.Code, row.Description, row.Active == true))
                .ToList();
        }, cancellationToken);

    public Task<DocumentType?> FindAsync(string code, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var rows = await database.TipiDocumento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var row = rows.FirstOrDefault(item => RegistryGateway.SameCode(item.Code, code) && RegistryGateway.IsVisible(item.Deleted));
            return row is null ? null : new DocumentType(row.Code, row.Description, row.Active == true);
        }, cancellationToken);

    public async Task CreateAsync(CreateDocumentType command, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            var codes = await database.TipiDocumento.AsNoTracking().Select(row => row.Code).ToListAsync(token).ConfigureAwait(false);
            RegistryGateway.EnsureCodeAvailable(codes, command.Code);
            var row = new MrcTipoDocumento
            {
                Code = command.Code,
                Description = command.Description,
                IdCategory = UnassignedCategory,
                Active = command.Active,
                Deleted = false,
                Hidden = false,
                IsSystem = false,
            };
            RegistryGateway.TouchInsert(row, gateway.Stamp());
            database.TipiDocumento.Add(row);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(string code, UpdateDocumentType command, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            async (database, token) =>
            {
                var rows = await database.TipiDocumento.ToListAsync(token).ConfigureAwait(false);
                return rows.FirstOrDefault(item => RegistryGateway.SameCode(item.Code, code) && RegistryGateway.IsVisible(item.Deleted));
            },
            cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            throw new RegistryNotFoundException("Tipo documento non trovato", "Nessun tipo documento corrisponde al codice richiesto.");
        }

        RegistryGateway.EnsureMutable(row.IsSystem);
        row.Description = command.Description;
        row.Active = command.Active;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }
}
