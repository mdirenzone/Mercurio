using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Catalog;

public sealed class SchemaService(ICatalogProcedures procedures)
{
    public Task<CatalogLookups> LookupsAsync(CancellationToken cancellationToken) =>
        procedures.LookupsAsync(cancellationToken);

    public Task<IReadOnlyList<SchemaModel>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListSchemasAsync(cancellationToken);

    public Task<SchemaModel?> FindAsync(int id, CancellationToken cancellationToken) =>
        procedures.FindSchemaAsync(id, cancellationToken);

    public Task<int> SaveAsync(int? id, SaveSchema command, CancellationToken cancellationToken)
    {
        Validate(command);
        return procedures.SaveSchemaAsync(id, command, cancellationToken);
    }

    public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
        procedures.DeleteSchemaAsync(id, cancellationToken);

    public Task<int> CloneAsync(int id, CancellationToken cancellationToken) =>
        procedures.CloneSchemaAsync(id, cancellationToken);

    public Task SetActiveAsync(int id, bool active, bool disableUsingFlows, CancellationToken cancellationToken) =>
        procedures.SetSchemaActiveAsync(id, active, disableUsingFlows, cancellationToken);

    public FilePreview Preview(byte[] content, int? formatId, string? separator, bool hasHeader, IReadOnlyList<SchemaFieldModel>? fields) =>
        CatalogRules.PreviewFile(content, formatId, separator, hasHeader, fields);

    public ProposedFields Propose(byte[] content, int? formatId, string? separator, bool hasHeader) =>
        CatalogRules.ProposeFields(content, formatId, separator, hasHeader);

    public NumberPreview FormatNumber(string? raw, int? decimals, string? thousand, string? decimalSeparator, string? minus, double? factor) =>
        CatalogRules.FormatNumber(raw, decimals, thousand, decimalSeparator, minus, factor);

    public string? DateSample(string? pattern) => CatalogRules.DateSample(pattern);

    private static void Validate(SaveSchema command)
    {
        var errors = new FieldErrors();
        errors.RequireMax("description", command.Description, 255, "La descrizione è obbligatoria.", "La descrizione supera i 255 caratteri.");
        if (command.DocFormatId is null)
        {
            errors.Add("docFormatId", "Il formato è obbligatorio.");
        }

        if (CatalogRules.SeparatorEnabled(command.DocFormatId) && command.SeparatorId is null)
        {
            errors.Add("separatorId", "Il separatore è obbligatorio per questo formato.");
        }

        if (CatalogRules.ExcelEnabled(command.DocFormatId) && command.ExcelTemplateId is null)
        {
            errors.Add("excelTemplateId", "Il template Excel è obbligatorio per questo formato.");
        }

        errors.OptionalMax("recordTypeIdentifier", command.RecordTypeIdentifier, 20, "L'identificatore di tipo record supera i 20 caratteri.");
        errors.OptionalMax("note", command.Note, 255, "La nota supera i 255 caratteri.");
        var position = 1;
        foreach (var field in command.Fields ?? [])
        {
            var prefix = "fields." + position;
            errors.RequireMax(prefix + ".sourceName", field.SourceName, 50, "Il nome sorgente è obbligatorio.", "Il nome sorgente supera i 50 caratteri.");
            errors.RequireMax(prefix + ".name", field.Name, 50, "Il nome campo è obbligatorio.", "Il nome campo supera i 50 caratteri.");
            if (field.TypeId is not (CatalogRules.TypeNumeric or CatalogRules.TypeString or CatalogRules.TypeDate))
            {
                errors.Add(prefix + ".typeId", "Il tipo campo è obbligatorio.");
            }

            if (CatalogRules.PositionsRequired(command.DocFormatId))
            {
                if (field.PosStart is null or < 0)
                {
                    errors.Add(prefix + ".posStart", "La posizione iniziale è obbligatoria e non può essere negativa.");
                }

                if (field.Length is null or < 1)
                {
                    errors.Add(prefix + ".length", "La lunghezza è obbligatoria e deve essere almeno 1.");
                }
            }

            if (field.TypeId == CatalogRules.TypeNumeric && field.Decimals is null)
            {
                errors.Add(prefix + ".decimals", "I decimali sono obbligatori per un campo numerico.");
            }

            if (field.TypeId == CatalogRules.TypeDate && field.DateFormatId is null)
            {
                errors.Add(prefix + ".dateFormatId", "Il formato data è obbligatorio.");
            }

            if (field.Align is not null && field.Align is not ("L" or "R"))
            {
                errors.Add(prefix + ".align", "L'allineamento è L oppure R.");
            }

            if (field.MinusPosition is not null && field.MinusPosition is not ("L" or "R"))
            {
                errors.Add(prefix + ".minusPosition", "La posizione del segno è L oppure R.");
            }

            if (field.Filler is { Length: > 1 })
            {
                errors.Add(prefix + ".filler", "Il filler è un solo carattere.");
            }

            errors.OptionalMax(prefix + ".fixedValue", field.FixedValue, 1000, "Il valore fisso supera i 1000 caratteri.");
            errors.OptionalMax(prefix + ".note", field.Note, 255, "La nota del campo supera i 255 caratteri.");
            position++;
        }

        errors.ThrowIfAny();
    }
}

public sealed class OutputService(ICatalogProcedures procedures)
{
    public Task<IReadOnlyList<OutputModel>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListOutputsAsync(cancellationToken);

    public Task<OutputModel?> FindAsync(int id, CancellationToken cancellationToken) =>
        procedures.FindOutputAsync(id, cancellationToken);

    public Task<int> SaveAsync(int? id, SaveOutput command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        errors.RequireMax("description", command.Description, 255, "La descrizione è obbligatoria.", "La descrizione supera i 255 caratteri.");
        errors.OptionalMax("note", command.Note, 255, "La nota supera i 255 caratteri.");
        var position = 1;
        foreach (var field in command.Fields ?? [])
        {
            errors.RequireMax("fields." + position + ".name", field.Name, 50, "Il nome colonna è obbligatorio.", "Il nome colonna supera i 50 caratteri.");
            errors.OptionalMax("fields." + position + ".fixedValue", field.FixedValue, 500, "Il valore fisso supera i 500 caratteri.");
            position++;
        }

        errors.ThrowIfAny();
        return procedures.SaveOutputAsync(id, command, cancellationToken);
    }

    public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
        procedures.DeleteOutputAsync(id, cancellationToken);

    public Task SetActiveAsync(int id, bool active, CancellationToken cancellationToken) =>
        procedures.SetOutputActiveAsync(id, active, cancellationToken);
}

public sealed class FlowService(ICatalogProcedures procedures)
{
    public Task<IReadOnlyList<FlowListItem>> ListAsync(CancellationToken cancellationToken, int? operatorUserId = null) =>
        procedures.ListFlowsAsync(cancellationToken, operatorUserId);

    public Task<FlowModel?> FindAsync(int id, CancellationToken cancellationToken, int? operatorUserId = null) =>
        procedures.FindFlowAsync(id, cancellationToken, operatorUserId);

    public Task<int> SaveAsync(int? id, SaveFlow command, CancellationToken cancellationToken, bool recipientsOnly = false, int operatorUserId = 0)
    {
        if (recipientsOnly)
        {
            return procedures.SaveFlowAsync(id, command, false, cancellationToken, true, operatorUserId);
        }

        if (command.DeliveryTypeId == CatalogRules.DeliveryRx)
        {
            command = command with { ManualDelivery = false };
        }

        Validate(command);
        return procedures.SaveFlowAsync(id, command, id is null, cancellationToken);
    }

    public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
        procedures.DeleteFlowAsync(id, cancellationToken);

    public Task<int> CloneAsync(int id, CloneFlow command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        RequireId(errors, "companyId", command.CompanyId, "L'azienda è obbligatoria.");
        RequireId(errors, "plantId", command.PlantId, "Lo stabilimento è obbligatorio.");
        RequireId(errors, "actorId", command.ActorId, "L'attore è obbligatorio.");
        RequireId(errors, "docTypeId", command.DocTypeId, "Il tipo documento è obbligatorio.");
        errors.ThrowIfAny();
        return procedures.CloneFlowAsync(id, command, cancellationToken);
    }

    public Task SetActiveAsync(int id, bool active, CancellationToken cancellationToken) =>
        procedures.SetFlowActiveAsync(id, active, cancellationToken);

    public Task SetTestAsync(int id, bool test, CancellationToken cancellationToken) =>
        procedures.SetFlowTestAsync(id, test, cancellationToken);

    public Task<int> MoveTestStepAsync(int id, int delta, CancellationToken cancellationToken) =>
        procedures.MoveTestStepAsync(id, delta, cancellationToken);

    public Task<FlowTestResult> RunTestAsync(int id, int buttonId, int? hostStep, CancellationToken cancellationToken) =>
        procedures.RunTestAsync(id, buttonId, hostStep, cancellationToken);

    public Task<FlowConnectionProbe> TestOracleConnectionAsync(FlowConnectionTest command, CancellationToken cancellationToken) =>
        procedures.TestOracleConnectionAsync(command.FlowId, command.PlantId, command.ConnectionString, cancellationToken);

    public Task<FlowHostProcedures> ListHostProceduresAsync(FlowConnectionTest command, CancellationToken cancellationToken) =>
        procedures.ListHostProceduresAsync(command.FlowId, command.PlantId, command.ConnectionString, cancellationToken);

    public Task<IReadOnlyList<MappingView>> MappingAsync(int id, CancellationToken cancellationToken) =>
        procedures.MappingAsync(id, cancellationToken);

    public Task AddOutputAsync(int id, int flowDataId, int? schemaFieldId, CancellationToken cancellationToken) =>
        procedures.AddOutputAsync(id, flowDataId, schemaFieldId is > 0 ? schemaFieldId : null, cancellationToken);

    public Task SaveMappingAsync(int id, int flowDataId, SaveMappingRow row, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        if (row.SchemaFieldId <= 0)
        {
            errors.Add("schemaFieldId", "Serve un campo dello schema a cui agganciare la riga.");
        }

        errors.OptionalMax("outputName", row.OutputName, 50, "Il nome colonna supera i 50 caratteri.");
        errors.OptionalMax("fixedValue", row.FixedValue, 500, "Il valore fisso supera i 500 caratteri.");
        errors.ThrowIfAny();
        return procedures.SaveMappingAsync(id, flowDataId, row, cancellationToken);
    }

    public Task DeleteMappingAsync(int id, int flowDataId, int flowOutputId, CancellationToken cancellationToken) =>
        procedures.DeleteMappingAsync(id, flowDataId, flowOutputId, cancellationToken);

    public Task ReorderMappingAsync(int id, int flowDataId, ReorderMapping command, CancellationToken cancellationToken)
    {
        var ids = command.Ids ?? [];
        var errors = new FieldErrors();
        if (ids.Count == 0)
        {
            errors.Add("ids", "Nessuna riga da riordinare.");
        }

        if (ids.Distinct().Count() != ids.Count)
        {
            errors.Add("ids", "L'ordine contiene righe ripetute.");
        }

        errors.ThrowIfAny();
        return procedures.ReorderMappingAsync(id, flowDataId, ids, cancellationToken);
    }

    public Task<IReadOnlyList<FlowDocumentItem>> DocumentsAsync(int id, CancellationToken cancellationToken) =>
        procedures.DocumentsAsync(id, cancellationToken);

    public Task<FlowDocumentItem> AddDocumentAsync(int id, string fileName, byte[] content, string? description, string? note, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        errors.RequireMax("description", description, 500, "La descrizione dell'allegato è obbligatoria.", "La descrizione supera i 500 caratteri.");
        errors.OptionalMax("note", note, 1000, "La nota supera i 1000 caratteri.");
        if (content.Length == 0)
        {
            errors.Add("file", "Il file è obbligatorio.");
        }

        if (content.Length > 5 * 1024 * 1024)
        {
            errors.Add("file", "Il file supera i 5 MB.");
        }

        errors.ThrowIfAny();
        return procedures.AddDocumentAsync(id, fileName, content, description, note, cancellationToken);
    }

    public Task UpdateDocumentAsync(int id, string guid, SaveFlowDocument command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        errors.RequireMax("description", command.Description, 500, "La descrizione dell'allegato è obbligatoria.", "La descrizione supera i 500 caratteri.");
        errors.OptionalMax("note", command.Note, 1000, "La nota supera i 1000 caratteri.");
        errors.ThrowIfAny();
        return procedures.UpdateDocumentAsync(id, guid, command, cancellationToken);
    }

    public Task<(string Name, byte[] Content)?> ReadDocumentAsync(int id, string guid, CancellationToken cancellationToken) =>
        procedures.ReadDocumentAsync(id, guid, cancellationToken);

    public Task DeleteDocumentAsync(int id, string guid, CancellationToken cancellationToken) =>
        procedures.DeleteDocumentAsync(id, guid, cancellationToken);

    private static void Validate(SaveFlow command)
    {
        var errors = new FieldErrors();
        errors.RequireMax("description", command.Description, 500, "La descrizione è obbligatoria.", "La descrizione supera i 500 caratteri.");
        RequireId(errors, "flowTypeId", command.FlowTypeId, "Il tipo flusso è obbligatorio.");
        RequireId(errors, "companyId", command.CompanyId, "L'azienda è obbligatoria.");
        RequireId(errors, "plantId", command.PlantId, "Lo stabilimento è obbligatorio.");
        RequireId(errors, "actorId", command.ActorId, "L'attore è obbligatorio.");
        RequireId(errors, "docTypeId", command.DocTypeId, "Il tipo documento è obbligatorio.");
        if (command.DeliveryTypeId is not (CatalogRules.DeliveryRx or CatalogRules.DeliveryTx))
        {
            errors.Add("deliveryTypeId", "La direzione è RX oppure TX.");
        }

        errors.OptionalMax("spHostInfoMaster", command.SpHostInfoMaster, 100, "Sp info master supera i 100 caratteri.");
        errors.OptionalMax("note", command.Note, 500, "La nota supera i 500 caratteri.");
        errors.OptionalMax("oracleConnectionString", command.OracleConnectionString, 500, "La stringa Oracle supera i 500 caratteri.");
        if (command.NotificationMail || command.NotificationMailKo)
        {
            errors.RequireMax("mailTo", command.MailTo, 256, "Il destinatario della notifica è obbligatorio.", "Il destinatario supera i 256 caratteri.");
            errors.RequireMax("mailSubject", command.MailSubject, 256, "L'oggetto della notifica è obbligatorio.", "L'oggetto supera i 256 caratteri.");
            errors.RequireMax("mailBody", command.MailBody, 500, "Il corpo della notifica è obbligatorio.", "Il corpo supera i 500 caratteri.");
        }
        else
        {
            errors.OptionalMax("mailTo", command.MailTo, 256, "Il destinatario supera i 256 caratteri.");
            errors.OptionalMax("mailSubject", command.MailSubject, 256, "L'oggetto supera i 256 caratteri.");
            errors.OptionalMax("mailBody", command.MailBody, 500, "Il corpo supera i 500 caratteri.");
        }

        errors.OptionalMax("mailCcn", command.MailCcn, 100, "Il campo ccn supera i 100 caratteri.");
        errors.OptionalMax("mailBcn", command.MailBcn, 100, "Il campo bcn supera i 100 caratteri.");
        if (command.DeliveryTypeId == CatalogRules.DeliveryRx)
        {
            command = command with { ManualDelivery = false };
        }

        if (command.Scheduled && command.Schedule is null)
        {
            errors.Add("schedule", "Un flusso pianificato ha bisogno della schedule.");
        }

        var index = 1;
        foreach (var row in command.FlowData ?? [])
        {
            var prefix = "flowData." + index;
            var reception = command.DeliveryTypeId == CatalogRules.DeliveryRx;
            errors.RequireMax(prefix + ".description", row.Description, 1020, "La descrizione del flow data è obbligatoria.", "La descrizione del flow data supera i 1020 caratteri.");
            if (row.SchemaId is null)
            {
                errors.Add(prefix + ".schemaId", "Lo schema è obbligatorio.");
            }

            errors.RequireMax(prefix + ".keyFile", row.KeyFile, 800, "Il key file è obbligatorio.", "Il key file supera gli 800 caratteri.");
            errors.RequireMax(prefix + ".hostProcedure", row.HostProcedure, 200, "La host procedure è obbligatoria.", "La host procedure supera i 200 caratteri.");
            errors.OptionalMax(prefix + ".mailInfoProcedure", row.MailInfoProcedure, 400, "La host procedure per la mail supera i 400 caratteri.");
            errors.OptionalMax(prefix + ".note", row.Note, 2000, "La nota supera i 2000 caratteri.");
            errors.OptionalMax(prefix + ".trafficLight", row.TrafficLight, 80, "Il semaforo supera gli 80 caratteri.");
            errors.OptionalMax(prefix + ".mailCcn", row.MailCcn, 400, "Il campo ccn supera i 400 caratteri.");
            errors.OptionalMax(prefix + ".mailBcn", row.MailBcn, 400, "Il campo bcn supera i 400 caratteri.");
            errors.OptionalMax(prefix + ".mailBody", row.MailBody, 2000, "Il corpo supera i 2000 caratteri.");

            var channel = row.TransferTypeId;
            var knownChannel = channel is 1 or 2 or 3 or 4 or CatalogRules.TransferNd;
            var fileChannel = channel is 1 or 2;
            var mailChannel = channel == CatalogRules.ChannelMail;
            var shareChannel = channel == 4;
            if (reception)
            {
                if (!knownChannel)
                {
                    errors.Add(prefix + ".transferTypeId", "Il tipo trasferimento è obbligatorio.");
                }

                if (row.ErrorTypeId is not (1 or 2))
                {
                    errors.Add(prefix + ".errorTypeId", "Il tipo errore è obbligatorio in ricezione.");
                }

                if (row.CheckHost)
                {
                    errors.RequireMax(prefix + ".checkHostProcedure", row.CheckHostProcedure, 200, "La check host procedure è obbligatoria.", "La check host procedure supera i 200 caratteri.");
                }
                else
                {
                    errors.OptionalMax(prefix + ".checkHostProcedure", row.CheckHostProcedure, 200, "La check host procedure supera i 200 caratteri.");
                }

                errors.RequireMax(prefix + ".destination", row.Destination, 400, "La destinazione è obbligatoria in ricezione.", "La destinazione supera i 400 caratteri.");
            }
            else
            {
                if (channel is null or CatalogRules.TransferNd)
                {
                    errors.Add(prefix + ".transferTypeId", "Il tipo destinazione è obbligatorio.");
                }

                if (row.FileEncode is not (0 or 1))
                {
                    errors.Add(prefix + ".fileEncode", "Il formato file è obbligatorio in trasmissione.");
                }

                errors.OptionalMax(prefix + ".checkHostProcedure", row.CheckHostProcedure, 200, "La check host procedure supera i 200 caratteri.");
                errors.OptionalMax(prefix + ".destination", row.Destination, 400, "La destinazione supera i 400 caratteri.");
            }

            if (!reception && channel == CatalogRules.ChannelMail)
            {
                errors.RequireMax(prefix + ".mailTo", row.MailTo, 3800, "Il destinatario della consegna è obbligatorio.", "Il destinatario supera i 3800 caratteri.");
                errors.RequireMax(prefix + ".mailSubject", row.MailSubject, 1024, "L'oggetto della consegna è obbligatorio.", "L'oggetto supera i 1024 caratteri.");
            }
            else
            {
                errors.OptionalMax(prefix + ".mailTo", row.MailTo, 3800, "Il destinatario supera i 3800 caratteri.");
                errors.OptionalMax(prefix + ".mailSubject", row.MailSubject, 1024, "L'oggetto supera i 1024 caratteri.");
            }

            var source = !knownChannel || fileChannel || mailChannel;
            var path = !knownChannel || fileChannel || shareChannel;
            var secret = source;
            if (source)
            {
                errors.RequireMax(prefix + ".sourceName", row.SourceName, 1000, "La sorgente è obbligatoria.", "La sorgente supera i 1000 caratteri.");
            }
            else
            {
                errors.OptionalMax(prefix + ".sourceName", row.SourceName, 1000, "La sorgente supera i 1000 caratteri.");
            }

            if (path)
            {
                errors.RequireMax(prefix + ".sourcePath", row.SourcePath, 1000, "Il percorso sorgente è obbligatorio.", "Il percorso sorgente supera i 1000 caratteri.");
            }
            else
            {
                errors.OptionalMax(prefix + ".sourcePath", row.SourcePath, 1000, "Il percorso sorgente supera i 1000 caratteri.");
            }

            if (secret)
            {
                errors.RequireMax(prefix + ".sourceUsername", row.SourceUsername, 320, "L'utente del canale è obbligatorio.", "L'utente supera i 320 caratteri.");
            }
            else
            {
                errors.OptionalMax(prefix + ".sourceUsername", row.SourceUsername, 320, "L'utente supera i 320 caratteri.");
            }

            var passwordKept = row.HasPassword && !row.ClearPassword && string.IsNullOrEmpty(row.Password);
            if (secret && !passwordKept && string.IsNullOrEmpty(row.Password))
            {
                errors.Add(prefix + ".password", "La password del canale è obbligatoria.");
            }
            else if (!string.IsNullOrEmpty(row.Password) && row.Password.Length > 320)
            {
                errors.Add(prefix + ".password", "La password supera i 320 caratteri.");
            }

            index++;
        }

        errors.ThrowIfAny();
    }

    private static void RequireId(FieldErrors errors, string field, int? value, string message)
    {
        if (value is null or <= 0)
        {
            errors.Add(field, message);
        }
    }
}

public sealed class ExcelTemplateService(ICatalogProcedures procedures)
{
    public Task<IReadOnlyList<ExcelTemplateModel>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListExcelTemplatesAsync(cancellationToken);

    public Task<int> CreateAsync(string? fileName, byte[] content, CancellationToken cancellationToken)
    {
        var name = RequireFile(fileName, content);
        return procedures.CreateExcelTemplateAsync(name, content, cancellationToken);
    }

    public Task ReplaceAsync(int id, string? fileName, byte[] content, CancellationToken cancellationToken)
    {
        var name = RequireFile(fileName, content);
        return procedures.ReplaceExcelTemplateAsync(id, name, content, cancellationToken);
    }

    public Task RenameAsync(int id, string? fileNameOut, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var name = errors.RequireMax("fileNameOut", fileNameOut, 256, "Il nome file è obbligatorio.", "Il nome file supera i 256 caratteri.");
        errors.ThrowIfAny();
        return procedures.RenameExcelTemplateAsync(id, name, cancellationToken);
    }

    public Task<(string Name, byte[] Content)?> ReadAsync(int id, CancellationToken cancellationToken) =>
        procedures.ReadExcelTemplateAsync(id, cancellationToken);

    public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
        procedures.DeleteExcelTemplateAsync(id, cancellationToken);

    private static string RequireFile(string? fileName, byte[] content)
    {
        var errors = new FieldErrors();
        if (content.Length == 0)
        {
            errors.Add("file", "Seleziona un file da caricare.");
        }

        var name = Path.GetFileName(fileName ?? "").Trim();
        var invalid = Path.GetInvalidFileNameChars();
        name = new string(name.Select(character => invalid.Contains(character) ? '_' : character).ToArray());
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
        {
            errors.Add("file", "Seleziona un file da caricare.");
        }
        else if (name.Length > 256)
        {
            errors.Add("file", "Il nome file supera i 256 caratteri.");
        }
        else
        {
            var extension = Path.GetExtension(name);
            if (!extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".xlsm", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add("file", "Il file deve essere un Excel (.xlsx o .xlsm).");
            }
            else if (content.Length < 4 || content[0] != (byte)'P' || content[1] != (byte)'K')
            {
                errors.Add("file", "Il file non è un Excel valido.");
            }
        }

        errors.ThrowIfAny();
        return name;
    }
}
