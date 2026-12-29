using System.Globalization;
using Dem.Anagrafiche.Monitoring;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Registry;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Monitoring;

internal sealed class MonitoringProcedures(RegistryGateway gateway) : IMonitoringProcedures
{
    private const string SyncName = "MONITORAGGIO";

    public Task<DateTime?> LastSyncAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            (database, token) => database.Sincronizzazioni
                .Where(row => row.Name == SyncName)
                .Select(row => row.LastOk)
                .FirstOrDefaultAsync(token),
            cancellationToken);

    // Le assegnazioni usano gli ID del catalogo locale, che per alcune voci non sono quelli online: attori e flussi
    // si abbinano per GUID, gli stabilimenti, che non lo hanno, per ID e codice. Ciò che non si abbina non dà accesso.
    public Task<MonitoringGrants> ListGrantsAsync(int userId, CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            async (database, token) =>
            {
                var plantMap =
                    from local in database.Stabilimenti
                    join online in database.MonStabilimenti on local.Id equals online.Id
                    where local.Code.Trim() == online.Code.Trim()
                    select online.Id;
                var actorMap =
                    from local in database.Attori
                    join online in database.MonAttori on (Guid?)local.ActGuid equals online.Guid
                    select new { LocalId = local.Id, OnlineId = online.Id };

                var plants = await (
                    from link in database.UtentiStabilimenti
                    where link.IdUser == userId && link.Deleted != true && link.Active != false
                    join plant in plantMap on link.IdPlant equals plant
                    select plant).ToListAsync(token).ConfigureAwait(false);
                var actors = await (
                    from link in database.UtentiAttori
                    where link.IdUser == userId && link.Deleted != true && link.Active != false
                    join actor in actorMap on link.IdActor equals actor.LocalId
                    select actor.OnlineId).ToListAsync(token).ConfigureAwait(false);
                var flows = await (
                    from link in database.UtentiFlussi
                    where link.IdUser == userId && link.Deleted != true && link.Active != false
                    join local in database.Flussi on link.IdFlow equals local.Id
                    join online in database.MonFlussi on local.Guid equals online.Guid
                    select online.Id).ToListAsync(token).ConfigureAwait(false);
                var pairs = await (
                    from link in database.UtentiStabilimentiAttori
                    where link.IdUser == userId && link.Deleted != true && link.Active != false
                    join plant in plantMap on link.IdPlant equals plant
                    join actor in actorMap on link.IdActor equals actor.LocalId
                    select new { PlantId = plant, ActorId = actor.OnlineId }).ToListAsync(token).ConfigureAwait(false);

                return new MonitoringGrants(
                    plants.ToHashSet(),
                    actors.ToHashSet(),
                    flows.ToHashSet(),
                    pairs.Select(pair => (pair.PlantId, pair.ActorId)).ToHashSet());
            },
            cancellationToken);

    public Task<IReadOnlyList<MonitoringFlow>> ListFlowsAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            async (database, token) => (IReadOnlyList<MonitoringFlow>)await MonitoringQueries.Flows(database).ToListAsync(token).ConfigureAwait(false),
            cancellationToken);

    public Task<IReadOnlySet<int>> ListFlowsReceivedAsync(DateTime from, DateTime to, CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            async (database, token) =>
            {
                var ids = await database.Trasmissioni
                    .Where(row => row.DateReception >= from && row.DateReception < to && row.IdFlow != null)
                    .Select(row => row.IdFlow!.Value)
                    .Distinct()
                    .ToListAsync(token)
                    .ConfigureAwait(false);
                return (IReadOnlySet<int>)ids.ToHashSet();
            },
            cancellationToken);

    public Task<IReadOnlyList<MonitoringSample>> ListSamplesAsync(
        MonitoringScope scope,
        MonitoringVisibility? visibility,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            async (database, token) => (IReadOnlyList<MonitoringSample>)await MonitoringQueries.Samples(database, scope, visibility, from, to).ToListAsync(token).ConfigureAwait(false),
            cancellationToken);

    public Task<IReadOnlyList<MonitoringTransmissionRow>> ListTransmissionsAsync(
        MonitoringScope scope,
        MonitoringVisibility? visibility,
        MonitoringCriteria criteria,
        CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            async (database, token) => (IReadOnlyList<MonitoringTransmissionRow>)await MonitoringQueries.Transmissions(database, scope, visibility, criteria).ToListAsync(token).ConfigureAwait(false),
            cancellationToken);

    public Task<IReadOnlyDictionary<int, string>> ListStatusCodesAsync(CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            async (database, token) =>
            {
                var rows = await database.CodiciStatoTrasmissione
                    .OrderBy(row => row.Id)
                    .Select(row => new { row.StatusCode, row.Description })
                    .ToListAsync(token)
                    .ConfigureAwait(false);
                var codes = new Dictionary<int, string>();
                foreach (var row in rows)
                {
                    // Il codice è testo anche in origine: TRS_STATUS corrisponde a questo, non a CDST_ID.
                    if (int.TryParse(row.StatusCode, NumberStyles.Integer, CultureInfo.InvariantCulture, out var code))
                    {
                        codes.TryAdd(code, row.Description);
                    }
                }

                return (IReadOnlyDictionary<int, string>)codes;
            },
            cancellationToken);

    public Task<MonitoringDetail?> FindDetailAsync(long id, MonitoringVisibility? visibility, CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            async (database, token) =>
            {
                var header = await (
                    from transmission in MonitoringQueries.Visible(database, visibility)
                    where transmission.Id == id
                    join flow in database.MonFlussi on transmission.IdFlow equals (int?)flow.Id into flows
                    from flow in flows.DefaultIfEmpty()
                    select new { transmission.ErrorTypeHost, FlowDescription = flow.Description })
                    .FirstOrDefaultAsync(token)
                    .ConfigureAwait(false);
                if (header is null)
                {
                    return null;
                }

                var files = await (
                    from file in database.DatiTrasmissione
                    where file.IdTrans == id
                    join data in database.MonDatiFlusso on file.IdFlowData equals (int?)data.Id into datas
                    from data in datas.DefaultIfEmpty()
                    orderby file.Id
                    select new MonitoringFile(file.Id, data.Description, file.FileName))
                    .ToListAsync(token)
                    .ConfigureAwait(false);

                // Per ID, non per data: online due eventi vicini possono avere l'ora invertita.
                var events = await (
                    from row in database.LogEventi
                    where row.IdRef == id
                    join type in database.TipiEvento on row.EventType equals type.Code into types
                    from type in types.DefaultIfEmpty()
                    join source in database.SorgentiEvento on row.EventSource equals (int?)source.Code into sources
                    from source in sources.DefaultIfEmpty()
                    join error in database.CodiciErrore on row.ErrorCode equals (int?)error.Code into errors
                    from error in errors.DefaultIfEmpty()
                    orderby row.Id descending
                    select new MonitoringLogEvent(
                        row.Id,
                        row.IdRef,
                        row.EventDate,
                        type.Description,
                        row.EventDescription,
                        source.Description,
                        row.EventSourceDetail,
                        row.IdUser,
                        row.EventSource,
                        row.EventResultCode,
                        row.ErrorCode,
                        error.Description,
                        header.ErrorTypeHost))
                    .ToListAsync(token)
                    .ConfigureAwait(false);

                return (MonitoringDetail?)new MonitoringDetail(id, header.FlowDescription, files, events);
            },
            cancellationToken);

    public Task<IReadOnlyList<MonitoringHostError>?> ListHostErrorsAsync(long id, MonitoringVisibility? visibility, CancellationToken cancellationToken) =>
        gateway.ReadAsync(
            async (database, token) =>
            {
                if (await MonitoringQueries.Visible(database, visibility).CountAsync(row => row.Id == id, token).ConfigureAwait(false) == 0)
                {
                    return null;
                }

                return (IReadOnlyList<MonitoringHostError>?)await database.ScartiHost
                    .Where(row => row.IdTrans == id && row.Status == MonitoringRules.HostRowRejected)
                    .OrderBy(row => row.IdRow)
                    .Select(row => new MonitoringHostError(row.IdRow, row.DateIns, row.Text, row.Log))
                    .ToListAsync(token)
                    .ConfigureAwait(false);
            },
            cancellationToken);
}
