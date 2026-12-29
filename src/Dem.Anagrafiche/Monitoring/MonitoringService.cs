using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Monitoring;

public sealed class MonitoringService(IMonitoringProcedures procedures, TimeProvider clock)
{
    /// <summary>
    /// La ricerca non ha limiti di data: un valore generico può trovare migliaia di righe. Oltre questa soglia
    /// si restituiscono le più recenti e lo si dichiara.
    /// </summary>
    public const int SearchLimit = 1000;

    public async Task<MonitoringStatus> StatusAsync(CancellationToken cancellationToken)
    {
        var lastOk = await procedures.LastSyncAsync(cancellationToken).ConfigureAwait(false);
        return new MonitoringStatus(lastOk, lastOk is null || Now() - lastOk > MonitoringRules.StaleAfter);
    }

    public async Task<MonitoringTree> TreeAsync(MonitoringReader reader, MonitoringTreeFilter filter, CancellationToken cancellationToken)
    {
        var flows = await procedures.ListFlowsAsync(cancellationToken).ConfigureAwait(false);
        if (!reader.Unrestricted)
        {
            var grants = await GrantsAsync(reader, cancellationToken).ConfigureAwait(false);
            flows = flows.Where(flow => MonitoringRules.IsGranted(grants, flow)).ToArray();
        }

        IReadOnlySet<int>? receivedToday = null;
        if (filter.TodayOnly)
        {
            var today = Now().Date;
            receivedToday = await procedures.ListFlowsReceivedAsync(today, today.AddDays(1), cancellationToken).ConfigureAwait(false);
        }

        return MonitoringRules.BuildTree(flows, filter, receivedToday);
    }

    public async Task<MonitoringGrid> GridAsync(MonitoringReader reader, MonitoringScope scope, DateOnly? lastDay, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        CheckScope(scope, errors);
        CheckDay(lastDay, "lastDay", errors);
        errors.ThrowIfAny();

        var last = lastDay ?? DateOnly.FromDateTime(Now());
        var to = last.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var visibility = await VisibilityAsync(reader, cancellationToken).ConfigureAwait(false);
        var samples = await procedures
            .ListSamplesAsync(scope, visibility, to.AddDays(-MonitoringRules.WindowDays), to, cancellationToken)
            .ConfigureAwait(false);
        return MonitoringRules.BuildGrid(last, samples);
    }

    public async Task<MonitoringTransmissions> TransmissionsAsync(
        MonitoringReader reader,
        MonitoringScope scope,
        MonitoringSearch search,
        CancellationToken cancellationToken)
    {
        var criteria = Criteria(scope, search);
        var visibility = await VisibilityAsync(reader, cancellationToken).ConfigureAwait(false);
        var rows = await procedures.ListTransmissionsAsync(scope, visibility, criteria, cancellationToken).ConfigureAwait(false);
        var codes = await procedures.ListStatusCodesAsync(cancellationToken).ConfigureAwait(false);
        var truncated = criteria.Limit is { } limit && rows.Count >= limit;
        return new MonitoringTransmissions(
            (truncated ? rows.Take(SearchLimit) : rows).Select(row => Present(row, codes)).ToArray(),
            truncated);
    }

    public async Task<MonitoringDetail> DetailAsync(MonitoringReader reader, long id, CancellationToken cancellationToken)
    {
        // Una trasmissione fuori perimetro risponde come una che non esiste.
        var visibility = await VisibilityAsync(reader, cancellationToken).ConfigureAwait(false);
        var detail = await procedures.FindDetailAsync(id, visibility, cancellationToken).ConfigureAwait(false) ?? throw NotFound();
        return detail with
        {
            Events = detail.Events.Select(row => row with
            {
                Description = MonitoringRules.MaskNetworkPaths(row.Description),
                SourceDetail = MonitoringRules.MaskNetworkPaths(row.SourceDetail),
                HostError = row.HostError is "0" ? null : MonitoringRules.MaskNetworkPaths(row.HostError),
            }).ToArray(),
        };
    }

    public async Task<IReadOnlyList<MonitoringHostError>> HostErrorsAsync(MonitoringReader reader, long id, CancellationToken cancellationToken)
    {
        var visibility = await VisibilityAsync(reader, cancellationToken).ConfigureAwait(false);
        var rows = await procedures.ListHostErrorsAsync(id, visibility, cancellationToken).ConfigureAwait(false) ?? throw NotFound();
        return rows.Select(row => row with
        {
            Text = MonitoringRules.MaskNetworkPaths(row.Text),
            Log = MonitoringRules.MaskNetworkPaths(row.Log),
        }).ToArray();
    }

    private async Task<MonitoringVisibility?> VisibilityAsync(MonitoringReader reader, CancellationToken cancellationToken)
    {
        if (reader.Unrestricted)
        {
            return null;
        }

        var grants = await GrantsAsync(reader, cancellationToken).ConfigureAwait(false);
        var flows = await procedures.ListFlowsAsync(cancellationToken).ConfigureAwait(false);
        return new MonitoringVisibility(
            flows.Where(flow => MonitoringRules.IsGranted(grants, flow)).Select(flow => flow.Id).ToArray(),
            grants);
    }

    private async Task<MonitoringGrants> GrantsAsync(MonitoringReader reader, CancellationToken cancellationToken) =>
        MonitoringRules.GrantsOf(reader, await procedures.ListGrantsAsync(reader.UserId, cancellationToken).ConfigureAwait(false));

    private static MonitoringCriteria Criteria(MonitoringScope scope, MonitoringSearch search)
    {
        var errors = new FieldErrors();
        CheckScope(scope, errors);

        var byDocKey = search.DocKey is not null;
        var byMasterInfo = search.MasterInfo is not null;
        var byCell = search.Day is not null || search.Hour is not null;
        if ((byDocKey ? 1 : 0) + (byMasterInfo ? 1 : 0) + (byCell ? 1 : 0) != 1)
        {
            errors.Fail("day", "Indica una cella (giorno e ora) oppure un solo criterio di ricerca.");
        }

        if (byCell)
        {
            if (search.Day is null)
            {
                errors.Add("day", "Il giorno è obbligatorio.");
            }

            if (search.Hour is not (>= 0 and < MonitoringRules.HoursPerDay))
            {
                errors.Add("hour", "L'ora deve essere tra 0 e 23.");
            }

            CheckDay(search.Day, "day", errors);
            errors.ThrowIfAny();
            var from = search.Day!.Value.ToDateTime(new TimeOnly(search.Hour!.Value, 0));
            return new MonitoringCriteria(from, from.AddHours(1), null, null, null);
        }

        if (scope.View == MonitoringView.Po)
        {
            errors.Add(byDocKey ? "docKey" : "masterInfo", "La ricerca non è disponibile in PO view.");
        }

        // Nessun Trim: come online, gli spazi fanno parte del valore cercato.
        if (byDocKey && string.IsNullOrWhiteSpace(search.DocKey))
        {
            errors.Add("docKey", "Inserisci il valore da cercare in Doc key.");
        }

        if (byMasterInfo && string.IsNullOrWhiteSpace(search.MasterInfo))
        {
            errors.Add("masterInfo", "Inserisci il valore da cercare in Master info.");
        }

        errors.ThrowIfAny();
        return new MonitoringCriteria(null, null, search.DocKey, search.MasterInfo, SearchLimit + 1);
    }

    private static void CheckScope(MonitoringScope scope, FieldErrors errors)
    {
        if (scope.CompanyId <= 0)
        {
            errors.Add("companyId", "Seleziona almeno un'azienda.");
        }
    }

    // Ai due estremi del calendario il calcolo della finestra uscirebbe dall'intervallo di DateTime.
    private static void CheckDay(DateOnly? day, string field, FieldErrors errors)
    {
        if (day is { Year: < 2000 or > 2100 })
        {
            errors.Add(field, "La data non è valida.");
        }
    }

    private static MonitoringTransmission Present(MonitoringTransmissionRow row, IReadOnlyDictionary<int, string> codes) =>
        new(
            row.Id,
            MonitoringRules.StatusOf(row.EventType, row.StatusCode, row.HostRows, row.HostRejected),
            row.ProcessedAt,
            row.DocKey,
            row.MasterInfo,
            row.DeliveryType,
            row.ReceivedAt,
            row.FlowId,
            row.StatusCode,
            codes.GetValueOrDefault(row.StatusCode),
            MonitoringRules.Label(row.CompanyCode, row.CompanyDescription),
            MonitoringRules.Label(row.PlantCode, row.PlantDescription),
            MonitoringRules.Label(row.ActorCode, row.ActorDescription),
            row.DocTypeDescription);

    private static RegistryNotFoundException NotFound() =>
        new("Trasmissione non trovata", "Nessuna trasmissione corrisponde all'ID richiesto.");

    private DateTime Now() => clock.GetLocalNow().DateTime;
}
