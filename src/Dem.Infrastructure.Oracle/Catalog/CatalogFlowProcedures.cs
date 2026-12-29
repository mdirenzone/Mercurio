using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace Dem.Infrastructure.Oracle.Catalog;

internal sealed partial class CatalogProcedures
{
    public Task<IReadOnlyList<FlowListItem>> ListFlowsAsync(CancellationToken cancellationToken, int? operatorUserId = null) =>
        gateway.ReadAsync(async (database, token) =>
        {
            await EnsureLookupsAsync(database, token).ConfigureAwait(false);
            var flows = await database.Flussi.AsNoTracking().Where(row => row.Deleted != true).OrderBy(row => row.Id).ToListAsync(token).ConfigureAwait(false);
            if (operatorUserId is int userId)
            {
                var allowed = await AssignedFlowIdsAsync(database, userId, token).ConfigureAwait(false);
                flows = flows.Where(row => allowed.Contains(row.Id)).ToList();
            }
            var companies = await database.Compagnie.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var plants = await database.Stabilimenti.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var actors = await database.Attori.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var documents = await database.TipiDocumento.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var types = await database.TipiFlusso.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var deliveries = await database.TipiConsegna.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            return (IReadOnlyList<FlowListItem>)flows.Select(row =>
            {
                var company = companies.FirstOrDefault(item => item.Id == row.CompanyId);
                var plant = plants.FirstOrDefault(item => item.Id == row.PlantId);
                var actor = actors.FirstOrDefault(item => item.Id == row.ActorId);
                var document = documents.FirstOrDefault(item => item.Id == row.DocTypeId);
                return new FlowListItem(
                    row.Id,
                    row.Active == true,
                    row.Scheduled == true,
                    row.IsTest == true,
                    deliveries.FirstOrDefault(item => item.Id == row.DeliveryTypeId)?.Description ?? "",
                    plant?.Code,
                    actor?.Code,
                    actor?.Description,
                    document?.Code,
                    row.Description,
                    row.LastUpd,
                    types.FirstOrDefault(item => item.Id == row.FlowTypeId)?.Description,
                    plant?.Description,
                    company?.Code,
                    company?.Description,
                    (row.Guid ?? Guid.Empty).ToString(),
                    !string.IsNullOrWhiteSpace(row.OracleConnectionString),
                    row.SpHostInfoMaster,
                    row.NextRun,
                    row.LastRun,
                    row.CurrentRun,
                    row.Note,
                    row.ManualDelivery == true);
            }).ToList();
        }, cancellationToken);

    public Task<FlowModel?> FindFlowAsync(int id, CancellationToken cancellationToken, int? operatorUserId = null) =>
        gateway.ReadAsync(async (database, token) =>
        {
            await EnsureExtractionColumnAsync(database, token).ConfigureAwait(false);
            if (operatorUserId is int userId && !await IsFlowAssignedAsync(database, userId, id, token).ConfigureAwait(false))
            {
                return null;
            }

            var row = await database.Flussi.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false);
            if (row is null)
            {
                return null;
            }

            var data = await database.DatiFlusso.AsNoTracking().Where(item => item.FlowId == id && item.Deleted != true).OrderBy(item => item.Progressive).ToListAsync(token).ConfigureAwait(false);
            var schemas = await database.Schemi.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var outputs = await database.Output.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            var schedule = await database.Pianificazioni.AsNoTracking().FirstOrDefaultAsync(item => item.ItemId == id && item.Deleted != true, token).ConfigureAwait(false);
            return ToFlow(row, data, schemas, outputs, schedule);
        }, cancellationToken);

    public async Task<int> SaveFlowAsync(int? id, SaveFlow command, bool creating, CancellationToken cancellationToken, bool recipientsOnly = false, int operatorUserId = 0)
    {
        if (recipientsOnly)
        {
            return await SaveExtractionRecipientsAsync(id, command, operatorUserId, cancellationToken).ConfigureAwait(false);
        }

        var saved = await gateway.ReadAsync(async (database, token) =>
        {
            await EnsureLookupsAsync(database, token).ConfigureAwait(false);
            await RejectExtractionWithoutExcelAsync(database, command, token).ConfigureAwait(false);
            var row = await TrackFlowAsync(database, id, token).ConfigureAwait(false);
            if (!creating)
            {
                EnsureUnchanged(row.LastUpd, command.ExpectedLastUpdate);
            }

            ApplyFlow(row, command, creating);
            if (id is null)
            {
                database.Flussi.Add(row);
            }

            return row;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        await gateway.ReadAsync(async (database, token) =>
        {
            await ReplaceFlowDataAsync(database, saved.Id, command, token).ConfigureAwait(false);
            await UpsertScheduleAsync(database, saved.Id, command, token).ConfigureAwait(false);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        return saved.Id;
    }

    public async Task DeleteFlowAsync(int id, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync((database, token) => TrackFlowAsync(database, id, token), cancellationToken).ConfigureAwait(false);
        RegistryGateway.EnsureMutable(row.IsSystem);
        row.Deleted = true;
        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> CloneFlowAsync(int id, CloneFlow command, CancellationToken cancellationToken)
    {
        var source = await FindFlowAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new RegistryNotFoundException("Flusso non trovato", "Nessun flusso corrisponde all'id richiesto.");
        var copy = new SaveFlow(
            Suffix(source.Description, 500),
            source.FlowTypeId,
            command.CompanyId,
            command.PlantId,
            command.ActorId,
            command.DocTypeId,
            source.DeliveryTypeId,
            null,
            false,
            source.SpHostInfoMaster,
            source.Note,
            source.Scheduled,
            source.ManualDelivery,
            source.NotificationMail,
            source.NotificationMailKo,
            source.MailTo,
            source.MailCcn,
            source.MailBcn,
            source.MailSubject,
            source.MailBody,
            false,
            false,
            source.Schedule,
            source.FlowData.Select(row => row with { Id = null, Password = null, ClearPassword = false }).ToList());
        var created = await SaveFlowAsync(null, copy, true, cancellationToken).ConfigureAwait(false);
        await gateway.ReadAsync(async (database, token) =>
        {
            var origin = await database.DatiFlusso.AsNoTracking().Where(item => item.FlowId == id && item.Deleted != true).OrderBy(item => item.Progressive).ToListAsync(token).ConfigureAwait(false);
            var clones = await database.DatiFlusso.Where(item => item.FlowId == created && item.Deleted != true).OrderBy(item => item.Progressive).ToListAsync(token).ConfigureAwait(false);
            for (var index = 0; index < Math.Min(origin.Count, clones.Count); index++)
            {
                clones[index].SourcePassword = origin[index].SourcePassword;
                clones[index].SshKey = origin[index].SshKey;
                clones[index].FileNameHostProcedure = origin[index].FileNameHostProcedure;
                clones[index].RecordTypeId ??= origin[index].RecordTypeId;
                clones[index].DestinationTypeId ??= origin[index].DestinationTypeId;
                clones[index].FileEncode ??= origin[index].FileEncode;
            }

            var connection = await database.Flussi.AsNoTracking().Where(item => item.Id == id).Select(item => item.OracleConnectionString).FirstOrDefaultAsync(token).ConfigureAwait(false);
            var target = await database.Flussi.FirstAsync(item => item.Id == created, token).ConfigureAwait(false);
            target.OracleConnectionString = connection;
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        return created;
    }

    public async Task SetFlowActiveAsync(int id, bool active, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync((database, token) => TrackFlowAsync(database, id, token), cancellationToken).ConfigureAwait(false);
        if (active)
        {
            RejectRealExecution("Attivazione flusso.");
            if (row.IsTest == true)
            {
                throw new RegistryConstraintException("Non attivare un flusso con Test ON.");
            }
        }

        row.Active = active;
        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SetFlowTestAsync(int id, bool test, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync((database, token) => TrackFlowAsync(database, id, token), cancellationToken).ConfigureAwait(false);
        if (test && row.Active == true)
        {
            throw new RegistryConstraintException("Il Test ON richiede un flusso disattivo.");
        }

        row.IsTest = test;
        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> MoveTestStepAsync(int id, int delta, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync((database, token) => TrackFlowAsync(database, id, token), cancellationToken).ConfigureAwait(false);
        row.TestStep = Math.Clamp((row.TestStep ?? 0) + delta, 0, 5);
        row.LastUpd = DateTime.Now;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        return row.TestStep ?? 0;
    }

    public async Task<FlowTestResult> RunTestAsync(int id, int buttonId, int? hostStep, CancellationToken cancellationToken)
    {
        if (buttonId is not (1 or 2 or 4 or 5))
        {
            throw new RegistryNotFoundException("Passo sconosciuto", "I passi eseguibili sono gateway, anteprima, trasmissione e connessione.");
        }

        var flow = await FindFlowAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new RegistryNotFoundException("Flusso non trovato", "Nessun flusso corrisponde all'id richiesto.");
        var label = buttonId switch
        {
            1 => "Test Gateway",
            2 => "Preview",
            5 => "Test connection oracle",
            _ => "Test transmission",
        };
        if (flow.Active)
        {
            return new FlowTestResult(buttonId, label, false, "Il flusso è attivo: le prove restano bloccate.");
        }

        if (!flow.IsTest)
        {
            return new FlowTestResult(buttonId, label, false, "Le prove richiedono Test ON e flusso disattivo.");
        }

        if (!AllowRealExecution)
        {
            return new FlowTestResult(buttonId, label, false, "Esecuzione reale disabilitata.");
        }

        if (buttonId == 5)
        {
            var probe = await TestOracleConnectionAsync(id, flow.PlantId, null, cancellationToken).ConfigureAwait(false);
            return new FlowTestResult(buttonId, label, probe.Reachable, probe.Message);
        }

        var started = DateTime.Now;
        var retries = await ReadRetryAsync("COUNT_RETRY_TEST", cancellationToken).ConfigureAwait(false);
        var delay = await ReadRetryAsync("DELAY_RETRY_TEST", cancellationToken).ConfigureAwait(false);
        for (var attempt = 0; attempt < retries; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }

            var outcome = await ReadServiceTestAsync(id, buttonId, started, cancellationToken).ConfigureAwait(false);
            if (outcome is not null)
            {
                var step = HostStepLabel(hostStep);
                var message = step is null ? outcome.Value.Message : step + ". " + outcome.Value.Message;
                return new FlowTestResult(buttonId, label, outcome.Value.Ok, message);
            }
        }

        return new FlowTestResult(buttonId, label, false, "Il servizio non ha restituito l'esito del test.");
    }

    private async Task<int> ReadRetryAsync(string key, CancellationToken cancellationToken)
    {
        var raw = await ConfigurationValueAsync(key, cancellationToken).ConfigureAwait(false);
        if (int.TryParse(raw, out var value) && value > 0)
        {
            return value;
        }

        throw new RegistryConstraintException("Manca la chiave " + key + " in MRC_CONFIGURAZIONI.");
    }

    private Task<(bool Ok, string Message)?> ReadServiceTestAsync(int flowId, int buttonId, DateTime started, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var row = await database.TestFlusso.AsNoTracking()
                .Where(item => item.FlowId == flowId && item.ButtonId == buttonId && item.LastUpd >= started)
                .OrderByDescending(item => item.LastUpd)
                .ThenByDescending(item => item.Id)
                .FirstOrDefaultAsync(token)
                .ConfigureAwait(false);
            if (row is null)
            {
                return ((bool Ok, string Message)?)null;
            }

            var ok = row.StatusCode == 1 || row.Status == 1;
            return (ok, ok ? "Esito servizio." : "Esito servizio negativo.");
        }, cancellationToken);

    private static string? HostStepLabel(int? hostStep) => hostStep switch
    {
        140 => "Elaborazione dati",
        150 => "Inserimento dati DEM",
        155 => "155",
        160 => "Inserimento dati HOST",
        170 => "Controllo dati HOST",
        180 => "Esecuzione procedura HOST",
        _ => null,
    };

    public async Task<FlowConnectionProbe> TestOracleConnectionAsync(int? flowId, int? plantId, string? connectionString, CancellationToken cancellationToken)
    {
        var value = await ResolveOracleConnectionAsync(flowId, plantId, connectionString, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(value))
        {
            return new FlowConnectionProbe(false, "Nessuna connessione da provare.");
        }

        try
        {
            await using var connection = await OpenOracleAsync(value, cancellationToken).ConfigureAwait(false);
            return new FlowConnectionProbe(true, "Connessione ok");
        }
        catch (OracleException exception)
        {
            return new FlowConnectionProbe(false, $"Connessione non riuscita (ORA-{exception.Number}).");
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return new FlowConnectionProbe(false, "Stringa di connessione non valida.");
        }
    }

    public async Task<FlowHostProcedures> ListHostProceduresAsync(int? flowId, int? plantId, string? connectionString, CancellationToken cancellationToken)
    {
        var value = await ResolveOracleConnectionAsync(flowId, plantId, connectionString, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(value))
        {
            return new FlowHostProcedures(false, "Nessuna connessione da provare.", []);
        }

        try
        {
            await using var connection = await OpenOracleAsync(value, cancellationToken).ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.CommandTimeout = 30;
            command.CommandText = """
                SELECT name
                FROM (
                    SELECT DISTINCT object_name || '.' || procedure_name AS name
                    FROM all_procedures
                    WHERE owner = 'EASY_DEM'
                      AND object_type = 'PACKAGE'
                      AND procedure_name IS NOT NULL
                    UNION
                    SELECT DISTINCT object_name
                    FROM all_procedures
                    WHERE owner = 'EASY_DEM'
                      AND object_type IN ('PROCEDURE', 'FUNCTION')
                )
                ORDER BY name
                """;
            var names = new List<string>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (reader.IsDBNull(0))
                {
                    continue;
                }

                var name = (reader.GetValue(0)?.ToString() ?? "").Trim();
                if (name.Length is > 0 and <= 200)
                {
                    names.Add(name);
                }
            }

            var message = names.Count == 0 ? "Nessuna procedura per l'utente easy_dem." : "";
            return new FlowHostProcedures(true, message, names);
        }
        catch (OracleException exception)
        {
            return new FlowHostProcedures(false, $"Procedure non disponibili (ORA-{exception.Number}).", []);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return new FlowHostProcedures(false, "Stringa di connessione non valida.", []);
        }
    }

    private async Task<string?> ResolveOracleConnectionAsync(int? flowId, int? plantId, string? connectionString, CancellationToken cancellationToken)
    {
        var value = connectionString?.Trim();
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return await gateway.ReadAsync(async (database, token) =>
        {
            if (flowId is int id)
            {
                var saved = await database.Flussi.AsNoTracking().Where(item => item.Id == id).Select(item => item.OracleConnectionString).FirstOrDefaultAsync(token).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(saved))
                {
                    return saved;
                }
            }

            if (plantId is int plant)
            {
                return await database.Stabilimenti.AsNoTracking().Where(item => item.Id == plant).Select(item => item.OracleConnectionString).FirstOrDefaultAsync(token).ConfigureAwait(false);
            }

            return null;
        }, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<OracleConnection> OpenOracleAsync(string connectionString, CancellationToken cancellationToken)
    {
        var builder = new OracleConnectionStringBuilder(connectionString)
        {
            ConnectionTimeout = 8,
        };
        var connection = new OracleConnection(builder.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public Task<IReadOnlyList<MappingView>> MappingAsync(int flowId, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            await EnsureExtractionColumnAsync(database, token).ConfigureAwait(false);
            var data = await database.DatiFlusso.AsNoTracking().Where(item => item.FlowId == flowId && item.Deleted != true).OrderBy(item => item.Progressive).ToListAsync(token).ConfigureAwait(false);
            var schemaIds = data.Select(item => item.SchemaId).Distinct().ToList();
            var outputIds = data.Select(item => item.OutputId).Where(item => item is > 0).Distinct().ToList();
            await EnsureSchemaHeaderColumnAsync(database, token).ConfigureAwait(false);
            var schemaFields = await database.CampiSchema.AsNoTracking().Where(item => schemaIds.Contains(item.SchemaId) && item.Deleted != true && item.IsHeader != true).ToListAsync(token).ConfigureAwait(false);
            var outputFields = await database.CampiOutput.AsNoTracking().Where(item => outputIds.Contains(item.OutputId) && item.Deleted != true).ToListAsync(token).ConfigureAwait(false);
            var copies = await database.OutputFlusso.AsNoTracking().Where(item => item.FlowId == flowId && item.Deleted != true).ToListAsync(token).ConfigureAwait(false);
            var schemas = await database.Schemi.AsNoTracking().Where(item => schemaIds.Contains(item.Id)).ToListAsync(token).ConfigureAwait(false);
            var outputs = await database.Output.AsNoTracking().Where(item => outputIds.Contains(item.Id)).ToListAsync(token).ConfigureAwait(false);
            var types = await database.TipiCampoSchema.AsNoTracking().ToListAsync(token).ConfigureAwait(false);
            return (IReadOnlyList<MappingView>)data.Select(item =>
            {
                var fields = schemaFields.Where(field => field.SchemaId == item.SchemaId).OrderBy(field => field.Position).ToList();
                var catalog = outputFields.Where(field => field.OutputId == item.OutputId).OrderBy(field => field.Position).ToList();
                var rows = catalog.Select(field =>
                {
                    var match = fields.FirstOrDefault(schemaField => string.Equals(schemaField.Name, field.Name, StringComparison.Ordinal));
                    var position = field.Position ?? 0;
                    var old = match?.Position;
                    var skip = match?.Skip == true;
                    return new MappingRow(
                        null,
                        match?.Id,
                        field.Id,
                        position,
                        old,
                        skip,
                        CatalogRules.MappingState(skip, position, old),
                        field.Name,
                        field.FixedValue,
                        types.FirstOrDefault(type => type.Id == match?.TypeId)?.Code,
                        match?.Name,
                        match?.SourceName,
                        match?.Required == true,
                        match?.Skip == true,
                        match?.Trim == true,
                        match?.IsKey == true,
                        match?.IsRecordTypeIdentifier == true,
                        match?.Align,
                        match?.MinusPosition,
                        match?.Factor,
                        match?.Filler);
                }).ToList();
                var fieldRows = fields.Select(field => new MappingSchemaField(
                    field.Id,
                    field.Position ?? 0,
                    field.SourceName,
                    field.Name,
                    types.FirstOrDefault(type => type.Id == field.TypeId)?.Code,
                    field.Required == true,
                    field.Skip == true,
                    field.IsKey == true,
                    field.IsRecordTypeIdentifier == true,
                    copies.Any(row => row.FieldId == field.Id))).ToList();
                var flowOutputs = copies
                    .Select(copy => new { copy, field = fields.FirstOrDefault(field => field.Id == copy.FieldId) })
                    .Where(pair => pair.field is not null)
                    .OrderBy(pair => pair.copy.Position)
                    .ThenBy(pair => pair.copy.Id)
                    .Select(pair => new MappingFlowOutput(
                        pair.copy.Id,
                        pair.field!.Id,
                        pair.copy.Position ?? 0,
                        pair.copy.Name,
                        pair.copy.FixedValue,
                        types.FirstOrDefault(type => type.Id == pair.field.TypeId)?.Code,
                        pair.field.Name,
                        pair.field.Required == true,
                        pair.field.Skip == true,
                        pair.field.Trim == true,
                        pair.field.IsKey == true,
                        pair.field.IsRecordTypeIdentifier == true,
                        pair.field.Align,
                        pair.field.MinusPosition,
                        pair.field.Factor,
                        pair.field.Filler))
                    .ToList();
                return new MappingView(item.Id, item.Description, item.SchemaId, schemas.FirstOrDefault(schema => schema.Id == item.SchemaId)?.Description, item.OutputId, outputs.FirstOrDefault(output => output.Id == item.OutputId)?.Description, fields.Count, rows, fieldRows, flowOutputs);
            }).ToList();
        }, cancellationToken);

    public async Task AddOutputAsync(int flowId, int flowDataId, int? schemaFieldId, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            await EnsureExtractionColumnAsync(database, token).ConfigureAwait(false);
            var data = await database.DatiFlusso.AsNoTracking().FirstOrDefaultAsync(item => item.Id == flowDataId && item.FlowId == flowId && item.Deleted != true, token).ConfigureAwait(false)
                ?? throw new RegistryNotFoundException("Flow data non trovato", "La riga non appartiene al flusso.");
            if (data.OutputId is null or 0)
            {
                throw new RegistryConstraintException("Questo flow data non ha un output di catalogo da copiare.");
            }

            var catalog = await database.CampiOutput.AsNoTracking().Where(item => item.OutputId == data.OutputId && item.Deleted != true).ToListAsync(token).ConfigureAwait(false);
            await EnsureSchemaHeaderColumnAsync(database, token).ConfigureAwait(false);
            var schemaFields = await database.CampiSchema.AsNoTracking().Where(item => item.SchemaId == data.SchemaId && item.Deleted != true && item.IsHeader != true).ToListAsync(token).ConfigureAwait(false);
            var existing = await database.OutputFlusso.Where(item => item.FlowId == flowId && item.Deleted != true).ToListAsync(token).ConfigureAwait(false);
            if (schemaFieldId is int selectedId)
            {
                var selected = schemaFields.FirstOrDefault(item => item.Id == selectedId)
                    ?? throw new RegistryConstraintException("Il campo non appartiene allo schema di questo flow data.");
                if (existing.Any(item => item.FieldId == selected.Id))
                {
                    throw new RegistryConstraintException("Il campo è già presente nel flow output.");
                }

                var catalogField = catalog.FirstOrDefault(item => string.Equals(item.Name, selected.Name, StringComparison.Ordinal));
                database.OutputFlusso.Add(OutputCopy(flowId, selected.Id, catalogField?.Position ?? selected.Position, catalogField?.Name ?? selected.Name, catalogField?.FixedValue));
                RegistryGateway.TouchInsert(database.OutputFlusso.Local.Last(), gateway.Stamp());
                return 0;
            }

            foreach (var field in catalog)
            {
                var match = schemaFields.FirstOrDefault(item => string.Equals(item.Name, field.Name, StringComparison.Ordinal));
                if (match is null || existing.Any(item => item.FieldId == match.Id))
                {
                    continue;
                }

                database.OutputFlusso.Add(OutputCopy(flowId, match.Id, field.Position, field.Name, field.FixedValue));
                RegistryGateway.TouchInsert(database.OutputFlusso.Local.Last(), gateway.Stamp());
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveMappingAsync(int flowId, int flowDataId, SaveMappingRow row, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            await EnsureExtractionColumnAsync(database, token).ConfigureAwait(false);
            var data = await database.DatiFlusso.AsNoTracking().FirstOrDefaultAsync(item => item.Id == flowDataId && item.FlowId == flowId && item.Deleted != true, token).ConfigureAwait(false)
                ?? throw new RegistryNotFoundException("Flow data non trovato", "La riga non appartiene al flusso.");
            await EnsureSchemaHeaderColumnAsync(database, token).ConfigureAwait(false);
            var field = await database.CampiSchema.AsNoTracking().FirstOrDefaultAsync(item => item.Id == row.SchemaFieldId && item.SchemaId == data.SchemaId && item.Deleted != true && item.IsHeader != true, token).ConfigureAwait(false)
                ?? throw new RegistryConstraintException("Il campo non appartiene allo schema di questo flow data.");
            var target = row.FlowOutputId is int existingId
                ? await database.OutputFlusso.FirstOrDefaultAsync(item => item.Id == existingId && item.FlowId == flowId, token).ConfigureAwait(false)
                : await database.OutputFlusso.FirstOrDefaultAsync(item => item.FlowId == flowId && item.FieldId == field.Id && item.Deleted != true, token).ConfigureAwait(false);
            if (target is null)
            {
                target = new MrcOutputFlusso { FlowId = flowId, Active = true, Deleted = false, Hidden = false, IsSystem = false };
                RegistryGateway.TouchInsert(target, gateway.Stamp());
                database.OutputFlusso.Add(target);
            }
            else
            {
                RegistryGateway.TouchUpdate(target, gateway.Stamp());
            }

            target.FieldId = field.Id;
            target.Position = row.Position;
            target.Name = Blank(row.OutputName);
            target.FixedValue = Blank(row.FixedValue);
            target.LastUpd = DateTime.Now;
            target.Deleted = false;
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteMappingAsync(int flowId, int flowDataId, int flowOutputId, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            await EnsureExtractionColumnAsync(database, token).ConfigureAwait(false);
            var data = await database.DatiFlusso.AsNoTracking().FirstOrDefaultAsync(item => item.Id == flowDataId && item.FlowId == flowId && item.Deleted != true, token).ConfigureAwait(false)
                ?? throw new RegistryNotFoundException("Flow data non trovato", "La riga non appartiene al flusso.");
            var target = await database.OutputFlusso.FirstOrDefaultAsync(item => item.Id == flowOutputId && item.FlowId == flowId && item.Deleted != true, token).ConfigureAwait(false)
                ?? throw new RegistryNotFoundException("Riga di output non trovata", "La riga non appartiene al flusso.");
            await EnsureSchemaHeaderColumnAsync(database, token).ConfigureAwait(false);
            var field = await database.CampiSchema.AsNoTracking().FirstOrDefaultAsync(item => item.Id == target.FieldId && item.SchemaId == data.SchemaId && item.Deleted != true && item.IsHeader != true, token).ConfigureAwait(false);
            if (field is null)
            {
                throw new RegistryConstraintException("La riga non appartiene allo schema di questo flow data.");
            }

            target.Deleted = true;
            target.LastUpd = DateTime.Now;
            RegistryGateway.TouchUpdate(target, gateway.Stamp());
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ReorderMappingAsync(int flowId, int flowDataId, IReadOnlyList<int> ids, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync(async (database, token) =>
        {
            await EnsureExtractionColumnAsync(database, token).ConfigureAwait(false);
            var data = await database.DatiFlusso.AsNoTracking().FirstOrDefaultAsync(item => item.Id == flowDataId && item.FlowId == flowId && item.Deleted != true, token).ConfigureAwait(false)
                ?? throw new RegistryNotFoundException("Flow data non trovato", "La riga non appartiene al flusso.");
            await EnsureSchemaHeaderColumnAsync(database, token).ConfigureAwait(false);
            var fieldIds = await database.CampiSchema.AsNoTracking().Where(item => item.SchemaId == data.SchemaId && item.Deleted != true && item.IsHeader != true).Select(item => item.Id).ToListAsync(token).ConfigureAwait(false);
            var stored = await database.OutputFlusso.Where(item => item.FlowId == flowId && item.Deleted != true).ToListAsync(token).ConfigureAwait(false);
            var rows = stored.Where(item => item.FieldId is int fieldId && fieldIds.Contains(fieldId)).ToList();
            if (rows.Count != ids.Count || ids.Any(id => rows.All(row => row.Id != id)))
            {
                throw new RegistryConstraintException("L'ordine non corrisponde alle righe del flow output.");
            }

            for (var index = 0; index < ids.Count; index++)
            {
                var row = rows.First(item => item.Id == ids[index]);
                row.Position = index + 1;
                row.LastUpd = DateTime.Now;
                RegistryGateway.TouchUpdate(row, gateway.Stamp());
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private static MrcOutputFlusso OutputCopy(int flowId, int fieldId, int? position, string? name, string? fixedValue) =>
        new()
        {
            FlowId = flowId,
            FieldId = fieldId,
            Position = position,
            Name = name,
            FixedValue = fixedValue,
            LastUpd = DateTime.Now,
            Active = true,
            Deleted = false,
            Hidden = false,
            IsSystem = false,
        };

    public Task<IReadOnlyList<FlowDocumentItem>> DocumentsAsync(int flowId, CancellationToken cancellationToken) =>
        gateway.ReadAsync(async (database, token) =>
        {
            var rows = await database.DocumentiFlusso.AsNoTracking().Where(item => item.FlowId == flowId && item.Deleted != true).OrderByDescending(item => item.UploadedAt).ToListAsync(token).ConfigureAwait(false);
            return (IReadOnlyList<FlowDocumentItem>)rows.Select(row => new FlowDocumentItem(row.Guid, row.Name, row.Description, row.Note, row.UploadedAt)).ToList();
        }, cancellationToken);

    public async Task<FlowDocumentItem> AddDocumentAsync(int flowId, string fileName, byte[] content, string? description, string? note, CancellationToken cancellationToken)
    {
        await gateway.ReadAsync((database, token) => TrackFlowAsync(database, flowId, token), cancellationToken).ConfigureAwait(false);
        var guid = Guid.NewGuid().ToString("N");
        var safeName = Path.GetFileName(fileName);
        var extension = Path.GetExtension(safeName).TrimStart('.');
        if (extension.Length > 5)
        {
            extension = extension[..5];
        }

        var production = await ProductionFolderAsync(DocumentRoot, cancellationToken).ConfigureAwait(false);
        if (!FolderWritable(production))
        {
            throw new RegistryConstraintException("Gli allegati restano in sola lettura: la cartella MASTER_STORAGE_DOCUMENTS non è scrivibile.");
        }

        var folder = Path.Combine(production!, flowId.ToString());
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, guid);
        await File.WriteAllBytesAsync(path, content, cancellationToken).ConfigureAwait(false);
        var row = new MrcDocumentoFlusso
        {
            Guid = guid,
            FlowId = flowId,
            FileRoot = DocumentRoot,
            FilePath = path,
            Name = safeName.Length > 200 ? safeName[..200] : safeName,
            Extension = extension,
            Description = description,
            Note = Blank(note),
            UploadedAt = DateTime.Now,
            Active = true,
            Deleted = false,
            Hidden = false,
            IsSystem = false,
        };
        await gateway.ReadAsync(async (database, token) =>
        {
            RegistryGateway.TouchInsert(row, gateway.Stamp());
            database.DocumentiFlusso.Add(row);
            await Task.CompletedTask.ConfigureAwait(false);
            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        return new FlowDocumentItem(guid, row.Name, row.Description, row.Note, row.UploadedAt);
    }

    public async Task UpdateDocumentAsync(int flowId, string guid, SaveFlowDocument command, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            (database, token) => database.DocumentiFlusso.FirstOrDefaultAsync(item => item.Guid == guid && item.FlowId == flowId && item.Deleted != true, token),
            cancellationToken).ConfigureAwait(false) ?? throw new RegistryNotFoundException("Allegato non trovato", "Il documento non appartiene al flusso.");
        row.Description = command.Description;
        row.Note = Blank(command.Note);
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(string Name, byte[] Content)?> ReadDocumentAsync(int flowId, string guid, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            (database, token) => database.DocumentiFlusso.AsNoTracking().FirstOrDefaultAsync(item => item.Guid == guid && item.FlowId == flowId && item.Deleted != true, token),
            cancellationToken).ConfigureAwait(false);
        var path = await ResolveDocumentPathAsync(row, flowId, cancellationToken).ConfigureAwait(false);
        if (path is null)
        {
            return null;
        }

        return (row!.Name ?? "allegato", await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false));
    }

    public async Task DeleteDocumentAsync(int flowId, string guid, CancellationToken cancellationToken)
    {
        var row = await gateway.ReadAsync(
            (database, token) => database.DocumentiFlusso.FirstOrDefaultAsync(item => item.Guid == guid && item.FlowId == flowId && item.Deleted != true, token),
            cancellationToken).ConfigureAwait(false) ?? throw new RegistryNotFoundException("Allegato non trovato", "Il documento non appartiene al flusso.");
        row.Deleted = true;
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task ReplaceFlowDataAsync(MercurioDbContext database, int flowId, SaveFlow command, CancellationToken cancellationToken)
    {
        var existing = await database.DatiFlusso.Where(item => item.FlowId == flowId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var kept = new HashSet<int>();
        var index = 1;
        foreach (var item in command.FlowData ?? [])
        {
            var row = item.Id is int dataId ? existing.FirstOrDefault(candidate => candidate.Id == dataId && candidate.FlowId == flowId) : null;
            if (row is null)
            {
                row = new MrcDatoFlusso { FlowId = flowId, Active = true, Deleted = false, Hidden = false, IsSystem = false };
                RegistryGateway.TouchInsert(row, gateway.Stamp());
                database.DatiFlusso.Add(row);
            }
            else
            {
                kept.Add(row.Id);
                row.Deleted = false;
                RegistryGateway.TouchUpdate(row, gateway.Stamp());
            }

            var created = item.Id is null;
            ApplyFlowData(row, item, command.DeliveryTypeId, index++);
            if (created && item.CopyPasswordFromId is int sourceId && string.IsNullOrEmpty(item.Password) && !item.ClearPassword)
            {
                var source = existing.FirstOrDefault(candidate => candidate.Id == sourceId && candidate.FlowId == flowId && candidate.Deleted != true);
                if (source is not null)
                {
                    row.SourcePassword = source.SourcePassword;
                }
            }
        }

        foreach (var row in existing.Where(item => item.Deleted != true && !kept.Contains(item.Id)))
        {
            row.Deleted = true;
            RegistryGateway.TouchUpdate(row, gateway.Stamp());
        }
    }

    private async Task UpsertScheduleAsync(MercurioDbContext database, int flowId, SaveFlow command, CancellationToken cancellationToken)
    {
        if (command.Schedule is null)
        {
            return;
        }

        var stored = CatalogRules.EncodeSchedule(command.Schedule);
        var row = await database.Pianificazioni.FirstOrDefaultAsync(item => item.ItemId == flowId && item.Deleted != true, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            row = new MrcPianificazione { ItemId = flowId, Active = true, Deleted = false, Hidden = false, IsSystem = false };
            RegistryGateway.TouchInsert(row, gateway.Stamp());
            database.Pianificazioni.Add(row);
        }
        else
        {
            RegistryGateway.TouchUpdate(row, gateway.Stamp());
        }

        row.FrequencyType = stored.FrequencyType;
        row.Interval = stored.Interval;
        row.SubdayType = stored.SubdayType;
        row.SubdayInterval = stored.SubdayInterval;
        row.RelativeInterval = stored.RelativeInterval;
        row.RecurrenceFactor = stored.RecurrenceFactor;
        row.StartDate = stored.StartDate;
        row.EndDate = stored.EndDate;
        row.StartTime = stored.StartTime;
        row.EndTime = stored.EndTime;
        row.LastUpd = DateTime.Now;
        row.LastCheck ??= DateTime.Now;
    }

    private static void ApplyFlow(MrcFlusso row, SaveFlow command, bool creating)
    {
        row.Description = command.Description;
        row.FlowTypeId = command.FlowTypeId;
        row.CompanyId = command.CompanyId;
        row.PlantId = command.PlantId;
        row.ActorId = command.ActorId;
        row.DocTypeId = command.DocTypeId;
        row.DeliveryTypeId = command.DeliveryTypeId;
        if (command.ClearOracleConnectionString)
        {
            row.OracleConnectionString = null;
        }
        else if (!string.IsNullOrWhiteSpace(command.OracleConnectionString))
        {
            row.OracleConnectionString = command.OracleConnectionString;
        }

        row.SpHostInfoMaster = Blank(command.SpHostInfoMaster);
        row.Note = Blank(command.Note);
        row.Scheduled = command.Scheduled;
        row.ManualDelivery = command.DeliveryTypeId == CatalogRules.DeliveryRx ? false : command.ManualDelivery;
        row.NotificationMail = command.NotificationMail;
        row.NotificationMailKo = command.NotificationMailKo;
        row.MailTo = Blank(command.MailTo);
        row.MailCcn = Blank(command.MailCcn);
        row.MailBcn = Blank(command.MailBcn);
        row.MailSubject = Blank(command.MailSubject);
        row.MailBody = Blank(command.MailBody);
        row.LastUpd = DateTime.Now;
        row.Deleted ??= false;
        row.Hidden ??= false;
        row.IsSystem ??= false;
        row.TestStep ??= 0;
        if (creating)
        {
            row.Active = false;
            row.IsTest = command.IsTest;
            row.Guid = Guid.NewGuid();
            row.CreationDate = DateTime.Now;
            row.CommonTable = "TB_RX_COMMON";
            row.TestStep = 0;
        }
        else if (string.IsNullOrWhiteSpace(row.CommonTable))
        {
            row.CommonTable = "TB_RX_COMMON";
        }
    }

    private static void ApplyFlowData(MrcDatoFlusso row, FlowDataModel item, int? deliveryTypeId, int index)
    {
        var created = row.Id == 0;
        var channel = item.TransferTypeId is > 0 and < CatalogRules.TransferNd ? item.TransferTypeId : CatalogRules.TransferNd;
        var reception = deliveryTypeId == CatalogRules.DeliveryRx;
        row.Description = item.Description;
        row.SchemaId = item.SchemaId;
        if (reception || created)
        {
            row.OutputId = CatalogRules.OutputIdOf(deliveryTypeId, item.OutputId);
        }
        row.Progressive = item.Progressive ?? index;
        if (item.RecordTypeId is 1 or 2 or 3 or 6)
        {
            row.RecordTypeId = item.RecordTypeId;
        }
        else if (created)
        {
            row.RecordTypeId = null;
        }

        row.MultiHeader = item.MultiHeader;
        row.TransferTypeId = channel;
        if (created)
        {
            row.DestinationTypeId = reception ? CatalogRules.TransferNd : null;
        }
        row.SourceName = Blank(item.SourceName);
        row.SourcePath = Blank(item.SourcePath);
        row.SourceUsername = Blank(item.SourceUsername);
        if (item.ClearPassword)
        {
            row.SourcePassword = null;
        }
        else if (!string.IsNullOrEmpty(item.Password))
        {
            row.SourcePassword = item.Password;
        }

        row.Required = item.Required;
        row.KeyFile = item.KeyFile;
        row.FileUnique = item.FileUnique;
        row.FileAppend = item.FileAppend;
        row.TrafficLight = reception ? Blank(item.TrafficLight) : row.TrafficLight;
        if (reception || created)
        {
            row.RemoveNonCompliant = reception && item.RemoveNonCompliant;
            row.CheckHost = reception && item.CheckHost;
        }

        row.ErrorTypeId = reception ? item.ErrorTypeId : created ? null : row.ErrorTypeId;
        row.CheckHostProcedure = reception ? Blank(item.CheckHostProcedure) : row.CheckHostProcedure;
        row.HostProcedure = item.HostProcedure;
        row.MailInfoProcedure = Blank(item.MailInfoProcedure);
        row.Destination = reception ? Blank(item.Destination) : created ? null : row.Destination;
        row.MailTo = Blank(item.MailTo);
        row.MailCcn = Blank(item.MailCcn);
        row.MailBcn = Blank(item.MailBcn);
        row.MailSubject = Blank(item.MailSubject);
        row.MailBody = Blank(item.MailBody);
        row.Note = Blank(item.Note);
        if (reception || created)
        {
            row.LastFieldVariable = reception && item.LastFieldVariable;
        }

        if (!reception || created)
        {
            row.AcceptEmptyFile = !reception && item.AcceptEmptyFile;
        }
        if (item.FileEncode is not null || created)
        {
            row.FileEncode = item.FileEncode;
        }

        row.Extraction = item.Extraction;
        if (created)
        {
            row.Active = true;
        }
    }

    private async Task<int> SaveExtractionRecipientsAsync(int? id, SaveFlow command, int operatorUserId, CancellationToken cancellationToken)
    {
        if (id is null)
        {
            throw new RegistryConstraintException("Un operatore può modificare solo la mailing list dei destinatari di un flow data di estrazione.");
        }

        await gateway.ReadAsync(async (database, token) =>
        {
            await EnsureExtractionColumnAsync(database, token).ConfigureAwait(false);
            if (!await IsFlowAssignedAsync(database, operatorUserId, id.Value, token).ConfigureAwait(false))
            {
                throw new RegistryNotFoundException("Flusso non trovato", "Nessun flusso corrisponde all'id richiesto.");
            }

            var flow = await database.Flussi.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false)
                ?? throw new RegistryNotFoundException("Flusso non trovato", "Nessun flusso corrisponde all'id richiesto.");
            EnsureUnchanged(flow.LastUpd, command.ExpectedLastUpdate);
            var rows = await database.DatiFlusso.Where(item => item.FlowId == id && item.Deleted != true).ToListAsync(token).ConfigureAwait(false);
            var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var index = 1;
            foreach (var item in command.FlowData ?? [])
            {
                var row = item.Id is int dataId ? rows.FirstOrDefault(candidate => candidate.Id == dataId && candidate.Extraction == true) : null;
                if (row is not null)
                {
                    var mail = item.MailTo?.Trim();
                    var prefix = "flowData." + index + ".mailTo";
                    if (mail is { Length: > 3800 })
                    {
                        errors[prefix] = ["Il destinatario supera i 3800 caratteri."];
                    }
                    else if (flow.DeliveryTypeId == CatalogRules.DeliveryTx && row.TransferTypeId == CatalogRules.ChannelMail && string.IsNullOrWhiteSpace(mail))
                    {
                        errors[prefix] = ["Il destinatario della consegna è obbligatorio."];
                    }
                    else
                    {
                        row.MailTo = string.IsNullOrWhiteSpace(mail) ? null : mail;
                        RegistryGateway.TouchUpdate(row, gateway.Stamp());
                    }
                }

                index++;
            }

            if (errors.Count > 0)
            {
                throw new RegistryValidationException(errors);
            }

            var tracked = await database.Flussi.FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, token).ConfigureAwait(false);
            if (tracked is not null)
            {
                tracked.LastUpd = DateTime.Now;
                RegistryGateway.TouchUpdate(tracked, gateway.Stamp());
            }

            return 0;
        }, cancellationToken).ConfigureAwait(false);
        await gateway.SaveAsync(cancellationToken).ConfigureAwait(false);
        return id.Value;
    }

    private static async Task RejectExtractionWithoutExcelAsync(MercurioDbContext database, SaveFlow command, CancellationToken cancellationToken)
    {
        var rows = command.FlowData ?? [];
        if (!rows.Any(item => item.Extraction))
        {
            return;
        }

        var ids = rows.Where(item => item.Extraction && item.SchemaId is > 0).Select(item => item.SchemaId!.Value).Distinct().ToList();
        var schemas = await database.Schemi.AsNoTracking().Where(item => ids.Contains(item.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var index = 1;
        foreach (var item in rows)
        {
            if (item.Extraction)
            {
                var schema = schemas.FirstOrDefault(candidate => candidate.Id == item.SchemaId);
                if (schema is null || !CatalogRules.ExcelExtractionSchema(schema.DocFormatId, schema.ExcelTemplateId))
                {
                    errors["flowData." + index + ".extraction"] = ["L'estrazione è disponibile solo per uno schema con template Excel."];
                }
            }

            index++;
        }

        if (errors.Count > 0)
        {
            throw new RegistryValidationException(errors);
        }
    }

    private static async Task<HashSet<int>> AssignedFlowIdsAsync(MercurioDbContext database, int userId, CancellationToken cancellationToken)
    {
        var ids = await database.UtentiFlussi.AsNoTracking()
            .Where(row => row.IdUser == userId && row.Deleted != true && row.Active != false)
            .Select(row => row.IdFlow)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return ids.ToHashSet();
    }

    private static async Task<bool> IsFlowAssignedAsync(MercurioDbContext database, int userId, int flowId, CancellationToken cancellationToken)
    {
        var allowed = await AssignedFlowIdsAsync(database, userId, cancellationToken).ConfigureAwait(false);
        return allowed.Contains(flowId);
    }

    private static void EnsureUnchanged(DateTime? stored, DateTime? expected)
    {
        if (expected is null || stored is null || Stamp(stored.Value) != Stamp(expected.Value))
        {
            throw new RegistryConstraintException("Il flusso è stato modificato dopo l'apertura. Ricaricare prima di salvare.");
        }
    }

    private static DateTime Stamp(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second, DateTimeKind.Unspecified);

    private async Task<string?> ResolveDocumentPathAsync(MrcDocumentoFlusso? row, int flowId, CancellationToken cancellationToken)
    {
        if (row is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(row.FilePath) && File.Exists(row.FilePath))
        {
            return row.FilePath;
        }

        var production = await ProductionFolderAsync(DocumentRoot, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(production) && !string.IsNullOrWhiteSpace(row.FilePath))
        {
            var combined = Path.IsPathRooted(row.FilePath) ? row.FilePath : Path.Combine(production, row.FilePath);
            if (File.Exists(combined))
            {
                return combined;
            }

            var byName = Path.Combine(production, flowId.ToString(), Path.GetFileName(row.FilePath));
            if (File.Exists(byName))
            {
                return byName;
            }
        }

        var local = Path.Combine(LocalDocumentFolder(flowId), row.Guid);
        return File.Exists(local) ? local : null;
    }

    private async Task<MrcFlusso> TrackFlowAsync(MercurioDbContext database, int? id, CancellationToken cancellationToken)
    {
        if (id is null)
        {
            var created = new MrcFlusso();
            RegistryGateway.TouchInsert(created, gateway.Stamp());
            return created;
        }

        var row = await database.Flussi.FirstOrDefaultAsync(item => item.Id == id && item.Deleted != true, cancellationToken).ConfigureAwait(false)
            ?? throw new RegistryNotFoundException("Flusso non trovato", "Nessun flusso corrisponde all'id richiesto.");
        RegistryGateway.EnsureMutable(row.IsSystem);
        RegistryGateway.TouchUpdate(row, gateway.Stamp());
        return row;
    }

    private static FlowModel ToFlow(MrcFlusso row, List<MrcDatoFlusso> data, List<MrcSchema> schemas, List<MrcOutput> outputs, MrcPianificazione? schedule) =>
        new(
            row.Id,
            row.Description,
            row.FlowTypeId ?? 0,
            row.CompanyId ?? 0,
            row.PlantId ?? 0,
            row.ActorId ?? 0,
            row.DocTypeId ?? 0,
            row.DeliveryTypeId ?? 0,
            !string.IsNullOrWhiteSpace(row.OracleConnectionString),
            row.SpHostInfoMaster,
            row.Note,
            row.Scheduled == true,
            row.ManualDelivery == true,
            row.NotificationMail == true,
            row.NotificationMailKo == true,
            row.MailTo,
            row.MailCcn,
            row.MailBcn,
            row.MailSubject,
            row.MailBody,
            row.Active == true,
            row.IsTest == true,
            row.TestStep ?? 0,
            (row.Guid ?? Guid.Empty).ToString(),
            row.LastUpd,
            row.CreationDate,
            row.NextRun,
            row.LastRun,
            row.CurrentRun,
            schedule is null
                ? null
                : CatalogRules.DecodeSchedule(
                    schedule.FrequencyType ?? 4,
                    schedule.Interval ?? 1,
                    schedule.SubdayType ?? 1,
                    schedule.SubdayInterval ?? 0,
                    schedule.RelativeInterval ?? 0,
                    schedule.RecurrenceFactor ?? 0,
                    schedule.StartDate ?? 0,
                    schedule.EndDate ?? 99991231,
                    schedule.StartTime ?? 0,
                    schedule.EndTime ?? 0),
            data.Select(item => new FlowDataModel(
                item.Id,
                item.Description,
                item.SchemaId,
                schemas.FirstOrDefault(schema => schema.Id == item.SchemaId)?.Description,
                item.OutputId,
                outputs.FirstOrDefault(output => output.Id == item.OutputId)?.Description,
                item.Progressive,
                item.RecordTypeId,
                item.MultiHeader == true,
                item.TransferTypeId,
                item.SourceName,
                item.SourcePath,
                item.SourceUsername,
                !string.IsNullOrEmpty(item.SourcePassword),
                null,
                false,
                item.Required == true,
                item.KeyFile,
                item.FileUnique == true,
                item.FileAppend,
                item.TrafficLight,
                item.RemoveNonCompliant == true,
                item.ErrorTypeId,
                item.CheckHost == true,
                item.CheckHostProcedure,
                item.HostProcedure,
                item.MailInfoProcedure,
                item.Destination,
                item.MailTo,
                item.MailCcn,
                item.MailBcn,
                item.MailSubject,
                item.MailBody,
                item.Note,
                item.LastFieldVariable == true,
                item.AcceptEmptyFile == true,
                item.FileEncode,
                null,
                item.Extraction == true)).ToList());
}
