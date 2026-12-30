using System.Text.Json;
using Dem.Anagrafiche.Registry;
using Dem.Json;

namespace Dem.Anagrafiche.JsonProfiles;

/// <summary>
/// Aiuta a costruire un profilo a partire da file di esempio. Non salva nulla: i file servono solo per la richiesta.
/// </summary>
public sealed class JsonAssistantService(IJsonProfileStore profiles, IJsonContractStore contracts)
{
    public const int MaxFiles = 20;
    public const int MaxBytes = 5 * 1024 * 1024;

    // Bastano i più recenti: ogni profilo in più è una lettura dal database.
    private const int KnownProfiles = 20;

    public async Task<AnalyzeDocumentsResult> AnalyzeAsync(AnalyzeDocuments command, CancellationToken cancellationToken)
    {
        var files = Files(command.Files);
        var states = files.Select(file => new AssistantFileState(file.Name, DocumentAnalyzer.ProblemOf(file.Content))).ToList();
        if (states.Exists(state => state.Error is not null))
        {
            return new AnalyzeDocumentsResult(states, null, []);
        }

        DocumentAnalysis analysis;
        try
        {
            analysis = DocumentAnalyzer.Analyze([.. files.Select(file => (ReadOnlyMemory<byte>)file.Content)], command.Rows);
        }
        catch (ArgumentException)
        {
            throw Invalid("rows", "Le righe scelte non esistono nei file di esempio.");
        }

        if (command.Fields is not { Count: > 0 })
        {
            return new AnalyzeDocumentsResult(states, analysis, []);
        }

        var hints = command.Fields.Select(field => new FieldHint(field.Name ?? "", TypeOf(field.Type))).ToList();
        return new AnalyzeDocumentsResult(states, analysis, FieldMatcher.Propose(hints, analysis.Candidates, await KnownAsync(cancellationToken).ConfigureAwait(false)));
    }

    public PreviewDocumentsResult Preview(PreviewDocuments command)
    {
        var files = Files(command.Files);
        var profile = Read(command.Profile, JsonProfileSerializer.Deserialize);
        try
        {
            return new PreviewDocumentsResult([], [.. profile.Fields.Select(field => field.Name)], InboundPreview.Run(profile, [.. files.Select(file => (ReadOnlyMemory<byte>)file.Content)]));
        }
        catch (InvalidProfileException exception)
        {
            return new PreviewDocumentsResult(exception.Errors, [], []);
        }
    }

    public AnalyzeMessageResult AnalyzeMessage(AnalyzeMessage command)
    {
        var message = File(command.Message, "message", "Il messaggio di esempio è obbligatorio.");
        var format = Read(command.Format, JsonProfileSerializer.DeserializeFormat);
        try
        {
            var analysis = MessageAnalyzer.Analyze(message.Content, command.Csv is null ? null : File(command.Csv, "csv", "Il CSV è vuoto.").Content, format, command.Columns);
            return new AnalyzeMessageResult(null, null, Element(JsonProfileSerializer.Serialize(analysis.Root)), analysis.Hints, analysis.Columns, analysis.Rows);
        }
        catch (UnreadableDocumentException exception)
        {
            return new AnalyzeMessageResult(exception.Index == 0 ? exception.Message : null, exception.Index == 1 ? exception.Message : null, null, [], [], 0);
        }
    }

    public async Task<PreviewMessageResult> PreviewMessageAsync(PreviewMessage command, CancellationToken cancellationToken)
    {
        var profile = Read(command.Profile, JsonProfileSerializer.DeserializeOutput);
        var csv = File(command.Csv, "csv", "Il CSV di esempio è obbligatorio.");
        try
        {
            JsonContract? contract = null;
            if (command.ContractId is int id)
            {
                var stored = await contracts.FindAsync(id, cancellationToken).ConfigureAwait(false) ?? throw Invalid("contractId", "Il contratto indicato non esiste.");
                contract = JsonContract.Load(stored.Document, command.ContractSchema ?? throw Invalid("contractSchema", "Va indicato lo schema del contratto."));
            }

            return new PreviewMessageResult([], OutboundPreview.Run(profile, csv.Content, command.Message?.Content, contract, command.References ?? new Dictionary<string, string>()));
        }
        catch (InvalidProfileException exception)
        {
            return new PreviewMessageResult(exception.Errors, null);
        }
        catch (InvalidContractException exception)
        {
            return new PreviewMessageResult(["Contratto: " + exception.Message], null);
        }
    }

    /// <summary>Flussi di Mercurio che usano lo schema collegato: danno cartella e nome file da riportare nella console online.</summary>
    public async Task<IReadOnlyList<JsonFlowUse>> FlowsAsync(int id, CancellationToken cancellationToken)
    {
        var profile = await profiles.FindAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new RegistryNotFoundException("Profilo non trovato", "Nessun profilo JSON corrisponde all'id richiesto.");
        return profile.SchemaId is int schema ? await profiles.FlowsUsingAsync(schema, cancellationToken).ConfigureAwait(false) : [];
    }

    private async Task<IReadOnlyList<KnownSource>> KnownAsync(CancellationToken cancellationToken)
    {
        var known = new List<KnownSource>();
        foreach (var active in await profiles.ActiveAsync(JsonDirection.Rx, KnownProfiles, cancellationToken).ConfigureAwait(false))
        {
            try
            {
                var profile = JsonProfileSerializer.Deserialize(System.Text.Encoding.UTF8.GetString(active.Document));
                known.AddRange(profile.Fields.SelectMany(field => (field.Sources ?? []).Take(1).Select(source => new KnownSource(field.Name, source, active.Name))));
            }
            catch (JsonException)
            {
                // Un profilo rovinato si segnala dove viene usato: qui si perde solo un suggerimento.
            }
        }

        return known;
    }

    private static List<(string Name, byte[] Content)> Files(IReadOnlyList<AssistantFile>? files)
    {
        if (files is not { Count: > 0 })
        {
            throw Invalid("files", "Serve almeno un file di esempio.");
        }

        if (files.Count > MaxFiles)
        {
            throw Invalid("files", "Si possono usare al massimo " + MaxFiles + " file di esempio.");
        }

        if (files.Sum(file => (long)(file.Content?.Length ?? 0)) > MaxBytes)
        {
            throw Invalid("files", "I file di esempio superano in tutto i 5 MB: bastano pochi documenti piccoli.");
        }

        return [.. files.Select((file, index) => (string.IsNullOrWhiteSpace(file.Name) ? "File " + (index + 1) : file.Name.Trim(), file.Content ?? []))];
    }

    private static (string Name, byte[] Content) File(AssistantFile? file, string field, string missing)
    {
        if (file?.Content is not { Length: > 0 } content)
        {
            throw Invalid(field, missing);
        }

        return content.Length > MaxBytes ? throw Invalid(field, "Il file supera i 5 MB.") : (file.Name ?? "", content);
    }

    private static T Read<T>(JsonElement? element, Func<string, T> read)
    {
        try
        {
            return element is { ValueKind: JsonValueKind.Object } value ? read(value.GetRawText()) : throw Invalid("profile", "Il contenuto del profilo è obbligatorio.");
        }
        catch (JsonException exception)
        {
            throw Invalid("profile", exception.Path is { Length: > 0 } path ? "Il profilo contiene un dato mancante o non previsto in " + path + "." : "Il profilo contiene un dato mancante o non previsto.");
        }
    }

    private static FieldType TypeOf(string? type) => type switch
    {
        "number" => FieldType.Number,
        "date" => FieldType.Date,
        _ => FieldType.Text
    };

    private static JsonElement Element(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static RegistryValidationException Invalid(string field, string message)
    {
        var errors = new FieldErrors();
        errors.Add(field, message);
        try
        {
            errors.ThrowIfAny();
        }
        catch (RegistryValidationException exception)
        {
            return exception;
        }

        throw new InvalidOperationException(message);
    }
}
