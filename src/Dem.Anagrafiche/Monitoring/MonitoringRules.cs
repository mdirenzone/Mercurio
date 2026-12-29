using System.Globalization;
using System.Text.RegularExpressions;

namespace Dem.Anagrafiche.Monitoring;

/// <summary>
/// Regole della console online, ricavate e verificate sui dati reali
/// (docs/guida-integrazione-data-flow-monitoring.md, §5.2 e §7.1).
/// </summary>
public static partial class MonitoringRules
{
    public const int DeliveryRx = 1;
    public const int DeliveryTx = 2;
    public const int DeliveryPo = 3;

    /// <summary>RX GATEWAY - Completed: compare nel dettaglio, ma non conta e non colora la cella.</summary>
    public const int GatewayCompleted = 90;

    public const int RxCompleted = 190;
    public const int TxCompleted = 390;
    public const int TestCompleted = 1090;

    /// <summary>Valore di SCHO_STATUS per una riga scartata dall'host.</summary>
    public const int HostRowRejected = -10;

    public const string Ok = "OK";
    public const string Ko = "KO";
    public const string Pending = "Pending";
    public const string PartialReject = "ErrGiallo";

    public const string CellEmpty = "A";
    public const string CellPending = "P";
    public const string CellOk = "O";
    public const string CellKo = "K";
    public const string CellMixed = "E";

    public const int WindowDays = 7;
    public const int HoursPerDay = 24;

    // Tre giri della copia automatica, che la guida propone ogni 5 minuti (§10.2).
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(15);

    private static readonly StringComparer Names = StringComparer.Create(CultureInfo.GetCultureInfo("it-IT"), ignoreCase: true);

    public static string StatusOf(int? eventType, int statusCode, int hostRows, int hostRejected)
    {
        if (eventType is not null and not 0)
        {
            return Ko;
        }

        if (statusCode is not (RxCompleted or TxCompleted or TestCompleted))
        {
            return Pending;
        }

        if (statusCode == RxCompleted && hostRejected > 0)
        {
            return hostRejected >= hostRows ? Ko : PartialReject;
        }

        return Ok;
    }

    /// <summary>Operator usa stabilimenti, attori e flussi assegnati; Customer solo le coppie stabilimento e attore.</summary>
    public static MonitoringGrants GrantsOf(MonitoringReader reader, MonitoringGrants grants) =>
        new(
            reader.Operator ? grants.Plants : new HashSet<int>(),
            reader.Operator ? grants.Actors : new HashSet<int>(),
            reader.Operator ? grants.Flows : new HashSet<int>(),
            reader.Customer ? grants.Pairs : new HashSet<(int, int)>());

    /// <summary>
    /// Le assegnazioni si sommano: un attore o un flusso in più allarga lo stabilimento, non lo restringe.
    /// Verificato online il 28/12/2026 con OperatorTest1 e CustomerTest1.
    /// </summary>
    public static bool IsGranted(MonitoringGrants grants, MonitoringFlow flow) =>
        grants.Plants.Contains(flow.PlantId)
        || grants.Actors.Contains(flow.ActorId)
        || grants.Flows.Contains(flow.Id)
        || grants.Pairs.Contains((flow.PlantId, flow.ActorId));

    public static bool IsCounted(int statusCode) => statusCode != GatewayCompleted;

    /// <summary>Colore della cella a partire dagli stati delle sole righe contate.</summary>
    public static string CellOf(IEnumerable<string> statuses)
    {
        var any = false;
        var ok = false;
        var other = false;
        foreach (var status in statuses)
        {
            any = true;
            switch (status)
            {
                case Pending:
                    return CellPending;
                case Ok:
                    ok = true;
                    break;
                default:
                    other = true;
                    break;
            }
        }

        if (!any)
        {
            return CellEmpty;
        }

        return ok ? (other ? CellMixed : CellOk) : CellKo;
    }

    public static MonitoringGrid BuildGrid(DateOnly lastDay, IEnumerable<MonitoringSample> samples)
    {
        var firstDay = lastDay.AddDays(1 - WindowDays);
        var buckets = samples.ToLookup(sample => (DateOnly.FromDateTime(sample.ReceivedAt), sample.ReceivedAt.Hour));
        var days = Enumerable.Range(0, WindowDays).Select(firstDay.AddDays).ToArray();
        var hours = Enumerable.Range(0, HoursPerDay)
            .Select(hour => new MonitoringHour(hour, days.Select(day => Cell([.. buckets[(day, hour)]])).ToArray()))
            .ToArray();
        return new MonitoringGrid(days, hours);
    }

    private static MonitoringCell Cell(IReadOnlyCollection<MonitoringSample> samples)
    {
        var counted = samples.Where(sample => IsCounted(sample.StatusCode)).ToArray();
        var state = CellOf(counted.Select(sample => StatusOf(sample.EventType, sample.StatusCode, sample.HostRows, sample.HostRejected)));
        return new MonitoringCell(counted.Length, state, samples.Count - counted.Length);
    }

    /// <summary>
    /// Una foglia per flusso. Online, con "Current day only", la foglia si ripete per ogni trasmissione:
    /// è un difetto e qui non viene riprodotto (§11.1).
    /// </summary>
    /// <param name="receivedToday">Flussi con trasmissioni di oggi, oppure null se il filtro è spento.</param>
    public static MonitoringTree BuildTree(
        IReadOnlyCollection<MonitoringFlow> flows,
        MonitoringTreeFilter filter,
        IReadOnlySet<int>? receivedToday)
    {
        var visible = flows.Where(flow => !filter.ActiveOnly || flow.Active).ToArray();
        var inCompany = visible.Where(flow => filter.CompanyId is null || flow.CompanyId == filter.CompanyId).ToArray();
        var inPlant = inCompany.Where(flow => filter.PlantId is null || flow.PlantId == filter.PlantId).ToArray();
        var leaves = inPlant
            .Where(flow => filter.ActorId is null || flow.ActorId == filter.ActorId)
            .Where(flow => receivedToday is null || receivedToday.Contains(flow.Id));

        return new MonitoringTree(
            CompanyNodes(leaves, withDocuments: filter.View == MonitoringView.Flows),
            Options(visible, flow => flow.CompanyId, flow => flow.CompanyCode, flow => flow.CompanyDescription),
            Options(inCompany, flow => flow.PlantId, flow => flow.PlantCode, flow => flow.PlantDescription),
            Options(inPlant, flow => flow.ActorId, flow => flow.ActorCode, flow => flow.ActorDescription));
    }

    private static MonitoringNode[] CompanyNodes(IEnumerable<MonitoringFlow> flows, bool withDocuments) =>
        flows.GroupBy(flow => flow.CompanyId)
            .OrderBy(group => group.First().CompanyCode, Names)
            .Select(group =>
            {
                var first = group.First();
                return new MonitoringNode(
                    Key("ID_COMPANY", first.CompanyId),
                    "C",
                    Label(first.CompanyCode, first.CompanyDescription),
                    first.CompanyId,
                    null,
                    null,
                    null,
                    null,
                    PlantNodes(group, withDocuments));
            })
            .ToArray();

    private static MonitoringNode[] PlantNodes(IEnumerable<MonitoringFlow> flows, bool withDocuments) =>
        flows.GroupBy(flow => flow.PlantId)
            .OrderBy(group => group.First().PlantDescription, Names)
            .Select(group =>
            {
                var first = group.First();
                return new MonitoringNode(
                    Key("ID_PLANT", first.PlantId),
                    "P",
                    Label(first.PlantCode, first.PlantDescription),
                    first.CompanyId,
                    first.PlantId,
                    null,
                    null,
                    null,
                    ActorNodes(group, withDocuments));
            })
            .ToArray();

    private static MonitoringNode[] ActorNodes(IEnumerable<MonitoringFlow> flows, bool withDocuments) =>
        flows.GroupBy(flow => flow.ActorId)
            .OrderBy(group => group.First().ActorDescription, Names)
            .Select(group =>
            {
                var first = group.First();
                return new MonitoringNode(
                    Key("ID_ACTOR", first.PlantId, first.ActorId),
                    "A",
                    Label(first.ActorCode, first.ActorDescription),
                    first.CompanyId,
                    first.PlantId,
                    first.ActorId,
                    null,
                    null,
                    withDocuments ? DocumentNodes(group) : []);
            })
            .ToArray();

    private static MonitoringNode[] DocumentNodes(IEnumerable<MonitoringFlow> flows) =>
        flows.OrderBy(flow => flow.DocTypeDescription, Names)
            .ThenBy(flow => flow.Id)
            .Select(flow => new MonitoringNode(
                Key("ID_DOC_TYPE", flow.PlantId, flow.ActorId, flow.DocTypeId),
                "D",
                flow.DocTypeDescription,
                flow.CompanyId,
                flow.PlantId,
                flow.ActorId,
                flow.DocTypeId,
                flow.Id,
                []))
            .ToArray();

    private static MonitoringOption[] Options(
        IEnumerable<MonitoringFlow> flows,
        Func<MonitoringFlow, int> id,
        Func<MonitoringFlow, string> code,
        Func<MonitoringFlow, string> description) =>
        flows.DistinctBy(id)
            .OrderBy(description, Names)
            .ThenBy(code, Names)
            .GroupBy(flow => Label(code(flow), description(flow)))
            // Lo stesso soggetto può esistere in due aziende con ID diversi: senza l'azienda le voci sarebbero uguali.
            .SelectMany(group => group.Select(flow =>
                new MonitoringOption(id(flow), group.Count() == 1 ? group.Key : group.Key + " (" + flow.CompanyCode + ")")))
            .ToArray();

    public static string Label(string? code, string? description)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return description ?? "";
        }

        return string.IsNullOrWhiteSpace(description) ? code : code + " - " + description;
    }

    /// <summary>
    /// Alcuni eventi del gateway riportano il percorso di rete completo. Server e cartelle non devono uscire
    /// dall'API: resta solo l'ultimo elemento, che basta a riconoscere il canale.
    /// </summary>
    public static string? MaskNetworkPaths(string? text) =>
        text is null || !text.Contains(@"\\", StringComparison.Ordinal)
            ? text
            : NetworkPath().Replace(text, match => match.Value.EndsWith('\\') ? @"[percorso di rete]\" : "[percorso di rete]");

    [GeneratedRegex("""\\\\(?:(?:[^\\\r\n:;"'<>|]*[^\\\s:;"'<>|]\\)+|[^\\\s:;"'<>|]+)""")]
    private static partial Regex NetworkPath();

    private static string Key(string kind, params int[] ids) =>
        kind + ":" + string.Join('.', ids.Select(id => id.ToString(CultureInfo.InvariantCulture)));
}
