using Dem.Anagrafiche.Monitoring;
using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Tests;

public sealed class MonitoringServiceTests
{
    private static readonly MonitoringReader Admin = new(1, Unrestricted: true, Operator: false, Customer: false);
    private static readonly MonitoringReader Operator = new(7, Unrestricted: false, Operator: true, Customer: false);
    private static readonly MonitoringReader Customer = new(7, Unrestricted: false, Operator: false, Customer: true);
    private static readonly MonitoringScope Company = new(MonitoringView.Flows, 1, null, null, null, true);

    [Fact]
    public async Task Grid_ReadsSevenDaysUpToTheEndOfTheLastOne()
    {
        var store = new FakeStore();

        await Service(store).GridAsync(Admin, Company, new DateOnly(2026, 12, 7), CancellationToken.None);

        Assert.Equal((new DateTime(2026, 12, 1), new DateTime(2026, 12, 8)), store.Window);
    }

    [Fact]
    public async Task Cell_ReadsOneHourWithoutLimit()
    {
        var store = new FakeStore();

        await Service(store).TransmissionsAsync(Admin, Company, new MonitoringSearch(new DateOnly(2026, 12, 17), 23, null, null), CancellationToken.None);

        Assert.Equal(new MonitoringCriteria(new DateTime(2026, 12, 17, 23, 0, 0), new DateTime(2026, 12, 18), null, null, null), store.Criteria);
    }

    [Theory]
    [InlineData("", null, "docKey")]
    [InlineData("  ", null, "docKey")]
    [InlineData(null, "", "masterInfo")]
    [InlineData("a", "b", "day")]
    [InlineData(null, null, "day")]
    public async Task Search_RejectsBlankOrAmbiguousValues(string? docKey, string? masterInfo, string field)
    {
        var store = new FakeStore();

        var error = await Assert.ThrowsAsync<RegistryValidationException>(() =>
            Service(store).TransmissionsAsync(Admin, Company, new MonitoringSearch(null, null, docKey, masterInfo), CancellationToken.None));

        Assert.Contains(field, error.Errors.Keys);
        Assert.Null(store.Criteria);
    }

    [Fact]
    public async Task Search_KeepsTheSpacesAroundTheValue()
    {
        var store = new FakeStore();

        await Service(store).TransmissionsAsync(Admin, Company, new MonitoringSearch(null, null, " 2617195 ", null), CancellationToken.None);

        Assert.Equal(" 2617195 ", store.Criteria?.DocKey);
        Assert.Null(store.Criteria?.From);
    }

    [Fact]
    public async Task Search_DeclaresWhenRowsAreCut()
    {
        var store = new FakeStore { Rows = MonitoringService.SearchLimit + 1 };

        var result = await Service(store).TransmissionsAsync(Admin, Company, new MonitoringSearch(null, null, "1", null), CancellationToken.None);

        Assert.True(result.Truncated);
        Assert.Equal(MonitoringService.SearchLimit, result.Rows.Count);
    }

    [Fact]
    public async Task Requests_WithoutCompanyAreRejected()
    {
        var service = Service(new FakeStore());
        var scope = Company with { CompanyId = 0 };

        await Assert.ThrowsAsync<RegistryValidationException>(() => service.GridAsync(Admin, scope, null, CancellationToken.None));
        await Assert.ThrowsAsync<RegistryValidationException>(() =>
            service.TransmissionsAsync(Admin, scope, new MonitoringSearch(null, null, "x", null), CancellationToken.None));
    }

    [Fact]
    public async Task Transmission_ShowsProgressCodeAsEventTypeAndComputedStatus()
    {
        var store = new FakeStore { Rows = 1 };

        var result = await Service(store).TransmissionsAsync(Admin, Company, new MonitoringSearch(new DateOnly(2026, 12, 17), 12, null, null), CancellationToken.None);

        var row = Assert.Single(result.Rows);
        Assert.Equal(170, row.EventType);
        Assert.Equal("RX CORE - Controllo dati HOST", row.EventTypeDescription);
        Assert.Equal("KO", row.Status);
        Assert.Equal("C001 - CODETEX", row.Company);
        Assert.Equal("", row.Actor);
    }

    [Fact]
    public async Task Status_IsStaleWhenTheCopyIsOld()
    {
        var now = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

        Assert.True((await Service(new FakeStore { LastOk = now.DateTime.AddMinutes(-16) }, now).StatusAsync(CancellationToken.None)).Stale);
        Assert.False((await Service(new FakeStore { LastOk = now.DateTime.AddMinutes(-14) }, now).StatusAsync(CancellationToken.None)).Stale);
        Assert.True((await Service(new FakeStore(), now).StatusAsync(CancellationToken.None)).Stale);
    }

    [Fact]
    public async Task Detail_UnknownTransmissionIsNotFound()
    {
        var service = Service(new FakeStore());

        await Assert.ThrowsAsync<RegistryNotFoundException>(() => service.DetailAsync(Admin, 1, CancellationToken.None));
        await Assert.ThrowsAsync<RegistryNotFoundException>(() => service.HostErrorsAsync(Admin, 1, CancellationToken.None));
    }

    [Fact]
    public async Task Administrator_HasNoLimits()
    {
        var store = new FakeStore { Flows = Catalog };

        var tree = await Service(store).TreeAsync(Admin, Everything, CancellationToken.None);
        await Service(store).GridAsync(Admin, Company, null, CancellationToken.None);

        Assert.Equal([1, 2, 3, 4], Leaves(tree));
        Assert.Null(store.Visibility);
        Assert.Null(store.GrantsRequestedFor);
    }

    [Fact]
    public async Task Operator_AddsPlantsActorsAndFlows()
    {
        // Stabilimento 6 (flussi 1 e 2), attore 222 altrove (flusso 3): come nella prova online con OperatorTest1.
        var store = new FakeStore { Flows = Catalog, Grants = Grants(plants: [6], actors: [222]) };
        Assert.Equal<int[]>([1, 2, 3], await Leaves(store, Operator));
        Assert.Equal(7, store.GrantsRequestedFor);

        store = new FakeStore { Flows = Catalog, Grants = Grants(plants: [6], flows: [1, 4]) };
        Assert.Equal<int[]>([1, 2, 4], await Leaves(store, Operator));
    }

    [Fact]
    public async Task Customer_SeesOnlyTheAssignedPairs()
    {
        var store = new FakeStore { Flows = Catalog, Grants = Grants(plants: [4], actors: [222], flows: [4], pairs: [(6, 126), (4, 126)]) };

        // Stabilimenti, attori e flussi non valgono per un Customer, e l'attore 126 a Prato non apre il resto di Prato.
        Assert.Equal<int[]>([1], await Leaves(store, Customer));
    }

    [Fact]
    public async Task Operator_IgnoresCustomerPairs()
    {
        var store = new FakeStore { Flows = Catalog, Grants = Grants(pairs: [(6, 126)]) };

        Assert.Empty(await Leaves(store, Operator));
    }

    [Fact]
    public async Task Lists_OfferOnlyWhatTheUserCanSee()
    {
        var store = new FakeStore { Flows = Catalog, Grants = Grants(plants: [6]) };

        var tree = await Service(store).TreeAsync(Operator, Everything, CancellationToken.None);

        Assert.Equal([6], tree.Plants.Select(option => option.Id));
        Assert.Equal([126, 137], tree.Actors.Select(option => option.Id).Order());
    }

    [Fact]
    public async Task EveryReadCarriesTheLimits()
    {
        var store = new FakeStore { Flows = Catalog, Grants = Grants(plants: [6]) };
        var service = Service(store);

        await service.GridAsync(Operator, Company, null, CancellationToken.None);
        Assert.Equal([1, 2], store.TakeVisibility()?.FlowIds);

        await service.TransmissionsAsync(Operator, Company, new MonitoringSearch(null, null, "x", null), CancellationToken.None);
        Assert.Equal([1, 2], store.TakeVisibility()?.FlowIds);

        await Assert.ThrowsAsync<RegistryNotFoundException>(() => service.DetailAsync(Operator, 1, CancellationToken.None));
        Assert.Equal([1, 2], store.TakeVisibility()?.FlowIds);

        await Assert.ThrowsAsync<RegistryNotFoundException>(() => service.HostErrorsAsync(Operator, 1, CancellationToken.None));
        Assert.Equal([1, 2], store.TakeVisibility()?.FlowIds);
    }

    [Fact]
    public async Task WithoutRolesOrAssignmentsNothingIsVisible()
    {
        var nobody = new MonitoringReader(7, false, false, false);
        var store = new FakeStore { Flows = Catalog, Grants = Grants(plants: [6], actors: [222], flows: [4], pairs: [(6, 126)]) };
        Assert.Empty(await Leaves(store, nobody));

        store = new FakeStore { Flows = Catalog };
        await Service(store).GridAsync(Operator, Company, null, CancellationToken.None);
        Assert.Empty(store.Visibility!.FlowIds);
    }

    private static readonly MonitoringTreeFilter Everything = new(MonitoringView.Flows, true, false, null, null, null);

    private static readonly MonitoringFlow[] Catalog = [Flow(1, 6, 126), Flow(2, 6, 137), Flow(3, 4, 222), Flow(4, 4, 179)];

    private static MonitoringFlow Flow(int id, int plantId, int actorId) =>
        new(id, true, 1, 1, "C001", "CODETEX", plantId, "P" + plantId, "Stabilimento " + plantId, actorId, "A" + actorId, "Attore " + actorId, id, "Tipo " + id);

    private static MonitoringGrants Grants(int[]? plants = null, int[]? actors = null, int[]? flows = null, (int, int)[]? pairs = null) =>
        new((plants ?? []).ToHashSet(), (actors ?? []).ToHashSet(), (flows ?? []).ToHashSet(), (pairs ?? []).ToHashSet());

    private static async Task<int[]> Leaves(FakeStore store, MonitoringReader reader) =>
        Leaves(await Service(store).TreeAsync(reader, Everything, CancellationToken.None));

    private static int[] Leaves(MonitoringTree tree)
    {
        return tree.Nodes.SelectMany(Walk).Order().ToArray();

        static IEnumerable<int> Walk(MonitoringNode node) =>
            node.FlowId is { } id ? [id] : node.Children.SelectMany(Walk);
    }

    private static MonitoringService Service(FakeStore store, DateTimeOffset? now = null) =>
        new(store, new FixedClock(now ?? new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero)));

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeStore : IMonitoringProcedures
    {
        public DateTime? LastOk { get; init; }

        public IReadOnlyList<MonitoringFlow> Flows { get; init; } = [];

        public MonitoringGrants Grants { get; init; } = MonitoringServiceTests.Grants();

        public int? GrantsRequestedFor { get; private set; }

        public MonitoringVisibility? Visibility { get; private set; }

        public MonitoringVisibility? TakeVisibility()
        {
            var last = Visibility;
            Visibility = null;
            return last;
        }

        public Task<MonitoringGrants> ListGrantsAsync(int userId, CancellationToken cancellationToken)
        {
            GrantsRequestedFor = userId;
            return Task.FromResult(Grants);
        }

        public int Rows { get; init; }

        public (DateTime From, DateTime To)? Window { get; private set; }

        public MonitoringCriteria? Criteria { get; private set; }

        public Task<DateTime?> LastSyncAsync(CancellationToken cancellationToken) => Task.FromResult(LastOk);

        public Task<IReadOnlyList<MonitoringFlow>> ListFlowsAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Flows);

        public Task<IReadOnlySet<int>> ListFlowsReceivedAsync(DateTime from, DateTime to, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<int>>(new HashSet<int>());

        public Task<IReadOnlyList<MonitoringSample>> ListSamplesAsync(MonitoringScope scope, MonitoringVisibility? visibility, DateTime from, DateTime to, CancellationToken cancellationToken)
        {
            Visibility = visibility;
            Window = (from, to);
            return Task.FromResult<IReadOnlyList<MonitoringSample>>([]);
        }

        public Task<IReadOnlyList<MonitoringTransmissionRow>> ListTransmissionsAsync(
            MonitoringScope scope,
            MonitoringVisibility? visibility,
            MonitoringCriteria criteria,
            CancellationToken cancellationToken)
        {
            Visibility = visibility;
            Criteria = criteria;
            var row = new MonitoringTransmissionRow(
                1, null, null, null, null, "RX", 1, 170, 2, 0, 0, "C001", "CODETEX", "AZ", "Andezeno", null, null, "BEM");
            return Task.FromResult<IReadOnlyList<MonitoringTransmissionRow>>(Enumerable.Repeat(row, Rows).ToArray());
        }

        public Task<IReadOnlyDictionary<int, string>> ListStatusCodesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<int, string>>(new Dictionary<int, string> { [170] = "RX CORE - Controllo dati HOST" });

        public Task<MonitoringDetail?> FindDetailAsync(long id, MonitoringVisibility? visibility, CancellationToken cancellationToken)
        {
            Visibility = visibility;
            return Task.FromResult<MonitoringDetail?>(null);
        }

        public Task<IReadOnlyList<MonitoringHostError>?> ListHostErrorsAsync(long id, MonitoringVisibility? visibility, CancellationToken cancellationToken)
        {
            Visibility = visibility;
            return Task.FromResult<IReadOnlyList<MonitoringHostError>?>(null);
        }
    }
}
