namespace Dem.Anagrafiche.JsonProfiles;

public sealed record JsonProfileHeader(string Name, int Direction, int? SchemaId, string? Note);

public sealed record JsonDraftContent(byte[] Document, string Fingerprint, int? ContractId, string? ContractSchema, string? Note);

public sealed record JsonStoredVersion(JsonProfileVersion Version, byte[] Document);

/// <summary>Contenuto della versione attiva di un profilo.</summary>
public sealed record JsonActiveProfile(int Id, string Name, byte[] Document);

public sealed record JsonStoredContract(JsonContractSummary Contract, byte[] Document);

/// <summary>
/// Archivio dei profili. Ogni metodo che scrive è una transazione. Le revisioni si ricontrollano anche qui:
/// tra la lettura del servizio e la scrittura un altro utente può aver salvato.
/// </summary>
public interface IJsonProfileStore
{
    Task<IReadOnlyList<JsonProfileSummary>> ListAsync(CancellationToken cancellationToken);

    Task<JsonProfileDetail?> FindAsync(int id, CancellationToken cancellationToken);

    Task<JsonStoredVersion?> FindVersionAsync(int id, int number, CancellationToken cancellationToken);

    /// <summary>Versioni attive di una direzione, dalla più recente: insegnano all'assistente gli abbinamenti già confermati.</summary>
    Task<IReadOnlyList<JsonActiveProfile>> ActiveAsync(int direction, int limit, CancellationToken cancellationToken);

    /// <summary>Flussi di Mercurio che usano lo schema.</summary>
    Task<IReadOnlyList<JsonFlowUse>> FlowsUsingAsync(int schemaId, CancellationToken cancellationToken);

    Task<bool> SchemaExistsAsync(int schemaId, CancellationToken cancellationToken);

    /// <summary>Crea il profilo e la sua prima bozza, la versione 1.</summary>
    Task<int> CreateAsync(JsonProfileHeader header, JsonDraftContent draft, CancellationToken cancellationToken);

    Task UpdateAsync(int id, JsonProfileHeader header, long revision, CancellationToken cancellationToken);

    /// <summary>Aggiunge una bozza, con il numero successivo all'ultima versione.</summary>
    Task AddDraftAsync(int id, JsonDraftContent draft, CancellationToken cancellationToken);

    Task UpdateDraftAsync(int id, JsonDraftContent draft, long revision, CancellationToken cancellationToken);

    Task DeleteDraftAsync(int id, long revision, CancellationToken cancellationToken);

    /// <summary>Archivia la versione attiva, se c'è, e attiva la bozza.</summary>
    Task ActivateDraftAsync(int id, long revision, CancellationToken cancellationToken);

    Task SetEnabledAsync(int id, bool enabled, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);
}

public interface IJsonContractStore
{
    Task<IReadOnlyList<JsonContractSummary>> ListAsync(CancellationToken cancellationToken);

    Task<JsonStoredContract?> FindAsync(int id, CancellationToken cancellationToken);

    Task<int> AddAsync(string name, string? version, byte[] document, string fingerprint, CancellationToken cancellationToken);

    /// <summary>Nomi dei profili non eliminati che lo usano, in qualunque versione.</summary>
    Task<IReadOnlyList<string>> UsedByAsync(int id, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
