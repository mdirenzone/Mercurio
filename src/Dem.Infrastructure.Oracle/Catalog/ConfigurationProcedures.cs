using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Catalog;

internal sealed class ConfigurationProcedures(RegistryGateway gateway) : IConfigurationProcedures
{
    public Task<IReadOnlyList<ConfigurationRow>> ListAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            if (!await database.Configurazioni.AnyAsync(token).ConfigureAwait(false))
            {
                var stamp = gateway.Stamp();
                foreach (var item in ConfigurationCatalog.Items)
                {
                    var row = new MrcConfigurazione
                    {
                        Id = item.Id,
                        Sort = item.Sort,
                        Key = item.Key,
                        Description = item.Description,
                        Value = item.Value,
                        Password = item.Password,
                        Active = true,
                        Deleted = false,
                        Hidden = false,
                        IsSystem = false,
                    };
                    RegistryGateway.TouchInsert(row, stamp);
                    database.Configurazioni.Add(row);
                }

                await gateway.SaveAsync(token).ConfigureAwait(false);
            }

            var rows = await database.Configurazioni.AsNoTracking()
                .Where(row => row.Deleted != true)
                .OrderBy(row => row.Sort)
                .ThenBy(row => row.Id)
                .ToListAsync(token)
                .ConfigureAwait(false);
            return (IReadOnlyList<ConfigurationRow>)rows.Select(row => new ConfigurationRow(
                row.Id,
                row.Key,
                row.Description,
                row.Value,
                IsPassword(row))).ToList();
        }, cancellationToken);

    public async Task UpdateAsync(int id, string value, bool markPassword, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            async (database, token) => await database.Configurazioni.FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            throw new RegistryNotFoundException("Configurazione non trovata", "Nessuna chiave corrisponde all'id richiesto.");
        }

        row.Value = value;
        if (markPassword || PasswordKeys.Contains(row.Key))
        {
            row.Password = true;
        }

        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private static bool IsPassword(MrcConfigurazione row) => row.Password == true || PasswordKeys.Contains(row.Key);

    private static readonly HashSet<string> PasswordKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "MPSW",
        "WINSCP_PWD",
    };
}
