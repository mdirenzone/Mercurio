using System.Text;
using System.Text.Json;
using Dem.Anagrafiche.JsonProfiles;
using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Tests;

public sealed class JsonProfileServiceTests
{
    private const string Complete = """{"name":"p","rows":[],"fields":[{"name":"V","default":"1"}],"csv":{},"key":{"level":0,"path":"/k"},"fileName":"b_[key].csv"}""";
    private const string Incomplete = """{"name":"p","rows":[],"fields":[{"name":"V","default":"2"}],"csv":{}}""";
    private const string Outbound = """{"name":"p","csv":{},"keyColumn":"K","root":{"kind":"object","properties":[{"name":"a","value":{"kind":"value","column":"K"}}]}}""";
    private const string Contract = """{"info":{"title":"Ordini","version":"1.0"},"components":{"schemas":{"Ordine":{"type":"object"},"Strano":{"type":"object","uniqueItems":true}}}}""";

    private static readonly CancellationToken None = CancellationToken.None;
    private readonly MemoryJsonStore _store = new();
    private readonly JsonProfileService _service;
    private readonly JsonContractService _contracts;

    public JsonProfileServiceTests()
    {
        _service = new JsonProfileService(_store, _store);
        _contracts = new JsonContractService(_store);
    }

    [Fact]
    public async Task IncompleteDraft_IsSavedButNotActivated()
    {
        var created = await Create(Incomplete);

        Assert.Equal(1, created.Version);
        Assert.Equal(2, created.Problems.Count);
        var refused = await Assert.ThrowsAsync<RegistryValidationException>(() => _service.ActivateAsync(created.Id, new(created.Revision), None));
        Assert.Equal(created.Problems, refused.Errors["profile"]);
        Assert.Equal("B", Assert.Single((await _service.GetAsync(created.Id, None)).Versions).State);
    }

    [Fact]
    public async Task ActiveVersion_IsNeverModified()
    {
        var id = await Activated();
        var first = await _service.GetVersionAsync(id, 1, None);

        var draft = await _service.SaveDraftAsync(id, new(Json(Complete.Replace("\"1\"", "\"9\"", StringComparison.Ordinal)), null, null, "nove", null), None);

        Assert.Equal(2, draft.Version);
        Assert.Equal(first.Version.Fingerprint, (await _service.GetVersionAsync(id, 1, None)).Version.Fingerprint);
        Assert.Equal(["2B", "1A"], await States(id));

        await _service.ActivateAsync(id, new(draft.Revision), None);
        Assert.Equal(["2A", "1S"], await States(id));
        var summary = Assert.Single(await _service.ListAsync(None));
        Assert.Equal((2, null), (summary.ActiveVersion, summary.DraftVersion));
    }

    [Fact]
    public async Task OldVersion_ComesBackAsADraft()
    {
        var id = await Activated();
        var second = await _service.SaveDraftAsync(id, new(Json(Complete.Replace("\"1\"", "\"9\"", StringComparison.Ordinal)), null, null, null, null), None);
        await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.RestoreAsync(id, 1, None));
        await _service.ActivateAsync(id, new(second.Revision), None);

        var restored = await _service.RestoreAsync(id, 1, None);

        Assert.Equal(["3B", "2A", "1S"], await States(id));
        var version = await _service.GetVersionAsync(id, restored.Version, None);
        Assert.Equal((await _service.GetVersionAsync(id, 1, None)).Version.Fingerprint, version.Version.Fingerprint);
        Assert.Contains("versione 1", version.Version.Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavedProfile_ComesBackIdentical()
    {
        foreach (var folder in new[] { "Casi", "CasiUscita" })
        {
            foreach (var file in Directory.GetFiles(Path.Combine(Root(), "tests", "Dem.Json.Tests", folder), "profilo.json", SearchOption.AllDirectories))
            {
                var direction = folder == "Casi" ? JsonDirection.Rx : JsonDirection.Tx;
                var text = await File.ReadAllTextAsync(file);

                var created = await _service.CreateAsync(new(file, direction, null, null, Json(text)), None);
                var saved = await _service.GetVersionAsync(created.Id, 1, None);

                Assert.Equal(JsonProfileRules.Normalize(direction, text), JsonProfileRules.Normalize(direction, saved.Profile.GetRawText()));
                Assert.Equal(JsonProfileRules.FingerprintOf(JsonProfileRules.Normalize(direction, text)), saved.Version.Fingerprint);
            }
        }

        Assert.Equal(12, (await _service.ListAsync(None)).Count);
    }

    [Fact]
    public async Task TwoOperators_CannotOverwriteEachOther()
    {
        var created = await Create(Complete);
        var mine = await _service.SaveDraftAsync(created.Id, new(Json(Complete), null, null, "mia", created.Revision), None);

        // Chi ha aperto la bozza prima del mio salvataggio.
        foreach (var stale in new long?[] { created.Revision, null })
        {
            await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.SaveDraftAsync(created.Id, new(Json(Incomplete), null, null, null, stale), None));
            await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.ActivateAsync(created.Id, new(stale), None));
        }

        Assert.Equal("mia", (await _service.GetVersionAsync(created.Id, 1, None)).Version.Note);

        // E chi salva proprio tra la lettura e la scrittura: lo ferma l'archivio.
        _store.BeforeWrite = id => _store.Touch(id, 1);
        await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.ActivateAsync(created.Id, new(mine.Revision), None));
        Assert.Equal(["1B"], await States(created.Id));
    }

    [Fact]
    public async Task HeaderChange_ChecksTheRevision()
    {
        var created = await Create(Complete);
        await _service.UpdateAsync(created.Id, new("Nuovo", 7, " nota ", 1), None);

        await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.UpdateAsync(created.Id, new("Altro", null, null, 1), None));
        var detail = await _service.GetAsync(created.Id, None);
        Assert.Equal(("Nuovo", 7, "nota"), (detail.Name, detail.SchemaId, detail.Note));
    }

    [Fact]
    public async Task Copy_StartsAsADraftOfTheActiveVersion()
    {
        var id = await Activated();
        await _service.SaveDraftAsync(id, new(Json(Incomplete), null, null, null, null), None);

        var first = await _service.CloneAsync(id, new(null, 8), None);
        var second = await _service.CloneAsync(id, new(null, null), None);

        Assert.Equal(["Bolla", "Bolla copia", "Bolla copia 2"], (await _service.ListAsync(None)).Select(item => item.Name));
        Assert.Equal(["1B"], await States(first.Id));
        Assert.Empty(first.Problems);
        Assert.Equal((8, null), ((await _service.GetAsync(first.Id, None)).SchemaId, (await _service.GetAsync(second.Id, None)).SchemaId));
        Assert.Equal((await _service.GetVersionAsync(id, 1, None)).Version.Fingerprint, (await _service.GetVersionAsync(first.Id, 1, None)).Version.Fingerprint);
    }

    [Fact]
    public void CopyName_StaysWithinTheLimit()
    {
        var name = new string('a', 255);

        var copy = JsonProfileRules.CopyName(name, [name]);

        Assert.Equal(255, copy.Length);
        Assert.EndsWith("a copia", copy, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ContentChangedInTheDatabase_IsNotUsed()
    {
        var created = await Create(Complete);
        _store.Tamper(created.Id, 1, Encoding.UTF8.GetBytes(Incomplete));

        await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.GetVersionAsync(created.Id, 1, None));
        await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.ActivateAsync(created.Id, new(created.Revision), None));
    }

    [Theory]
    [InlineData("""{"name":"p"}""")]
    [InlineData("""{"name":"p","rows":[],"fields":[{"name":"V","tipo":"x"}],"csv":{}}""")]
    [InlineData("""[]""")]
    [InlineData("""{"name":"p","csv":{},"root":{"kind":"object","properties":[]}}""")]
    public async Task UnreadableProfile_IsNotSaved(string profile)
    {
        var refused = await Assert.ThrowsAsync<RegistryValidationException>(() => Create(profile));

        Assert.Equal(["profile"], refused.Errors.Keys);
        Assert.Empty(await _service.ListAsync(None));
    }

    [Fact]
    public async Task OutboundNodeWithoutKind_IsReportedAsProfileError()
    {
        var refused = await Assert.ThrowsAsync<RegistryValidationException>(() =>
            _service.CreateAsync(new("x", JsonDirection.Tx, null, null, Json("""{"name":"p","csv":{},"root":{"properties":[]}}""")), None));

        Assert.Equal(["profile"], refused.Errors.Keys);
    }

    [Fact]
    public async Task EveryWrongField_IsReportedTogether()
    {
        var refused = await Assert.ThrowsAsync<RegistryValidationException>(() =>
            _service.CreateAsync(new(" ", 3, 99, new string('n', 1001), null, 5, null, new string('n', 1001)), None));

        Assert.Equal(["contractId", "contractSchema", "direction", "name", "note", "profile", "schemaId", "versionNote"], refused.Errors.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Contract_IsCheckedBeforeActivation()
    {
        var contract = await _contracts.AddAsync(null, Encoding.UTF8.GetBytes(Contract), None);
        Assert.Equal(["Ordine", "Strano"], (await _contracts.SchemasAsync(contract, None)).Schemas.Select(item => item.Name));

        var created = await _service.CreateAsync(new("Uscita", JsonDirection.Tx, null, null, Json(Outbound), contract, "/components/schemas/Strano"), None);
        Assert.Contains("uniqueItems", Assert.Single(created.Problems), StringComparison.Ordinal);

        var fixedDraft = await _service.SaveDraftAsync(created.Id, new(Json(Outbound), contract, "/components/schemas/Ordine", null, created.Revision), None);
        Assert.Empty(fixedDraft.Problems);
        await _service.ActivateAsync(created.Id, new(fixedDraft.Revision), None);

        Assert.Contains("Uscita", (await Assert.ThrowsAsync<RegistryConstraintException>(() => _contracts.DeleteAsync(contract, None))).Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<RegistryValidationException>(() => _service.CreateAsync(new("Entrata", JsonDirection.Rx, null, null, Json(Complete), contract, "/components/schemas/Ordine"), None));
    }

    [Fact]
    public async Task OutboundWithoutContract_IsActivatedWithAWarning()
    {
        var created = await _service.CreateAsync(new("Uscita", JsonDirection.Tx, null, null, Json(Outbound)), None);
        Assert.Empty(created.Problems);
        Assert.Contains("swagger", Assert.Single(created.Warnings), StringComparison.Ordinal);
        Assert.Equal(created.Warnings, (await _service.CheckAsync(new(JsonDirection.Tx, Json(Outbound), null, null), None)).Warnings);

        await _service.ActivateAsync(created.Id, new(created.Revision), None);
        Assert.Equal(["1A"], await States(created.Id));
        Assert.Equal(created.Warnings, (await _service.GetVersionAsync(created.Id, 1, None)).Warnings);

        // Con il contratto l'avviso sparisce; in entrata non c'è mai, perché il contratto non è previsto.
        var contract = await _contracts.AddAsync(null, Encoding.UTF8.GetBytes(Contract), None);
        Assert.Empty((await _service.SaveDraftAsync(created.Id, new(Json(Outbound), contract, "/components/schemas/Ordine", null, null), None)).Warnings);
        Assert.Empty((await Create(Complete)).Warnings);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("""{"openapi":"3.0.0"}""")]
    public async Task WrongContractFile_IsRefused(string text) =>
        Assert.Equal(["file"], (await Assert.ThrowsAsync<RegistryValidationException>(() => _contracts.AddAsync("x", Encoding.UTF8.GetBytes(text), None))).Errors.Keys);

    [Fact]
    public async Task SameContract_IsNotLoadedTwice()
    {
        await _contracts.AddAsync("Primo", Encoding.UTF8.GetBytes(Contract), None);

        Assert.Contains("Primo", (await Assert.ThrowsAsync<RegistryConstraintException>(() => _contracts.AddAsync("Secondo", Encoding.UTF8.GetBytes(Contract), None))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeletingRules_ProtectWhatIsInUse()
    {
        var id = await Activated();
        await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.DeleteAsync(id, None));
        await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.DeleteDraftAsync(id, 1, None));

        var draft = await _service.SaveDraftAsync(id, new(Json(Incomplete), null, null, null, null), None);
        await _service.DeleteDraftAsync(id, draft.Revision, None);
        Assert.Equal(["1A"], await States(id));

        await _service.SetEnabledAsync(id, false, None);
        await _service.DeleteAsync(id, None);
        await Assert.ThrowsAsync<RegistryNotFoundException>(() => _service.GetAsync(id, None));

        var only = await Create(Complete);
        await Assert.ThrowsAsync<RegistryConstraintException>(() => _service.DeleteDraftAsync(only.Id, only.Revision, None));
    }

    private Task<JsonDraftResult> Create(string profile) => _service.CreateAsync(new("Bolla", JsonDirection.Rx, null, null, Json(profile)), None);

    private async Task<int> Activated()
    {
        var created = await Create(Complete);
        await _service.ActivateAsync(created.Id, new(created.Revision), None);
        return created.Id;
    }

    private async Task<IEnumerable<string>> States(int id) => (await _service.GetAsync(id, None)).Versions.Select(version => version.Number + version.State);

    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);

    internal static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "Dem.slnx")))
        {
            folder = folder.Parent;
        }

        return folder.FullName;
    }
}
