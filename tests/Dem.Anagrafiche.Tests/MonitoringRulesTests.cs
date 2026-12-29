using Dem.Anagrafiche.Monitoring;

namespace Dem.Anagrafiche.Tests;

public sealed class MonitoringRulesTests
{
    private static readonly DateOnly LastDay = new(2026, 12, 21);

    [Theory]
    [InlineData(0, 190, 0, 0, "OK")]
    [InlineData(null, 190, 0, 0, "OK")]
    [InlineData(0, 390, 0, 0, "OK")]
    [InlineData(0, 1090, 0, 0, "OK")]
    [InlineData(2, 190, 0, 0, "KO")]
    [InlineData(1, 220, 0, 0, "KO")]
    [InlineData(2, 90, 0, 0, "KO")]
    [InlineData(0, 220, 0, 0, "Pending")]
    [InlineData(0, 290, 0, 0, "Pending")]
    [InlineData(0, 285, 0, 0, "Pending")]
    // I tre casi reali del §5.2: 1239910, 1239911 e 1239909.
    [InlineData(0, 190, 9, 0, "OK")]
    [InlineData(0, 190, 924, 13, "ErrGiallo")]
    [InlineData(0, 190, 231, 231, "KO")]
    // Le righe host contano solo per le RX completate.
    [InlineData(0, 390, 5, 5, "OK")]
    public void Status_FollowsOnlineConsole(int? eventType, int code, int hostRows, int rejected, string expected) =>
        Assert.Equal(expected, MonitoringRules.StatusOf(eventType, code, hostRows, rejected));

    [Theory]
    [InlineData("A")]
    [InlineData("O", "OK", "OK")]
    [InlineData("K", "KO")]
    [InlineData("K", "KO", "ErrGiallo")]
    // Il giallo della cella non equivale a ErrGiallo: da solo, dà K.
    [InlineData("K", "ErrGiallo")]
    [InlineData("E", "OK", "KO")]
    [InlineData("E", "ErrGiallo", "OK")]
    [InlineData("P", "OK", "KO", "Pending")]
    [InlineData("P", "Pending")]
    public void Cell_ColorDependsOnTheMixOfStatuses(string expected, params string[] statuses) =>
        Assert.Equal(expected, MonitoringRules.CellOf(statuses));

    [Fact]
    public void Grid_HasSevenDaysEndingWithTheLastOneAndTwentyFourHours()
    {
        var grid = MonitoringRules.BuildGrid(LastDay, []);

        Assert.Equal(new DateOnly(2026, 12, 15), grid.Days[0]);
        Assert.Equal(LastDay, grid.Days[^1]);
        Assert.Equal(7, grid.Days.Count);
        Assert.Equal(24, grid.Hours.Count);
        Assert.All(grid.Hours, hour => Assert.All(hour.Cells, cell => Assert.Equal(new MonitoringCell(0, "A", 0), cell)));
    }

    [Fact]
    public void Grid_LeavesCode90OutOfCountAndColor()
    {
        var grid = MonitoringRules.BuildGrid(LastDay,
        [
            Sample(21, 9, 190, 0),
            Sample(21, 9, 390, 0),
            Sample(21, 9, MonitoringRules.GatewayCompleted, 2),
            Sample(21, 10, MonitoringRules.GatewayCompleted, 2),
        ]);

        Assert.Equal(new MonitoringCell(2, "O", 1), grid.Hours[9].Cells[6]);
        Assert.Equal(new MonitoringCell(0, "A", 1), grid.Hours[10].Cells[6]);
    }

    [Fact]
    public void Grid_PutsEachTransmissionInItsReceptionHour()
    {
        var grid = MonitoringRules.BuildGrid(LastDay,
        [
            new MonitoringSample(new DateTime(2026, 12, 15, 0, 0, 0), 190, 0, 0, 0),
            new MonitoringSample(new DateTime(2026, 12, 15, 0, 59, 59, 997), 190, 2, 0, 0),
            new MonitoringSample(new DateTime(2026, 12, 15, 1, 0, 0), 220, 0, 0, 0),
        ]);

        Assert.Equal(new MonitoringCell(2, "E", 0), grid.Hours[0].Cells[0]);
        Assert.Equal(new MonitoringCell(1, "P", 0), grid.Hours[1].Cells[0]);
    }

    [Fact]
    public void Tree_HasOneLeafPerFlowAlsoWithCurrentDayOnly()
    {
        MonitoringFlow[] flows = [Flow(1, 5, "Zeta"), Flow(2, 6, "alfa"), Flow(3, 7, "Beta", active: false)];

        var all = MonitoringRules.BuildTree(flows, Filter(activeOnly: false), null);
        var active = MonitoringRules.BuildTree(flows, Filter(activeOnly: true), null);
        var today = MonitoringRules.BuildTree(flows, Filter(activeOnly: true), new HashSet<int> { 2, 3 });

        Assert.Equal(["alfa", "Beta", "Zeta"], Leaves(all).Select(leaf => leaf.Text));
        Assert.Equal([2, 1], Leaves(active).Select(leaf => leaf.FlowId!.Value));
        var only = Assert.Single(Leaves(today));
        Assert.Equal("ID_DOC_TYPE:1.10.6", only.Id);
        Assert.Equal("D", only.Type);
    }

    [Fact]
    public void Tree_PoViewStopsAtTheActor()
    {
        var tree = MonitoringRules.BuildTree([Flow(1, 5, "Zeta")], Filter(activeOnly: true) with { View = MonitoringView.Po }, null);

        var actor = Assert.Single(Assert.Single(Assert.Single(tree.Nodes).Children).Children);
        Assert.Equal("ID_ACTOR:1.10", actor.Id);
        Assert.Equal("X1 - Attore", actor.Text);
        Assert.Empty(actor.Children);
    }

    [Fact]
    public void Tree_FiltersNarrowOnlyTheListsBelowThem()
    {
        MonitoringFlow[] flows =
        [
            Flow(1, 5, "Zeta"),
            Flow(2, 5, "Zeta") with { CompanyId = 2, CompanyCode = "C002", PlantId = 6, ActorId = 11 },
        ];

        var tree = MonitoringRules.BuildTree(flows, Filter(activeOnly: true) with { CompanyId = 2 }, null);

        Assert.Equal(2, tree.Companies.Count);
        Assert.Equal([6], tree.Plants.Select(option => option.Id));
        Assert.Equal([11], tree.Actors.Select(option => option.Id));
        Assert.Equal([2], tree.Nodes.Select(node => node.CompanyId));
    }

    [Theory]
    [InlineData(@"\\10.0.0.1\Share\Cartella\DRAGO: Nome utente o password non corretta.", @"[percorso di rete]\DRAGO: Nome utente o password non corretta.")]
    [InlineData(@"\\srv\Share\Una cartella\DRAGO\: accesso negato", @"[percorso di rete]\: accesso negato")]
    [InlineData(@"File a.csv copied from \\srv\in\a.csv to \\srv2\out\b.csv", @"File a.csv copied from [percorso di rete]\a.csv to [percorso di rete]\b.csv")]
    [InlineData(@"\\srv not found", "[percorso di rete] not found")]
    [InlineData("File downloaded", "File downloaded")]
    [InlineData(null, null)]
    public void NetworkPaths_LoseServerAndFolders(string? text, string? expected) =>
        Assert.Equal(expected, MonitoringRules.MaskNetworkPaths(text));

    private static MonitoringSample Sample(int day, int hour, int code, int eventType) =>
        new(new DateTime(2026, 12, day, hour, 30, 0), code, eventType, 0, 0);

    private static MonitoringTreeFilter Filter(bool activeOnly) =>
        new(MonitoringView.Flows, activeOnly, false, null, null, null);

    private static MonitoringFlow Flow(int id, int docTypeId, string document, bool active = true) =>
        new(id, active, 1, 1, "C001", "CODETEX", 1, "AZ", "Andezeno", 10, "X1", "Attore", docTypeId, document);

    private static MonitoringNode[] Leaves(MonitoringTree tree) =>
        tree.Nodes.SelectMany(company => company.Children).SelectMany(plant => plant.Children).SelectMany(actor => actor.Children).ToArray();
}
