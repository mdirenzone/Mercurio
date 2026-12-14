namespace Dem.Anagrafiche.Plants;

/// <summary>
/// Dati di posta visibili. La password non entra in questo modello.
/// </summary>
public sealed record Mailbox(string? Address, string? Server, int? Port, string? User);

/// <summary>
/// Dati di posta in scrittura. La password null o vuota non va sovrascritta dalla procedura.
/// </summary>
public sealed record MailboxInput(string? Address, string? Server, int? Port, string? User, string? Password);

/// <summary>
/// Riga di elenco. Non contiene password né stringa di connessione.
/// </summary>
public sealed record PlantListItem(
    string CompanyCode,
    string Code,
    string? MasterPlantCode,
    string Description,
    bool Active,
    Mailbox? InboundMail,
    Mailbox? OutboundMail,
    bool HasInboundPassword,
    bool HasOutboundPassword,
    bool HasConnection,
    string? LocalQueuePath);

/// <summary>
/// Scheda di modifica. Il percorso coda si può rivedere; password e connessione no.
/// </summary>
public sealed record PlantDetail(
    string CompanyCode,
    string Code,
    string? MasterPlantCode,
    string Description,
    bool Active,
    Mailbox? InboundMail,
    Mailbox? OutboundMail,
    bool HasInboundPassword,
    bool HasOutboundPassword,
    bool HasConnection,
    string? LocalQueuePath);

public sealed record CreatePlant(
    string? CompanyCode,
    string Code,
    string? MasterPlantCode,
    string Description,
    bool Active,
    MailboxInput? InboundMail,
    MailboxInput? OutboundMail,
    string? ConnectionParameters,
    string? LocalQueuePath);

public sealed record PlantConnectionProbe(bool Reachable, string Message);

public sealed record UpdatePlant(
    string? CompanyCode,
    string? MasterPlantCode,
    string Description,
    bool Active,
    MailboxInput? InboundMail,
    MailboxInput? OutboundMail,
    string? ConnectionParameters,
    string? LocalQueuePath);
