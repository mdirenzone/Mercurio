namespace Dem.Anagrafiche.Monitoring;

/// <summary>Letture della copia locale del monitoraggio. Non esistono scritture.</summary>
public interface IMonitoringProcedures
{
    Task<DateTime?> LastSyncAsync(CancellationToken cancellationToken);

    Task<MonitoringGrants> ListGrantsAsync(int userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MonitoringFlow>> ListFlowsAsync(CancellationToken cancellationToken);

    Task<IReadOnlySet<int>> ListFlowsReceivedAsync(DateTime from, DateTime to, CancellationToken cancellationToken);

    /// <param name="visibility">Null solo per chi non ha limiti. Vale lo stesso per i metodi che seguono.</param>
    Task<IReadOnlyList<MonitoringSample>> ListSamplesAsync(
        MonitoringScope scope,
        MonitoringVisibility? visibility,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MonitoringTransmissionRow>> ListTransmissionsAsync(
        MonitoringScope scope,
        MonitoringVisibility? visibility,
        MonitoringCriteria criteria,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<int, string>> ListStatusCodesAsync(CancellationToken cancellationToken);

    Task<MonitoringDetail?> FindDetailAsync(long id, MonitoringVisibility? visibility, CancellationToken cancellationToken);

    Task<IReadOnlyList<MonitoringHostError>?> ListHostErrorsAsync(long id, MonitoringVisibility? visibility, CancellationToken cancellationToken);
}
