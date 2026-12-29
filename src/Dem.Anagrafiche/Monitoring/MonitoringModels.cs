namespace Dem.Anagrafiche.Monitoring;

public enum MonitoringView
{
    /// <summary>Trasmissioni RX e TX: il perimetro viene dal flusso.</summary>
    Flows,

    /// <summary>Trasmissioni PO: non hanno flusso, il perimetro viene dalla riga.</summary>
    Po,
}

/// <summary>Chi sta leggendo. I ruoli si sommano; chi non ne ha non vede nulla.</summary>
public sealed record MonitoringReader(int UserId, bool Unrestricted, bool Operator, bool Customer);

/// <summary>Assegnazioni dell'utente, già tradotte negli ID del catalogo online.</summary>
public sealed record MonitoringGrants(
    IReadOnlySet<int> Plants,
    IReadOnlySet<int> Actors,
    IReadOnlySet<int> Flows,
    IReadOnlySet<(int PlantId, int ActorId)> Pairs);

/// <summary>Ciò che l'utente può leggere: i flussi per RX e TX, le assegnazioni per le PO, che non hanno flusso.</summary>
public sealed record MonitoringVisibility(IReadOnlyList<int> FlowIds, MonitoringGrants Grants);

/// <summary>Nodo selezionato nell'albero. L'azienda è sempre presente.</summary>
public sealed record MonitoringScope(
    MonitoringView View,
    int CompanyId,
    int? PlantId,
    int? ActorId,
    int? DocTypeId,
    bool ActiveOnly);

public sealed record MonitoringTreeFilter(
    MonitoringView View,
    bool ActiveOnly,
    bool TodayOnly,
    int? CompanyId,
    int? PlantId,
    int? ActorId);

/// <summary>Un flusso non cancellato del catalogo online, con le descrizioni che servono all'albero.</summary>
public sealed record MonitoringFlow(
    int Id,
    bool Active,
    int? DeliveryTypeId,
    int CompanyId,
    string CompanyCode,
    string CompanyDescription,
    int PlantId,
    string PlantCode,
    string PlantDescription,
    int ActorId,
    string ActorCode,
    string ActorDescription,
    int DocTypeId,
    string DocTypeDescription);

public sealed record MonitoringNode(
    string Id,
    string Type,
    string Text,
    int CompanyId,
    int? PlantId,
    int? ActorId,
    int? DocTypeId,
    int? FlowId,
    IReadOnlyList<MonitoringNode> Children);

public sealed record MonitoringOption(int Id, string Label);

public sealed record MonitoringTree(
    IReadOnlyList<MonitoringNode> Nodes,
    IReadOnlyList<MonitoringOption> Companies,
    IReadOnlyList<MonitoringOption> Plants,
    IReadOnlyList<MonitoringOption> Actors);

/// <summary>I soli campi che servono a contare e colorare le celle.</summary>
public sealed record MonitoringSample(
    DateTime ReceivedAt,
    int StatusCode,
    int? EventType,
    int HostRows,
    int HostRejected);

/// <param name="State">A vuota, P pending, O tutte OK, K nessuna OK, E miste.</param>
/// <param name="Excluded">Trasmissioni con codice 90: presenti nel dettaglio, assenti dal conteggio.</param>
public sealed record MonitoringCell(int Count, string State, int Excluded);

public sealed record MonitoringHour(int Hour, IReadOnlyList<MonitoringCell> Cells);

public sealed record MonitoringGrid(IReadOnlyList<DateOnly> Days, IReadOnlyList<MonitoringHour> Hours);

public sealed record MonitoringTransmissionRow(
    long Id,
    DateTime? ReceivedAt,
    DateTime? ProcessedAt,
    string? DocKey,
    string? MasterInfo,
    string? DeliveryType,
    int? FlowId,
    int StatusCode,
    int? EventType,
    int HostRows,
    int HostRejected,
    string? CompanyCode,
    string? CompanyDescription,
    string? PlantCode,
    string? PlantDescription,
    string? ActorCode,
    string? ActorDescription,
    string? DocTypeDescription);

public sealed record MonitoringTransmission(
    long Id,
    string Status,
    DateTime? ProcessedAt,
    string? DocKey,
    string? MasterInfo,
    string? DeliveryType,
    DateTime? ReceivedAt,
    int? FlowId,
    int EventType,
    string? EventTypeDescription,
    string Company,
    string Plant,
    string Actor,
    string? DocType);

/// <param name="Truncated">La ricerca ha più righe di quelle restituite.</param>
public sealed record MonitoringTransmissions(IReadOnlyList<MonitoringTransmission> Rows, bool Truncated);

public sealed record MonitoringFile(long Id, string? FlowData, string? FileName);

public sealed record MonitoringLogEvent(
    long Id,
    long TransmissionId,
    DateTime? Date,
    string? Type,
    string? Description,
    string? Source,
    string? SourceDetail,
    int UserId,
    int? SourceCode,
    int? ResultCode,
    int? ErrorCode,
    string? ErrorDescription,
    string? HostError);

public sealed record MonitoringDetail(
    long Id,
    string? FlowDescription,
    IReadOnlyList<MonitoringFile> Files,
    IReadOnlyList<MonitoringLogEvent> Events);

public sealed record MonitoringHostError(long Id, DateTime? Date, string? Text, string? Log);

public sealed record MonitoringStatus(DateTime? LastOk, bool Stale);

/// <summary>Quali trasmissioni leggere dentro il perimetro: una finestra di date oppure una ricerca, mai entrambe.</summary>
public sealed record MonitoringCriteria(DateTime? From, DateTime? To, string? DocKey, string? MasterInfo, int? Limit);

public sealed record MonitoringSearch(DateOnly? Day, int? Hour, string? DocKey, string? MasterInfo);
