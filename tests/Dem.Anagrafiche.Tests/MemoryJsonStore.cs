using Dem.Anagrafiche.JsonProfiles;
using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Tests;

/// <summary>Archivio in memoria con gli stessi vincoli delle tabelle: nomi unici, una bozza e una versione attiva, revisioni.</summary>
public sealed class MemoryJsonStore : IJsonProfileStore, IJsonContractStore
{
    private readonly List<Profile> _profiles = [];
    private readonly List<JsonStoredContract> _contracts = [];
    private int _lastId;

    public HashSet<int> Schemas { get; } = [7, 8];

    /// <summary>Simula un altro utente che scrive tra la lettura del servizio e la sua scrittura.</summary>
    public Action<int>? BeforeWrite { get; set; }

    public void Tamper(int id, int number, byte[] document) => Row(id, number).Document = document;

    public void Touch(int id, int number) => Row(id, number).Revision++;

    Task<IReadOnlyList<JsonProfileSummary>> IJsonProfileStore.ListAsync(CancellationToken cancellationToken) =>
        Done<IReadOnlyList<JsonProfileSummary>>([.. _profiles.Select(item => new JsonProfileSummary(item.Id, item.Header.Name, item.Header.Direction, item.Header.SchemaId, null, item.Enabled, item.Find("A")?.Number, item.Find("B")?.Number, null))]);

    public Task<JsonProfileDetail?> FindAsync(int id, CancellationToken cancellationToken) =>
        Done(_profiles.Find(item => item.Id == id) is { } item
            ? new JsonProfileDetail(id, item.Header.Name, item.Header.Direction, item.Header.SchemaId, null, item.Header.Note, item.Enabled, item.Revision, [.. item.Versions.OrderByDescending(row => row.Number).Select(Info)])
            : null);

    public Task<JsonStoredVersion?> FindVersionAsync(int id, int number, CancellationToken cancellationToken) =>
        Done(_profiles.Find(item => item.Id == id)?.Versions.Find(row => row.Number == number) is { } row ? new JsonStoredVersion(Info(row), [.. row.Document]) : null);

    public List<JsonFlowUse> Flows { get; } = [];

    public Task<IReadOnlyList<JsonActiveProfile>> ActiveAsync(int direction, int limit, CancellationToken cancellationToken) =>
        Done<IReadOnlyList<JsonActiveProfile>>([.. _profiles.Where(item => item.Header.Direction == direction && item.Find("A") is not null).Take(limit).Select(item => new JsonActiveProfile(item.Id, item.Header.Name, item.Find("A")!.Document))]);

    public Task<IReadOnlyList<JsonFlowUse>> FlowsUsingAsync(int schemaId, CancellationToken cancellationToken) => Done<IReadOnlyList<JsonFlowUse>>(Flows);

    public Task<bool> SchemaExistsAsync(int schemaId, CancellationToken cancellationToken) => Done(Schemas.Contains(schemaId));

    public Task<int> CreateAsync(JsonProfileHeader header, JsonDraftContent draft, CancellationToken cancellationToken)
    {
        EnsureName(header.Name, 0);
        var profile = new Profile { Id = ++_lastId, Header = header };
        profile.Versions.Add(new Version { Number = 1, Draft = draft, Document = draft.Document });
        _profiles.Add(profile);
        return Done(profile.Id);
    }

    public Task UpdateAsync(int id, JsonProfileHeader header, long revision, CancellationToken cancellationToken)
    {
        var profile = Get(id);
        Ensure(profile.Revision == revision);
        EnsureName(header.Name, id);
        profile.Header = header;
        profile.Revision++;
        return Task.CompletedTask;
    }

    public Task AddDraftAsync(int id, JsonDraftContent draft, CancellationToken cancellationToken)
    {
        BeforeWrite?.Invoke(id);
        var profile = Get(id);
        Ensure(profile.Find("B") is null);
        profile.Versions.Add(new Version { Number = profile.Versions.Max(row => row.Number) + 1, Draft = draft, Document = draft.Document });
        return Task.CompletedTask;
    }

    public Task UpdateDraftAsync(int id, JsonDraftContent draft, long revision, CancellationToken cancellationToken)
    {
        var row = Draft(id, revision);
        row.Draft = draft;
        row.Document = draft.Document;
        row.Revision++;
        return Task.CompletedTask;
    }

    public Task DeleteDraftAsync(int id, long revision, CancellationToken cancellationToken)
    {
        Get(id).Versions.Remove(Draft(id, revision));
        return Task.CompletedTask;
    }

    public Task ActivateDraftAsync(int id, long revision, CancellationToken cancellationToken)
    {
        var draft = Draft(id, revision);
        if (Get(id).Find("A") is { } active)
        {
            active.State = "S";
            active.Revision++;
        }

        draft.State = "A";
        draft.Revision++;
        return Task.CompletedTask;
    }

    public Task SetEnabledAsync(int id, bool enabled, CancellationToken cancellationToken)
    {
        Get(id).Enabled = enabled;
        return Task.CompletedTask;
    }

    Task IJsonProfileStore.DeleteAsync(int id, CancellationToken cancellationToken)
    {
        _profiles.Remove(Get(id));
        return Task.CompletedTask;
    }

    Task<IReadOnlyList<JsonContractSummary>> IJsonContractStore.ListAsync(CancellationToken cancellationToken) =>
        Done<IReadOnlyList<JsonContractSummary>>([.. _contracts.Select(item => item.Contract)]);

    Task<JsonStoredContract?> IJsonContractStore.FindAsync(int id, CancellationToken cancellationToken) => Done(_contracts.Find(item => item.Contract.Id == id));

    public Task<int> AddAsync(string name, string? version, byte[] document, string fingerprint, CancellationToken cancellationToken)
    {
        _contracts.Add(new JsonStoredContract(new JsonContractSummary(++_lastId, name, version, fingerprint, null, null), document));
        return Done(_lastId);
    }

    public Task<IReadOnlyList<string>> UsedByAsync(int id, CancellationToken cancellationToken) =>
        Done<IReadOnlyList<string>>([.. _profiles.Where(item => item.Versions.Exists(row => row.Draft.ContractId == id)).Select(item => item.Header.Name)]);

    Task IJsonContractStore.DeleteAsync(int id, CancellationToken cancellationToken)
    {
        _contracts.RemoveAll(item => item.Contract.Id == id);
        return Task.CompletedTask;
    }

    private Version Draft(int id, long revision)
    {
        BeforeWrite?.Invoke(id);
        var row = Get(id).Find("B");
        Ensure(row?.Revision == revision);
        return row!;
    }

    private Version Row(int id, int number) => Get(id).Versions.Single(row => row.Number == number);

    private Profile Get(int id) => _profiles.Single(item => item.Id == id);

    private void EnsureName(string name, int except)
    {
        if (_profiles.Exists(item => item.Id != except && string.Equals(item.Header.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new RegistryConstraintException("Esiste già un profilo JSON con questo nome.");
        }
    }

    private static void Ensure(bool valid)
    {
        if (!valid)
        {
            throw new RegistryConstraintException("conflitto rilevato dall'archivio");
        }
    }

    private static JsonProfileVersion Info(Version row) =>
        new(row.Number, row.State, row.Draft.ContractId, row.Draft.ContractSchema, row.Draft.Note, row.Draft.Fingerprint, row.Revision, null, null, null, null, null, null);

    private static Task<T> Done<T>(T value) => Task.FromResult(value);

    private sealed class Profile
    {
        public required int Id { get; init; }

        public required JsonProfileHeader Header { get; set; }

        public bool Enabled { get; set; } = true;

        public long Revision { get; set; } = 1;

        public List<Version> Versions { get; } = [];

        public Version? Find(string state) => Versions.SingleOrDefault(row => row.State == state);
    }

    private sealed class Version
    {
        public required int Number { get; init; }

        public required JsonDraftContent Draft { get; set; }

        public required byte[] Document { get; set; }

        public string State { get; set; } = "B";

        public long Revision { get; set; } = 1;
    }
}
