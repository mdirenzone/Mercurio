using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Catalog;

internal sealed partial class CatalogProcedures
{
    private const string ExcelRoot = "MASTER_STORAGE_EXCEL_TEMPLATE";

    public Task<IReadOnlyList<ExcelTemplateModel>> ListExcelTemplatesAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var rows = await database.TemplateExcel.AsNoTracking()
                .Where(row => row.Deleted != true && row.Hidden != true)
                .OrderBy(row => row.Id)
                .ToListAsync(token)
                .ConfigureAwait(false);
            return (IReadOnlyList<ExcelTemplateModel>)rows
                .Select(row => new ExcelTemplateModel(row.Id, row.FileNameOut, row.LastUpd))
                .ToList();
        }, cancellationToken);

    public async Task<int> CreateExcelTemplateAsync(string fileNameOut, byte[] content, CancellationToken cancellationToken)
    {
        await EnsureUniqueNameAsync(fileNameOut, null, cancellationToken).ConfigureAwait(false);
        var storedName = await WriteTemplateAsync(fileNameOut, content, cancellationToken).ConfigureAwait(false);
        var row = new MrcTemplateExcel
        {
            FileRoot = ExcelRoot,
            FileName = storedName,
            FileNameOut = fileNameOut,
            LastUpd = DateTime.Now,
            Active = true,
            Deleted = false,
            Hidden = false,
            IsSystem = false,
        };
        await gateway.ReadAsync(async (database, token) =>
        {
            RegistryGateway.TouchInsert(row, gateway.Stamp());
            database.TemplateExcel.Add(row);
            await Task.CompletedTask.ConfigureAwait(false);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        return row.Id;
    }

    public async Task ReplaceExcelTemplateAsync(int id, string fileNameOut, byte[] content, CancellationToken cancellationToken)
    {
        var row = await TrackTemplateAsync(id, cancellationToken).ConfigureAwait(false);
        var storedName = await WriteTemplateAsync(fileNameOut, content, cancellationToken).ConfigureAwait(false);
        var previous = row.FileName;
        row.FileRoot = ExcelRoot;
        row.FileName = storedName;
        if (string.IsNullOrWhiteSpace(row.FileNameOut))
        {
            row.FileNameOut = fileNameOut;
        }

        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        if (!string.Equals(previous, storedName, StringComparison.Ordinal))
        {
            await DeleteStoredAsync(previous, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task RenameExcelTemplateAsync(int id, string fileNameOut, CancellationToken cancellationToken)
    {
        await EnsureUniqueNameAsync(fileNameOut, id, cancellationToken).ConfigureAwait(false);
        var row = await TrackTemplateAsync(id, cancellationToken).ConfigureAwait(false);
        row.FileNameOut = fileNameOut;
        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(string Name, byte[] Content)?> ReadExcelTemplateAsync(int id, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            (database, token) => database.TemplateExcel.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true && item.Hidden != true, token),
            cancellationToken).ConfigureAwait(false);
        if (row?.FileName is null)
        {
            return null;
        }

        var path = await ResolveTemplatePathAsync(row.FileName, cancellationToken).ConfigureAwait(false);
        if (path is null)
        {
            return null;
        }

        var name = string.IsNullOrWhiteSpace(row.FileNameOut) ? row.FileName : row.FileNameOut;
        return (name, await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false));
    }

    public async Task DeleteExcelTemplateAsync(int id, CancellationToken cancellationToken)
    {
        var row = await TrackTemplateAsync(id, cancellationToken).ConfigureAwait(false);
        var usedBy = await gateway.ReadAsync(
            (database, token) => database.Schemi.AsNoTracking()
                .Where(item => item.ExcelTemplateId == id && item.Deleted != true)
                .OrderBy(item => item.Id)
                .Select(item => item.Description)
                .ToListAsync(token),
            cancellationToken).ConfigureAwait(false);
        if (usedBy.Count > 0)
        {
            var listed = string.Join(", ", usedBy.Take(5).Select(name => string.IsNullOrWhiteSpace(name) ? "(senza descrizione)" : name.Trim()));
            var extra = usedBy.Count > 5 ? $" e altri {usedBy.Count - 5}" : "";
            var templateName = string.IsNullOrWhiteSpace(row.FileNameOut) ? $"id {id}" : row.FileNameOut.Trim();
            throw new RegistryConstraintException($"Impossibile eliminare «{templateName}». È usato da questi schemi: {listed}{extra}.");
        }

        row.Deleted = true;
        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureUniqueNameAsync(string fileNameOut, int? exceptId, CancellationToken cancellationToken)
    {
        var taken = await gateway.ReadAsync(async (database, token) =>
        {
            var names = await database.TemplateExcel.AsNoTracking()
                .Where(row => row.Deleted != true && row.Hidden != true && (exceptId == null || row.Id != exceptId))
                .Select(row => row.FileNameOut)
                .ToListAsync(token)
                .ConfigureAwait(false);
            return names.Any(name => string.Equals(name?.Trim(), fileNameOut.Trim(), StringComparison.OrdinalIgnoreCase));
        }, cancellationToken).ConfigureAwait(false);
        if (taken)
        {
            throw new RegistryConstraintException($"Esiste già un template con il nome «{fileNameOut.Trim()}». Scegli un nome diverso.");
        }
    }

    private async Task<MrcTemplateExcel> TrackTemplateAsync(int id, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            (database, token) => database.TemplateExcel.FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token),
            cancellationToken).ConfigureAwait(false) ?? throw new RegistryNotFoundException("Template non trovato", "Nessun template Excel corrisponde all'id richiesto.");
        RegistryGateway.EnsureMutable(row.IsSystem);
        return row;
    }

    private async Task<string> WriteTemplateAsync(string fileNameOut, byte[] content, CancellationToken cancellationToken)
    {
        var folder = await ProductionFolderAsync(ExcelRoot, cancellationToken).ConfigureAwait(false);
        if (!FolderWritable(folder))
        {
            throw new RegistryConstraintException("I template Excel restano in sola lettura: la cartella MASTER_STORAGE_EXCEL_TEMPLATE non è scrivibile.");
        }

        var storedName = Guid.NewGuid().ToString("D") + "_" + fileNameOut;
        Directory.CreateDirectory(folder!);
        await File.WriteAllBytesAsync(Path.Combine(folder!, Path.GetFileName(storedName)), content, cancellationToken).ConfigureAwait(false);
        return storedName;
    }

    private async Task<string?> ResolveTemplatePathAsync(string storedName, CancellationToken cancellationToken)
    {
        var file = Path.GetFileName(storedName);
        var production = await ProductionFolderAsync(ExcelRoot, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(production))
        {
            var path = Path.Combine(production, file);
            if (File.Exists(path))
            {
                return path;
            }
        }

        var local = Path.Combine(LocalExcelFolder(), file);
        return File.Exists(local) ? local : null;
    }

    private async Task DeleteStoredAsync(string? storedName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(storedName))
        {
            return;
        }

        var path = await ResolveTemplatePathAsync(storedName, cancellationToken).ConfigureAwait(false);
        if (path is not null && File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
