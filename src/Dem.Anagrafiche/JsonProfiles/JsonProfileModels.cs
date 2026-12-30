using System.Text.Json;

namespace Dem.Anagrafiche.JsonProfiles;

/// <summary>Direzione del profilo, con gli stessi codici di MRC_TIPICONSEGNA.</summary>
public static class JsonDirection
{
    /// <summary>Dal JSON del cliente al CSV.</summary>
    public const int Rx = 1;

    /// <summary>Dal CSV al JSON per il cliente.</summary>
    public const int Tx = 2;
}

public static class JsonVersionState
{
    /// <summary>L'unica modificabile. Al massimo una per profilo.</summary>
    public const string Draft = "B";

    /// <summary>Quella usata per convertire. Al massimo una per profilo.</summary>
    public const string Active = "A";

    public const string Archived = "S";
}

public static class JsonProfileLimits
{
    public const int Name = 255;
    public const int Note = 1000;
    public const int ContractSchema = 500;
    public const int ContractVersion = 50;
    public const int ProfileBytes = 1024 * 1024;
    public const int ContractBytes = 10 * 1024 * 1024;
}

public sealed record JsonProfileSummary(
    int Id,
    string Name,
    int Direction,
    int? SchemaId,
    string? Schema,
    bool Enabled,
    int? ActiveVersion,
    int? DraftVersion,
    DateTime? LastUpdate);

public sealed record JsonProfileDetail(
    int Id,
    string Name,
    int Direction,
    int? SchemaId,
    string? Schema,
    string? Note,
    bool Enabled,
    long Revision,
    IReadOnlyList<JsonProfileVersion> Versions);

/// <param name="Revision">Aumenta a ogni salvataggio: va rimandata indietro per modificare la bozza.</param>
public sealed record JsonProfileVersion(
    int Number,
    string State,
    int? ContractId,
    string? ContractSchema,
    string? Note,
    string Fingerprint,
    long Revision,
    DateTime? CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    DateTime? ActivatedAt,
    string? ActivatedBy);

/// <param name="Problems">Motivi per cui la versione non è attivabile. Una bozza incompleta si può comunque salvare.</param>
/// <param name="Warnings">Rischi da mostrare prima dell'attivazione, che resta possibile.</param>
public sealed record JsonProfileContent(JsonProfileVersion Version, JsonElement Profile, IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings);

public sealed record JsonDraftResult(int Id, int Version, long Revision, IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings);

public sealed record JsonProfileCheck(IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings);

public sealed record CreateJsonProfile(
    string? Name,
    int? Direction,
    int? SchemaId,
    string? Note,
    JsonElement? Profile,
    int? ContractId = null,
    string? ContractSchema = null,
    string? VersionNote = null);

public sealed record UpdateJsonProfile(string? Name, int? SchemaId, string? Note, long? Revision);

/// <param name="Revision">Revisione della bozza che si sta modificando; nulla per crearne una nuova.</param>
public sealed record SaveJsonDraft(JsonElement? Profile, int? ContractId, string? ContractSchema, string? Note, long? Revision);

/// <param name="Revision">Revisione della bozza controllata dall'operatore: si attiva solo quella.</param>
public sealed record ActivateJsonDraft(long? Revision);

/// <param name="Name">Nome della copia; se manca viene proposto.</param>
/// <param name="SchemaId">Schema della copia; se manca resta quello di origine.</param>
public sealed record CloneJsonProfile(string? Name, int? SchemaId);

public sealed record CheckJsonProfile(int? Direction, JsonElement? Profile, int? ContractId, string? ContractSchema);

/// <summary>Un flusso di Mercurio che usa lo schema collegato al profilo.</summary>
/// <param name="Folder">Cartella da cui il servizio preleva il file, o in cui lo deposita.</param>
/// <param name="FileMask">Nome dei file previsto dal flusso.</param>
/// <param name="Append">Vero se i file con lo stesso nome vengono accodati: con il JSON mescolerebbe i documenti.</param>
public sealed record JsonFlowUse(int FlowId, string? Flow, bool Active, string? FlowData, string? Folder, string? FileMask, bool Append);

public sealed record JsonContractSummary(int Id, string Name, string? Version, string Fingerprint, DateTime? CreatedAt, string? CreatedBy);

public sealed record JsonContractSchemas(int Id, IReadOnlyList<JsonContractSchema> Schemas);

public sealed record JsonContractSchema(string Name, string Path);
