using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Dem.Infrastructure.Oracle.Catalog;

internal sealed partial class CatalogProcedures(
    RegistryGateway gateway,
    IHostEnvironment environment,
    IOptions<ConsoleRuntimeOptions> runtime) : ICatalogProcedures
{
    private const string DocumentRoot = "MASTER_STORAGE_DOCUMENTS";

    public Task<CatalogLookups> LookupsAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            await EnsureLookupsAsync(database, token).ConfigureAwait(false);
            var formats = await database.FormatiDocumento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var separators = await database.Separatori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var dates = await database.FormatiData.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var fieldTypes = await database.TipiCampoSchema.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var recordTypes = await database.TipiRecord.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var flowTypes = await database.TipiFlusso.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var deliveries = await database.TipiConsegna.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var transfers = await database.TipiTrasferimento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var templates = await database.TemplateExcel.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var steps = await database.PassiTest.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var companies = await database.Compagnie.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var plants = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var actors = await database.Attori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var documents = await database.TipiDocumento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);

            return new CatalogLookups(
                Items(formats),
                Items(separators),
                Items(separators.Where(row => row.Id is 1 or 4)),
                dates.Where(Visible).OrderBy(row => row.Id).Select(row => new DateFormatItem(row.Id, row.Label, row.Pattern, row.Sample)).ToList(),
                fieldTypes.Where(Visible).OrderBy(row => row.Id).Select(row => new LookupItem(row.Id, row.Code)).ToList(),
                Items(recordTypes),
                flowTypes.Where(Visible).OrderBy(row => row.Id).Select(row => new LookupItem(row.Id, row.Description)).ToList(),
                Items(deliveries),
                transfers.Where(row => row.Deleted != true || row.Id == CatalogRules.TransferNd).OrderBy(row => row.Id)
                    .Select(row => new LookupItem(row.Id, row.Description ?? "", row.Id == CatalogRules.TransferNd)).ToList(),
                templates.Where(Visible).OrderBy(row => row.Id).Select(row => new LookupItem(row.Id, row.Id + " — " + (row.FileNameOut ?? row.FileName ?? row.Id.ToString()))).ToList(),
                [new LookupItem(1, "Scarta file"), new LookupItem(2, "Scarta riga")],
                [new LookupItem(1, "Skip"), new LookupItem(2, "Overwrite"), new LookupItem(3, "Append")],
                [new LookupItem(0, "Utf"), new LookupItem(1, "Ansi")],
                [new LookupItem(4, "Daily"), new LookupItem(8, "Weekly"), new LookupItem(16, "Monthly")],
                [new LookupItem(8, "hour(s)"), new LookupItem(4, "minute(s)"), new LookupItem(2, "second(s)")],
                [new LookupItem(2, "monday"), new LookupItem(3, "tuesday"), new LookupItem(4, "wednesday"), new LookupItem(5, "thursday"), new LookupItem(6, "friday"), new LookupItem(7, "saturday"), new LookupItem(1, "sunday"), new LookupItem(8, "day"), new LookupItem(9, "working day")],
                companies.Where(row => RegistryGateway.IsVisible(row.Deleted)).OrderBy(row => row.Code).Select(row => new PartyItem(row.Id, null, row.Code, row.Code + " - " + row.Description)).ToList(),
                plants.Where(row => RegistryGateway.IsVisible(row.Deleted)).OrderBy(row => row.Code).Select(row => new PartyItem(row.Id, row.IdCompany, row.Code, row.Code + " - " + row.Description)).ToList(),
                actors.Where(row => RegistryGateway.IsVisible(row.Deleted)).OrderBy(row => row.Code).Select(row => new PartyItem(row.Id, row.IdCompany, row.Code, row.Code + " - " + row.Description)).ToList(),
                documents.Where(row => RegistryGateway.IsVisible(row.Deleted)).OrderBy(row => row.Code).Select(row => new PartyItem(row.Id, null, row.Code, row.Code)).ToList(),
                steps.Where(Visible).OrderBy(row => row.Id).Select(row => new LookupItem(row.Id, row.Label ?? row.Code ?? row.Id.ToString())).ToList());
        }, cancellationToken);

    public Task<IReadOnlyList<SchemaModel>> ListSchemasAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            await EnsureLookupsAsync(database, token).ConfigureAwait(false);
            var rows = await database.Schemi.AsNoTracking().Where(row => row.Deleted != true).ToListAsync(token).ConfigureAwait(false);
            var counts = await database.CampiSchema.AsNoTracking().Where(row => row.Deleted != true && row.IsHeader != true)
                .GroupBy(row => row.SchemaId).Select(group => new { group.Key, Count = group.Count() }).ToListAsync(token).ConfigureAwait(false);
            var formats = await database.FormatiDocumento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var separators = await database.Separatori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var templates = await database.TemplateExcel.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            return (IReadOnlyList<SchemaModel>)rows.OrderBy(row => row.Id).Select(row => ToSchema(
                row,
                formats.FirstOrDefault(item => item.Id == row.DocFormatId)?.Description,
                separators.FirstOrDefault(item => item.Id == row.SeparatorId)?.Description,
                VisibleTemplateName(templates.FirstOrDefault(item => item.Id == row.ExcelTemplateId), row.ExcelTemplateId),
                counts.FirstOrDefault(item => item.Key == row.Id)?.Count ?? 0,
                null)).ToList();
        }, cancellationToken);

    public Task<SchemaModel?> FindSchemaAsync(int id, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            await EnsureSchemaHeaderColumnAsync(database, token).ConfigureAwait(false);
            var row = await database.Schemi.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false);
            if (row is null)
            {
                return null;
            }

            var fields = await database.CampiSchema.AsNoTracking().Where(item => item.SchemaId == id && item.Deleted != true).OrderBy(item => item.Position).ToListAsync(token).ConfigureAwait(false);
            var body = fields.Where(item => item.IsHeader != true).ToList();
            var header = fields.Where(item => item.IsHeader == true).ToList();
            var format = await database.FormatiDocumento.AsNoTracking().FirstOrDefaultAsync(item => item.Id == row.DocFormatId, token).ConfigureAwait(false);
            var separator = await database.Separatori.AsNoTracking().FirstOrDefaultAsync(item => item.Id == row.SeparatorId, token).ConfigureAwait(false);
            var template = await database.TemplateExcel.AsNoTracking().FirstOrDefaultAsync(item => item.Id == row.ExcelTemplateId, token).ConfigureAwait(false);
            return ToSchema(row, format?.Description, separator?.Description, VisibleTemplateName(template, row.ExcelTemplateId), body.Count, body.Select(ToField).ToList(), header.Select(ToField).ToList());
        }, cancellationToken);

    public async Task<int> SaveSchemaAsync(int? id, SaveSchema command, CancellationToken cancellationToken)
    {
        var savedId = await gateway.ReadAsync(async (database, token) =>
        {
            await EnsureLookupsAsync(database, token).ConfigureAwait(false);
            if (CatalogRules.ExcelEnabled(command.DocFormatId) && command.ExcelTemplateId is int templateId)
            {
                var template = await database.TemplateExcel.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Id == templateId && item.Deleted != true && item.Hidden != true, token)
                    .ConfigureAwait(false);
                if (template is null)
                {
                    throw new RegistryConstraintException("Il template Excel collegato non è più disponibile. Scegline un altro.");
                }
            }

            var row = await TrackSchemaAsync(database, id, token).ConfigureAwait(false);
            ApplySchema(row, command);
            if (id is null)
            {
                database.Schemi.Add(row);
            }

            return row;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        await gateway.ReadAsync(async (database, token) =>
        {
            await ReplaceSchemaFieldsAsync(database, savedId.Id, command.Fields ?? [], command.HasHeader ? command.HeaderFields ?? [] : [], token).ConfigureAwait(false);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        return savedId.Id;
    }

    public async Task DeleteSchemaAsync(int id, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync((database, token) => TrackSchemaAsync(database, id, token), cancellationToken).ConfigureAwait(false);
        RegistryGateway.EnsureMutable(row.IsSystem);
        row.Deleted = true;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> CloneSchemaAsync(int id, CancellationToken cancellationToken)
    {
        var source = await FindSchemaAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new RegistryNotFoundException("Schema non trovato", "Nessuno schema corrisponde all'id richiesto.");
        var copy = new SaveSchema(
            Suffix(source.Description, 255),
            source.DocFormatId,
            source.CsvTerminator,
            source.SeparatorId,
            source.HasHeader,
            source.RecordTypeIdentifier,
            source.ExcelTemplateId,
            source.Note,
            source.Active,
            false,
            source.FieldRows?.Select(field => field with { Id = null, IsHeader = false }).ToList(),
            source.HeaderFieldRows?.Select(field => field with { Id = null, IsHeader = true }).ToList());
        return await SaveSchemaAsync(null, copy, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetSchemaActiveAsync(int id, bool active, bool disableUsingFlows, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            var row = await TrackSchemaAsync(database, id, token).ConfigureAwait(false);
            RegistryGateway.EnsureMutable(row.IsSystem);
            row.Active = active;
            row.LastUpd = DateTime.Now;
            RegistryGateway.TouchUpdate(row, gateway.Stamp());
            if (!active && disableUsingFlows)
            {
                await EnsureExtractionColumnAsync(database, token).ConfigureAwait(false);
                var flowIds = await database.DatiFlusso.AsNoTracking()
                    .Where(item => item.SchemaId == id && item.Deleted != true)
                    .Select(item => item.FlowId).ToListAsync(token).ConfigureAwait(false);
                var flows = await database.Flussi.Where(item => flowIds.Contains(item.Id) && item.Deleted != true).ToListAsync(token).ConfigureAwait(false);
                foreach (var flow in flows)
                {
                    flow.Active = false;
                    flow.LastUpd = DateTime.Now;
                    RegistryGateway.TouchUpdate(flow, gateway.Stamp());
                }
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<OutputModel>> ListOutputsAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var rows = await database.Output.AsNoTracking().Where(row => row.Deleted != true).OrderBy(row => row.Id).ToListAsync(token).ConfigureAwait(false);
            var counts = await database.CampiOutput.AsNoTracking().Where(row => row.Deleted != true)
                .GroupBy(row => row.OutputId).Select(group => new { group.Key, Count = group.Count() }).ToListAsync(token).ConfigureAwait(false);
            return (IReadOnlyList<OutputModel>)rows.Select(row => ToOutput(row, counts.FirstOrDefault(item => item.Key == row.Id)?.Count ?? 0, null, null)).ToList();
        }, cancellationToken);

    public Task<OutputModel?> FindOutputAsync(int id, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var row = await database.Output.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false);
            if (row is null)
            {
                return null;
            }

            var fields = await database.CampiOutput.AsNoTracking().Where(item => item.OutputId == id && item.Deleted != true).OrderBy(item => item.Position).ToListAsync(token).ConfigureAwait(false);
            var usages = await UsagesAsync(database, id, token).ConfigureAwait(false);
            return ToOutput(row, fields.Count, fields.Select(ToOutputField).ToList(), usages);
        }, cancellationToken);

    public async Task<int> SaveOutputAsync(int? id, SaveOutput command, CancellationToken cancellationToken)
    {
        var saved = await gateway.ReadAsync(async (database, token) =>
        {
            var row = await TrackOutputAsync(database, id, token).ConfigureAwait(false);
            row.Description = command.Description;
            row.Note = Blank(command.Note);
            row.Active = command.Active;
            row.LastUpd = DateTime.Now;
            if (id is null)
            {
                row.Deleted = false;
                row.Hidden = false;
                row.IsSystem = false;
                RegistryGateway.TouchInsert(row, gateway.Stamp());
                database.Output.Add(row);
            }
            else
            {
                RegistryGateway.TouchUpdate(row, gateway.Stamp());
            }

            return row;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        await gateway.ReadAsync(async (database, token) =>
        {
            var existing = await database.CampiOutput.Where(item => item.OutputId == saved.Id).ToListAsync(token).ConfigureAwait(false);
            var kept = new HashSet<int>();
            var position = 1;
            foreach (var field in command.Fields ?? [])
            {
                var row = field.Id is int fieldId ? existing.FirstOrDefault(item => item.Id == fieldId) : null;
                if (row is null)
                {
                    row = new MrcCampoOutput { OutputId = saved.Id, Active = true, Deleted = false, Hidden = false, IsSystem = false };
                    RegistryGateway.TouchInsert(row, gateway.Stamp());
                    database.CampiOutput.Add(row);
                }
                else
                {
                    kept.Add(row.Id);
                    row.Deleted = false;
                    RegistryGateway.TouchUpdate(row, gateway.Stamp());
                }

                row.Position = position++;
                row.Name = field.Name;
                row.FixedValue = Blank(field.FixedValue);
                row.LastUpd = DateTime.Now;
                row.Active = true;
            }

            foreach (var row in existing.Where(item => !kept.Contains(item.Id)))
            {
                row.Deleted = true;
                RegistryGateway.TouchUpdate(row, gateway.Stamp());
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        return saved.Id;
    }

    public async Task DeleteOutputAsync(int id, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync((database, token) => TrackOutputAsync(database, id, token), cancellationToken).ConfigureAwait(false);
        RegistryGateway.EnsureMutable(row.IsSystem);
        row.Deleted = true;
        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SetOutputActiveAsync(int id, bool active, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync((database, token) => TrackOutputAsync(database, id, token), cancellationToken).ConfigureAwait(false);
        RegistryGateway.EnsureMutable(row.IsSystem);
        row.Active = active;
        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task ReplaceSchemaFieldsAsync(MercurioDbContext database, int schemaId, IReadOnlyList<SchemaFieldModel> fields, IReadOnlyList<SchemaFieldModel> headerFields, CancellationToken cancellationToken)
    {
        var existing = await database.CampiSchema.Where(item => item.SchemaId == schemaId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var kept = new HashSet<int>();
        Write(fields, false);
        Write(headerFields, true);

        foreach (var row in existing.Where(item => item.Deleted != true && !kept.Contains(item.Id)))
        {
            row.Deleted = true;
            RegistryGateway.TouchUpdate(row, gateway.Stamp());
        }

        void Write(IReadOnlyList<SchemaFieldModel> source, bool header)
        {
            var position = 1;
            foreach (var field in source)
            {
                var row = field.Id is int fieldId ? existing.FirstOrDefault(item => item.Id == fieldId && item.SchemaId == schemaId && !kept.Contains(item.Id)) : null;
                if (row is null)
                {
                    row = new MrcCampoSchema { SchemaId = schemaId, Active = true, Deleted = false, Hidden = false, IsSystem = false };
                    RegistryGateway.TouchInsert(row, gateway.Stamp());
                    database.CampiSchema.Add(row);
                }
                else
                {
                    kept.Add(row.Id);
                    row.Deleted = false;
                    RegistryGateway.TouchUpdate(row, gateway.Stamp());
                }

                ApplyField(row, field with { IsHeader = header }, position++);
            }
        }
    }

    private static void ApplySchema(MrcSchema row, SaveSchema command)
    {
        row.Description = command.Description;
        row.DocFormatId = command.DocFormatId;
        row.CsvTerminator = command.CsvTerminator;
        row.SeparatorId = CatalogRules.SeparatorEnabled(command.DocFormatId) ? command.SeparatorId : null;
        row.HasHeader = command.HasHeader;
        row.RecordTypeIdentifier = Blank(command.RecordTypeIdentifier);
        row.ExcelTemplateId = CatalogRules.ExcelEnabled(command.DocFormatId) ? command.ExcelTemplateId : null;
        row.Note = Blank(command.Note);
        row.Active = command.Active;
        row.LastUpd = DateTime.Now;
        row.Deleted ??= false;
        row.Hidden ??= false;
        row.IsSystem ??= false;
    }

    private static void ApplyField(MrcCampoSchema row, SchemaFieldModel field, int position)
    {
        var numeric = field.TypeId == CatalogRules.TypeNumeric;
        var date = field.TypeId == CatalogRules.TypeDate;
        row.Position = position;
        row.SourceName = field.SourceName;
        row.Name = field.Name;
        row.TypeId = field.TypeId;
        row.PosStart = field.PosStart;
        row.Length = field.Length;
        row.Required = field.Required;
        row.Skip = field.Skip;
        row.Trim = field.Trim;
        row.IsKey = field.IsKey;
        row.IsRecordTypeIdentifier = field.IsRecordTypeIdentifier;
        row.Align = field.Align is "L" or "R" ? field.Align : null;
        row.MinusPosition = numeric && field.MinusPosition is "L" or "R" ? field.MinusPosition : null;
        row.ThousandSeparatorId = numeric ? field.ThousandSeparatorId : null;
        row.DecimalSeparatorId = numeric ? field.DecimalSeparatorId : null;
        row.Decimals = numeric ? field.Decimals : null;
        row.Factor = numeric ? field.Factor : null;
        row.DateFormatId = date ? field.DateFormatId : null;
        row.FixedValue = Blank(field.FixedValue);
        row.Filler = Blank(field.Filler);
        row.Note = Blank(field.Note);
        row.IsHeader = field.IsHeader;
        row.Active = true;
    }

    private async Task<MrcSchema> TrackSchemaAsync(MercurioDbContext database, int? id, CancellationToken cancellationToken)
    {
        if (id is null)
        {
            var created = new MrcSchema();
            RegistryGateway.TouchInsert(created, gateway.Stamp());
            return created;
        }

        var row = await database.Schemi.FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, cancellationToken).ConfigureAwait(false)
            ?? throw new RegistryNotFoundException("Schema non trovato", "Nessuno schema corrisponde all'id richiesto.");
        RegistryGateway.EnsureMutable(row.IsSystem);
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        return row;
    }

    private async Task<MrcOutput> TrackOutputAsync(MercurioDbContext database, int? id, CancellationToken cancellationToken)
    {
        if (id is null)
        {
            return new MrcOutput();
        }

        return await database.Output.FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, cancellationToken).ConfigureAwait(false)
            ?? throw new RegistryNotFoundException("Output non trovato", "Nessun output corrisponde all'id richiesto.");
    }

    private async Task<IReadOnlyList<OutputUsage>> UsagesAsync(MercurioDbContext database, int outputId, CancellationToken cancellationToken)
    {
        await EnsureExtractionColumnAsync(database, cancellationToken).ConfigureAwait(false);
        var data = await database.DatiFlusso.AsNoTracking().Where(item => item.OutputId == outputId && item.Deleted != true).ToListAsync(cancellationToken).ConfigureAwait(false);
        var flowIds = data.Select(item => item.FlowId).Distinct().ToList();
        var flows = await database.Flussi.AsNoTracking().Where(item => flowIds.Contains(item.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return data.Select(item => new OutputUsage(
            item.FlowId ?? 0,
            flows.FirstOrDefault(flow => flow.Id == item.FlowId)?.Description,
            item.Id,
            item.Description)).ToList();
    }

    private static string? VisibleTemplateName(MrcTemplateExcel? template, int? templateId)
    {
        if (templateId is null or <= 0)
        {
            return null;
        }

        if (template is not { Deleted: not true, Hidden: not true })
        {
            return "Non più disponibile";
        }

        return string.IsNullOrWhiteSpace(template.FileNameOut) ? template.FileName : template.FileNameOut;
    }

    private static SchemaModel ToSchema(MrcSchema row, string? format, string? separator, string? template, int fields, IReadOnlyList<SchemaFieldModel>? fieldRows, IReadOnlyList<SchemaFieldModel>? headerFieldRows = null) =>
        new(row.Id, row.Description, row.DocFormatId, format, row.CsvTerminator == true, row.SeparatorId, separator, row.HasHeader == true, row.RecordTypeIdentifier, row.ExcelTemplateId, template, row.Note, fields, row.LastUpd, row.Active == true, fieldRows, headerFieldRows);

    private static SchemaFieldModel ToField(MrcCampoSchema row) =>
        new(row.Id, row.Position ?? 0, row.SourceName, row.Name, row.TypeId, row.PosStart, row.Length, row.Required == true, row.Skip == true, row.Trim == true, row.IsKey == true, row.IsRecordTypeIdentifier == true, row.Align, row.MinusPosition, row.ThousandSeparatorId, row.DecimalSeparatorId, row.Decimals, row.Factor, row.DateFormatId, row.FixedValue, row.Filler, row.Note, row.IsHeader == true);

    private static OutputModel ToOutput(MrcOutput row, int fields, IReadOnlyList<OutputFieldModel>? fieldRows, IReadOnlyList<OutputUsage>? usages) =>
        new(row.Id, row.Description, row.Note, fields, row.LastUpd, row.Active == true, fieldRows, usages);

    private static OutputFieldModel ToOutputField(MrcCampoOutput row) =>
        new(row.Id, row.Position ?? 0, row.Name, row.FixedValue);

    private static List<LookupItem> Items(IEnumerable<MrcLookup> rows) =>
        rows.Where(Visible).OrderBy(row => row.Id).Select(row => new LookupItem(row.Id, row.Description ?? "")).ToList();

    private static bool Visible(MrcLookup row) => row.Deleted != true && row.Hidden != true;

    private static bool Visible(MrcFormatoData row) => row.Deleted != true && row.Hidden != true;

    private static bool Visible(MrcTipoCampoSchema row) => row.Deleted != true && row.Hidden != true;

    private static bool Visible(MrcTipoFlusso row) => row.Deleted != true && row.Hidden != true;

    private static bool Visible(MrcTemplateExcel row) => row.Deleted != true && row.Hidden != true;

    private static bool Visible(MrcPassoTest row) => row.Deleted != true && row.Hidden != true;

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static string Suffix(string? description, int max)
    {
        var text = (description ?? "Copia") + " copia";
        return text.Length <= max ? text : text[..max];
    }

    private bool AllowRealExecution => runtime.Value.AllowRealExecution;

    private void RejectRealExecution(string action)
    {
        if (!AllowRealExecution)
        {
            throw new RegistryConstraintException(action + " L'esecuzione reale è disabilitata.");
        }
    }

    private Task<string?> ConfigurationValueAsync(string key, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
            await database.Configurazioni.AsNoTracking()
                .Where(row => row.Deleted != true && row.Key == key)
                .Select(row => row.Value)
                .FirstOrDefaultAsync(token)
                .ConfigureAwait(false),
            cancellationToken);

    private async Task<string?> ProductionFolderAsync(string key, CancellationToken cancellationToken)
    {
        var value = await ConfigurationValueAsync(key, cancellationToken).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static bool FolderWritable(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return false;
        }

        try
        {
            var probe = Path.Combine(folder, ".console-write-probe");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private string LocalExcelFolder() => Path.Combine(environment.ContentRootPath, "App_Data", "excel-templates");

    private string LocalDocumentFolder(int flowId) => Path.Combine(environment.ContentRootPath, "App_Data", "flow-documents", flowId.ToString());
}
