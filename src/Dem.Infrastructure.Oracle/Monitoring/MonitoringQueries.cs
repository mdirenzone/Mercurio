using Dem.Anagrafiche.Monitoring;
using Dem.Infrastructure.Oracle.Data;

namespace Dem.Infrastructure.Oracle.Monitoring;

/// <summary>
/// Il perimetro RX/TX (azienda, stabilimento, attore, tipo documento) viene sempre da MRC_MONFLUSSI: lo stabilimento
/// scritto sulla trasmissione può essere un altro. Solo le PO, che non hanno flusso, usano quello della riga.
/// </summary>
internal static class MonitoringQueries
{
    private const long PairFactor = 10_000_000_000;

    /// <summary>Le sole trasmissioni che l'utente può leggere, anche quando le chiede per ID.</summary>
    public static IQueryable<MrcTrasmissione> Visible(MercurioDbContext database, MonitoringVisibility? visibility)
    {
        if (visibility is null)
        {
            return database.Trasmissioni;
        }

        var flowIds = visibility.FlowIds;
        var plants = visibility.Grants.Plants.ToArray();
        var actors = visibility.Grants.Actors.ToArray();
        var pairs = visibility.Grants.Pairs.Select(pair => (pair.PlantId * PairFactor) + pair.ActorId).ToArray();
        return database.Trasmissioni.Where(row =>
            ((row.IdDeliveryType == MonitoringRules.DeliveryRx || row.IdDeliveryType == MonitoringRules.DeliveryTx)
                && row.IdFlow != null
                && flowIds.Contains(row.IdFlow.Value))
            || (row.IdDeliveryType == MonitoringRules.DeliveryPo
                && ((row.IdPlant != null && plants.Contains(row.IdPlant.Value))
                    || (row.IdActor != null && actors.Contains(row.IdActor.Value))
                    || (row.IdPlant != null && row.IdActor != null && pairs.Contains((row.IdPlant.Value * PairFactor) + row.IdActor.Value)))));
    }

    public static IQueryable<MonitoringFlow> Flows(MercurioDbContext database) =>
        from flow in database.MonFlussi
        where flow.Deleted == false
        join company in database.MonCompagnie on flow.IdCompany equals company.Id
        join plant in database.MonStabilimenti on flow.IdPlant equals plant.Id
        join actor in database.MonAttori on flow.IdActor equals actor.Id
        join document in database.MonTipiDocumento on flow.IdDocType equals document.Id
        select new MonitoringFlow(
            flow.Id,
            flow.Active == true,
            flow.IdDeliveryType,
            company.Id,
            company.Code,
            company.Description,
            plant.Id,
            plant.Code,
            plant.Description,
            actor.Id,
            actor.Code,
            actor.Description,
            document.Id,
            document.Description);

    public static IQueryable<MonitoringSample> Samples(
        MercurioDbContext database,
        MonitoringScope scope,
        MonitoringVisibility? visibility,
        DateTime since,
        DateTime until) =>
        from row in InScope(database, scope, visibility)
        where row.DateReception >= since && row.DateReception < until
        join host in HostRows(database) on row.Id equals host.Id into hosts
        from host in hosts.DefaultIfEmpty()
        select new MonitoringSample(
            row.DateReception!.Value,
            row.Status,
            row.EventType,
            (int?)host.Rows ?? 0,
            (int?)host.Rejected ?? 0);

    public static IQueryable<MonitoringTransmissionRow> Transmissions(
        MercurioDbContext database,
        MonitoringScope scope,
        MonitoringVisibility? visibility,
        MonitoringCriteria criteria)
    {
        var rows = Matching(InScope(database, scope, visibility), criteria)
            .OrderByDescending(row => row.DateReception)
            .ThenByDescending(row => row.Id)
            .AsQueryable();
        if (criteria.Limit is { } limit)
        {
            rows = rows.Take(limit);
        }

        return scope.View == MonitoringView.Po ? PoRows(database, rows) : FlowRows(database, rows);
    }

    private static IQueryable<MrcTrasmissione> InScope(
        MercurioDbContext database,
        MonitoringScope scope,
        MonitoringVisibility? visibility)
    {
        var visible = Visible(database, visibility);
        return scope.View == MonitoringView.Po ? PoInScope(database, visible, scope) : FlowsInScope(database, visible, scope);
    }

    private static IQueryable<MrcTrasmissione> PoInScope(
        MercurioDbContext database,
        IQueryable<MrcTrasmissione> visible,
        MonitoringScope scope)
    {
        var rows =
            from row in visible
            where row.IdDeliveryType == MonitoringRules.DeliveryPo
            join plant in database.MonStabilimenti on row.IdPlant equals (int?)plant.Id
            where plant.IdCompany == scope.CompanyId
            select row;
        if (scope.PlantId is { } plantId)
        {
            rows = rows.Where(row => row.IdPlant == plantId);
        }

        if (scope.ActorId is { } actorId)
        {
            rows = rows.Where(row => row.IdActor == actorId);
        }

        return rows;
    }

    private static IQueryable<MrcTrasmissione> FlowsInScope(
        MercurioDbContext database,
        IQueryable<MrcTrasmissione> visible,
        MonitoringScope scope)
    {
        var flows = database.MonFlussi.Where(flow => flow.Deleted == false && flow.IdCompany == scope.CompanyId);
        if (scope.ActiveOnly)
        {
            flows = flows.Where(flow => flow.Active == true);
        }

        if (scope.PlantId is { } plantId)
        {
            flows = flows.Where(flow => flow.IdPlant == plantId);
        }

        if (scope.ActorId is { } actorId)
        {
            flows = flows.Where(flow => flow.IdActor == actorId);
        }

        if (scope.DocTypeId is { } docTypeId)
        {
            flows = flows.Where(flow => flow.IdDocType == docTypeId);
        }

        return
            from row in visible
            where row.IdDeliveryType == MonitoringRules.DeliveryRx || row.IdDeliveryType == MonitoringRules.DeliveryTx
            join flow in flows on row.IdFlow equals (int?)flow.Id
            select row;
    }

    private static IQueryable<MrcTrasmissione> Matching(IQueryable<MrcTrasmissione> rows, MonitoringCriteria criteria)
    {
        if (criteria.From is { } since)
        {
            rows = rows.Where(row => row.DateReception >= since);
        }

        if (criteria.To is { } until)
        {
            rows = rows.Where(row => row.DateReception < until);
        }

        // Online la ricerca ignora le maiuscole; Oracle, se non glielo si dice, le distingue.
        if (criteria.DocKey is { } docKey)
        {
            rows = rows.Where(row => row.DocKey!.ToUpper().Contains(docKey.ToUpper()));
        }

        if (criteria.MasterInfo is { } masterInfo)
        {
            rows = rows.Where(row => row.DocInfoMaster!.ToUpper().Contains(masterInfo.ToUpper()));
        }

        return rows;
    }

    private static IQueryable<MonitoringTransmissionRow> FlowRows(MercurioDbContext database, IQueryable<MrcTrasmissione> rows) =>
        from row in rows
        join flow in database.MonFlussi on row.IdFlow equals (int?)flow.Id
        join company in database.MonCompagnie on flow.IdCompany equals company.Id
        join plant in database.MonStabilimenti on flow.IdPlant equals plant.Id
        join actor in database.MonAttori on flow.IdActor equals actor.Id
        join document in database.MonTipiDocumento on flow.IdDocType equals document.Id
        join delivery in database.TipiConsegna on row.IdDeliveryType equals (int?)delivery.Id into deliveries
        from delivery in deliveries.DefaultIfEmpty()
        join host in HostRows(database) on row.Id equals host.Id into hosts
        from host in hosts.DefaultIfEmpty()
        orderby row.DateReception descending, row.Id descending
        select new MonitoringTransmissionRow(
            row.Id,
            row.DateReception,
            row.DateProcess,
            row.DocKey,
            row.DocInfoMaster,
            delivery.Description,
            row.IdFlow,
            row.Status,
            row.EventType,
            (int?)host.Rows ?? 0,
            (int?)host.Rejected ?? 0,
            company.Code,
            company.Description,
            plant.Code,
            plant.Description,
            actor.Code,
            actor.Description,
            document.Description);

    private static IQueryable<MonitoringTransmissionRow> PoRows(MercurioDbContext database, IQueryable<MrcTrasmissione> rows) =>
        from row in rows
        join plant in database.MonStabilimenti on row.IdPlant equals (int?)plant.Id
        join company in database.MonCompagnie on plant.IdCompany equals (int?)company.Id
        join actor in database.MonAttori on row.IdActor equals (int?)actor.Id into actors
        from actor in actors.DefaultIfEmpty()
        join delivery in database.TipiConsegna on row.IdDeliveryType equals (int?)delivery.Id into deliveries
        from delivery in deliveries.DefaultIfEmpty()
        join host in HostRows(database) on row.Id equals host.Id into hosts
        from host in hosts.DefaultIfEmpty()
        orderby row.DateReception descending, row.Id descending
        select new MonitoringTransmissionRow(
            row.Id,
            row.DateReception,
            row.DateProcess,
            row.DocKey,
            row.DocInfoMaster,
            delivery.Description,
            row.IdFlow,
            row.Status,
            row.EventType,
            (int?)host.Rows ?? 0,
            (int?)host.Rejected ?? 0,
            company.Code,
            company.Description,
            plant.Code,
            plant.Description,
            actor.Code,
            actor.Description,
            null);

    // Una sola aggregazione per tutte le trasmissioni: due sottoquery per riga costano sei volte tanto.
    private static IQueryable<HostTotals> HostRows(MercurioDbContext database) =>
        from row in database.ScartiHost
        group row by row.IdTrans into rows
        select new HostTotals
        {
            Id = rows.Key,
            Rows = rows.Count(),
            Rejected = rows.Sum(row => row.Status == MonitoringRules.HostRowRejected ? 1 : 0),
        };

    private sealed class HostTotals
    {
        public long Id { get; init; }

        public int Rows { get; init; }

        public int Rejected { get; init; }
    }
}
