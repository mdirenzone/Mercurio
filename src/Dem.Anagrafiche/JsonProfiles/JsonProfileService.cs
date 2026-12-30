using System.Text.Json;
using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.JsonProfiles;

/// <summary>
/// Profili JSON con versioni. Si modifica solo la bozza; attivarla archivia la versione precedente, che resta consultabile.
/// Così un errore si annulla ripartendo da una versione vecchia, e si sa sempre con quali regole è stato convertito un documento.
/// </summary>
public sealed class JsonProfileService(IJsonProfileStore profiles, IJsonContractStore contracts)
{
    private const string Changed = "Un altro utente ha modificato il profilo nel frattempo. Riaprilo e ripeti la modifica.";

    public Task<IReadOnlyList<JsonProfileSummary>> ListAsync(CancellationToken cancellationToken) => profiles.ListAsync(cancellationToken);

    public Task<JsonProfileDetail> GetAsync(int id, CancellationToken cancellationToken) => RequireAsync(id, cancellationToken);

    public async Task<JsonProfileContent> GetVersionAsync(int id, int number, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        var stored = await ReadVersionAsync(id, number, cancellationToken).ConfigureAwait(false);
        using var document = JsonDocument.Parse(stored.Document);
        return new JsonProfileContent(stored.Version, document.RootElement.Clone(), await ProblemsAsync(profile.Direction, stored, cancellationToken).ConfigureAwait(false), JsonProfileRules.Warnings(profile.Direction, stored.Version.ContractId));
    }

    public async Task<JsonDraftResult> CreateAsync(CreateJsonProfile command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var header = await HeaderAsync(command.Name, command.Direction, command.SchemaId, command.Note, errors, cancellationToken).ConfigureAwait(false);
        var draft = await DraftAsync(command.Direction, command.Profile, command.ContractId, command.ContractSchema, command.VersionNote, errors, cancellationToken).ConfigureAwait(false);
        errors.ThrowIfAny();
        var id = await profiles.CreateAsync(header, draft!, cancellationToken).ConfigureAwait(false);
        return await DraftResultAsync(id, cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(int id, UpdateJsonProfile command, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        var errors = new FieldErrors();
        var header = await HeaderAsync(command.Name, profile.Direction, command.SchemaId, command.Note, errors, cancellationToken).ConfigureAwait(false);
        errors.ThrowIfAny();
        EnsureRevision(profile.Revision, command.Revision);
        await profiles.UpdateAsync(id, header, profile.Revision, cancellationToken).ConfigureAwait(false);
    }

    public async Task<JsonDraftResult> SaveDraftAsync(int id, SaveJsonDraft command, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        var errors = new FieldErrors();
        var draft = await DraftAsync(profile.Direction, command.Profile, command.ContractId, command.ContractSchema, command.Note, errors, cancellationToken).ConfigureAwait(false);
        errors.ThrowIfAny();
        var current = DraftOf(profile);
        // Vale anche quando uno dei due manca: la bozza è stata creata, attivata o eliminata da altri.
        EnsureRevision(current?.Revision, command.Revision);
        if (current is null)
        {
            await profiles.AddDraftAsync(id, draft!, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await profiles.UpdateDraftAsync(id, draft!, current.Revision, cancellationToken).ConfigureAwait(false);
        }

        return await DraftResultAsync(id, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteDraftAsync(int id, long? revision, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        var draft = RequireDraft(profile);
        EnsureRevision(draft.Revision, revision);
        if (profile.Versions.Count == 1)
        {
            throw new RegistryConstraintException("È l'unica versione del profilo: per eliminarla va eliminato il profilo.");
        }

        await profiles.DeleteDraftAsync(id, draft.Revision, cancellationToken).ConfigureAwait(false);
    }

    public async Task ActivateAsync(int id, ActivateJsonDraft command, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        var draft = RequireDraft(profile);
        EnsureRevision(draft.Revision, command.Revision);
        var stored = await ReadVersionAsync(id, draft.Number, cancellationToken).ConfigureAwait(false);
        var errors = new FieldErrors();
        foreach (var problem in await ProblemsAsync(profile.Direction, stored, cancellationToken).ConfigureAwait(false))
        {
            errors.Add("profile", problem);
        }

        errors.ThrowIfAny();
        // Si usa la revisione del contenuto appena controllato, non quella letta prima.
        await profiles.ActivateDraftAsync(id, stored.Version.Revision, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Riporta una versione precedente come nuova bozza. Quella attiva continua a funzionare finché la bozza non viene attivata.</summary>
    public async Task<JsonDraftResult> RestoreAsync(int id, int number, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        if (DraftOf(profile) is not null)
        {
            throw new RegistryConstraintException("Esiste già una bozza: attivala o eliminala prima di ripartire da un'altra versione.");
        }

        var stored = await ReadVersionAsync(id, number, cancellationToken).ConfigureAwait(false);
        await profiles.AddDraftAsync(id, Copy(stored, "Ripresa dalla versione " + number), cancellationToken).ConfigureAwait(false);
        return await DraftResultAsync(id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Crea un profilo nuovo con il contenuto della versione attiva o, se manca, della bozza.
    /// La copia nasce come bozza: non può entrare in funzione senza una conferma.
    /// </summary>
    public async Task<JsonDraftResult> CloneAsync(int id, CloneJsonProfile command, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        var name = string.IsNullOrWhiteSpace(command.Name)
            ? JsonProfileRules.CopyName(profile.Name, (await profiles.ListAsync(cancellationToken).ConfigureAwait(false)).Select(item => item.Name))
            : command.Name;
        var errors = new FieldErrors();
        var header = await HeaderAsync(name, profile.Direction, command.SchemaId ?? profile.SchemaId, profile.Note, errors, cancellationToken).ConfigureAwait(false);
        errors.ThrowIfAny();
        var source = profile.Versions.FirstOrDefault(version => version.State == JsonVersionState.Active) ?? RequireDraft(profile);
        var stored = await ReadVersionAsync(id, source.Number, cancellationToken).ConfigureAwait(false);
        var copy = await profiles.CreateAsync(header, Copy(stored, "Copia di " + profile.Name + ", versione " + source.Number), cancellationToken).ConfigureAwait(false);
        return await DraftResultAsync(copy, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetEnabledAsync(int id, bool enabled, CancellationToken cancellationToken)
    {
        _ = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        await profiles.SetEnabledAsync(id, enabled, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        if (profile.Enabled && profile.Versions.Any(version => version.State == JsonVersionState.Active))
        {
            throw new RegistryConstraintException("Il profilo è in uso: va disattivato prima di eliminarlo.");
        }

        await profiles.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Controlla un profilo senza salvarlo.</summary>
    public async Task<JsonProfileCheck> CheckAsync(CheckJsonProfile command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        CheckDirection(command.Direction, errors);
        var draft = await DraftAsync(command.Direction, command.Profile, command.ContractId, command.ContractSchema, null, errors, cancellationToken).ConfigureAwait(false);
        errors.ThrowIfAny();
        var problems = await ProblemsAsync(command.Direction!.Value, draft!.Document, draft.ContractId, draft.ContractSchema, cancellationToken).ConfigureAwait(false);
        return new JsonProfileCheck(problems, JsonProfileRules.Warnings(command.Direction.Value, draft.ContractId));
    }

    private async Task<JsonProfileDetail> RequireAsync(int id, CancellationToken cancellationToken) =>
        await profiles.FindAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new RegistryNotFoundException("Profilo non trovato", "Nessun profilo JSON corrisponde all'id richiesto.");

    private async Task<JsonStoredVersion> ReadVersionAsync(int id, int number, CancellationToken cancellationToken)
    {
        var stored = await profiles.FindVersionAsync(id, number, cancellationToken).ConfigureAwait(false)
            ?? throw new RegistryNotFoundException("Versione non trovata", "Il profilo non ha la versione richiesta.");
        if (JsonProfileRules.FingerprintOf(stored.Document) != stored.Version.Fingerprint)
        {
            throw new RegistryConstraintException("La versione " + number + " è stata modificata fuori dalla console: il contenuto non corrisponde più alla sua impronta.");
        }

        return stored;
    }

    private async Task<JsonDraftResult> DraftResultAsync(int id, CancellationToken cancellationToken)
    {
        var profile = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        var stored = await ReadVersionAsync(id, RequireDraft(profile).Number, cancellationToken).ConfigureAwait(false);
        return new JsonDraftResult(id, stored.Version.Number, stored.Version.Revision, await ProblemsAsync(profile.Direction, stored, cancellationToken).ConfigureAwait(false), JsonProfileRules.Warnings(profile.Direction, stored.Version.ContractId));
    }

    private Task<IReadOnlyList<string>> ProblemsAsync(int direction, JsonStoredVersion stored, CancellationToken cancellationToken) =>
        ProblemsAsync(direction, stored.Document, stored.Version.ContractId, stored.Version.ContractSchema, cancellationToken);

    private async Task<IReadOnlyList<string>> ProblemsAsync(int direction, byte[] document, int? contractId, string? contractSchema, CancellationToken cancellationToken)
    {
        byte[]? contract = null;
        if (contractId is int number)
        {
            contract = (await contracts.FindAsync(number, cancellationToken).ConfigureAwait(false))?.Document;
            if (contract is null)
            {
                return ["Il contratto collegato non esiste più."];
            }
        }

        return JsonProfileRules.Problems(direction, document, contract, contractSchema);
    }

    private async Task<JsonProfileHeader> HeaderAsync(string? name, int? direction, int? schemaId, string? note, FieldErrors errors, CancellationToken cancellationToken)
    {
        var normalized = errors.RequireMax("name", name, JsonProfileLimits.Name, "Il nome è obbligatorio.", "Il nome supera i 255 caratteri.");
        var cleanNote = errors.OptionalMax("note", note, JsonProfileLimits.Note, "La nota supera i 1000 caratteri.");
        CheckDirection(direction, errors);
        if (schemaId is int id && !await profiles.SchemaExistsAsync(id, cancellationToken).ConfigureAwait(false))
        {
            errors.Add("schemaId", "Lo schema indicato non esiste.");
        }

        return new JsonProfileHeader(normalized, direction ?? 0, schemaId, cleanNote);
    }

    private static void CheckDirection(int? direction, FieldErrors errors)
    {
        if (direction is not (JsonDirection.Rx or JsonDirection.Tx))
        {
            errors.Add("direction", "La direzione è obbligatoria: 1 per i documenti ricevuti, 2 per quelli inviati.");
        }
    }

    private async Task<JsonDraftContent?> DraftAsync(int? direction, JsonElement? profile, int? contractId, string? contractSchema, string? note, FieldErrors errors, CancellationToken cancellationToken)
    {
        var cleanNote = errors.OptionalMax("versionNote", note, JsonProfileLimits.Note, "La nota della versione supera i 1000 caratteri.");
        var schema = errors.OptionalMax("contractSchema", contractSchema, JsonProfileLimits.ContractSchema, "Lo schema del contratto supera i 500 caratteri.");
        if (contractId is null != schema is null)
        {
            errors.Add("contractSchema", "Contratto e schema del contratto vanno indicati insieme.");
        }

        if (contractId is int id)
        {
            if (direction == JsonDirection.Rx)
            {
                errors.Add("contractId", "Il contratto si usa solo per i documenti inviati.");
            }
            else if (await contracts.FindAsync(id, cancellationToken).ConfigureAwait(false) is null)
            {
                errors.Add("contractId", "Il contratto indicato non esiste.");
            }
        }

        if (profile is not { ValueKind: JsonValueKind.Object } element)
        {
            errors.Add("profile", "Il contenuto del profilo è obbligatorio.");
            return null;
        }

        if (direction is not (JsonDirection.Rx or JsonDirection.Tx))
        {
            return null;
        }

        try
        {
            var document = JsonProfileRules.Normalize(direction.Value, element.GetRawText());
            if (document.Length > JsonProfileLimits.ProfileBytes)
            {
                errors.Add("profile", "Il profilo supera la dimensione massima di 1 MB.");
            }

            return new JsonDraftContent(document, JsonProfileRules.FingerprintOf(document), contractId, schema, cleanNote);
        }
        catch (JsonException exception)
        {
            // Il messaggio originale è in inglese e parla di tipi interni: conta il punto in cui si trova l'errore.
            errors.Add("profile", exception.Path is { Length: > 0 } path
                ? "Il profilo contiene un dato mancante o non previsto in " + path + "."
                : "Il profilo contiene un dato mancante o non previsto.");
            return null;
        }
    }

    private static JsonDraftContent Copy(JsonStoredVersion stored, string note) =>
        new(stored.Document, stored.Version.Fingerprint, stored.Version.ContractId, stored.Version.ContractSchema, note.Length > JsonProfileLimits.Note ? note[..JsonProfileLimits.Note] : note);

    private static JsonProfileVersion? DraftOf(JsonProfileDetail profile) => profile.Versions.FirstOrDefault(version => version.State == JsonVersionState.Draft);

    private static JsonProfileVersion RequireDraft(JsonProfileDetail profile) =>
        DraftOf(profile) ?? throw new RegistryConstraintException("Il profilo non ha una bozza.");

    private static void EnsureRevision(long? current, long? seen)
    {
        if (current != seen)
        {
            throw new RegistryConstraintException(Changed);
        }
    }
}
