using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Plants;

public sealed class PlantService(IPlantProcedures procedures)
{
    public Task<IReadOnlyList<PlantListItem>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListAsync(cancellationToken);

    public Task<PlantDetail?> FindAsync(string code, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var normalized = errors.Require(RegistryFields.Code, code, "Il codice è obbligatorio.");
        errors.ThrowIfAny();
        return procedures.FindAsync(normalized, cancellationToken);
    }

    public Task<PlantConnectionProbe> TestConnectionAsync(string code, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var normalized = errors.Require(RegistryFields.Code, code, "Il codice è obbligatorio.");
        errors.ThrowIfAny();
        return procedures.TestConnectionAsync(normalized, cancellationToken);
    }

    public Task CreateAsync(CreatePlant command, CancellationToken cancellationToken)
    {
        var normalized = Normalize(
            command.CompanyCode,
            command.Code,
            command.MasterPlantCode,
            command.Description,
            command.InboundMail,
            command.OutboundMail,
            command.ConnectionParameters,
            command.LocalQueuePath);

        return procedures.CreateAsync(
            new CreatePlant(
                normalized.CompanyCode,
                normalized.Code,
                normalized.MasterPlantCode,
                normalized.Description,
                command.Active,
                normalized.InboundMail,
                normalized.OutboundMail,
                normalized.ConnectionParameters,
                normalized.LocalQueuePath),
            cancellationToken);
    }

    public Task UpdateAsync(string code, UpdatePlant command, CancellationToken cancellationToken)
    {
        var normalized = Normalize(
            command.CompanyCode,
            code,
            command.MasterPlantCode,
            command.Description,
            command.InboundMail,
            command.OutboundMail,
            command.ConnectionParameters,
            command.LocalQueuePath);

        return procedures.UpdateAsync(
            normalized.Code,
            new UpdatePlant(
                normalized.CompanyCode,
                normalized.MasterPlantCode,
                normalized.Description,
                command.Active,
                normalized.InboundMail,
                normalized.OutboundMail,
                normalized.ConnectionParameters,
                normalized.LocalQueuePath),
            cancellationToken);
    }

    private static NormalizedPlant Normalize(
        string? companyCode,
        string? code,
        string? masterPlantCode,
        string? description,
        MailboxInput? inboundMail,
        MailboxInput? outboundMail,
        string? connectionParameters,
        string? localQueuePath)
    {
        var errors = new FieldErrors();
        var normalizedCompany = errors.OptionalMax(
            RegistryFields.CompanyCode,
            companyCode,
            RegistryLimits.CompanyCode,
            "Il codice azienda può avere al massimo 50 caratteri.");
        var normalizedCode = errors.RequireMax(
            RegistryFields.Code,
            code,
            RegistryLimits.PlantCode,
            "Il codice è obbligatorio.",
            "Il codice può avere al massimo 50 caratteri.");
        var normalizedDescription = errors.RequireMax(
            RegistryFields.Description,
            description,
            RegistryLimits.PlantDescription,
            "La descrizione è obbligatoria.",
            "La descrizione può avere al massimo 255 caratteri.");
        var normalizedMaster = errors.OptionalMax(
            RegistryFields.MasterPlantCode,
            masterPlantCode,
            RegistryLimits.PlantCode,
            "Il codice dello stabilimento master può avere al massimo 50 caratteri.");

        var inbound = NormalizeMail(inboundMail, errors, inbound: true);
        var outbound = NormalizeMail(outboundMail, errors, inbound: false);
        var connection = errors.OptionalMax(
            RegistryFields.ConnectionParameters,
            connectionParameters,
            RegistryLimits.Connection,
            "I parametri di connessione possono avere al massimo 500 caratteri.");
        var queue = errors.OptionalMax(
            RegistryFields.LocalQueuePath,
            localQueuePath,
            RegistryLimits.QueuePath,
            "Il percorso della coda può avere al massimo 500 caratteri.");
        errors.ThrowIfAny();

        return new NormalizedPlant(
            normalizedCompany,
            normalizedCode,
            normalizedMaster,
            normalizedDescription,
            inbound,
            outbound,
            BlankSecret(connection),
            queue);
    }

    private static MailboxInput? NormalizeMail(MailboxInput? mail, FieldErrors errors, bool inbound)
    {
        if (mail is null)
        {
            return null;
        }

        var portField = inbound ? RegistryFields.InboundPort : RegistryFields.OutboundPort;
        var addressField = inbound ? RegistryFields.InboundAddress : RegistryFields.OutboundAddress;
        var serverField = inbound ? RegistryFields.InboundServer : RegistryFields.OutboundServer;
        var userField = inbound ? RegistryFields.InboundUser : RegistryFields.OutboundUser;
        var passwordField = inbound ? RegistryFields.InboundPassword : RegistryFields.OutboundPassword;
        var passwordMax = inbound ? RegistryLimits.InboundPassword : RegistryLimits.OutboundPassword;
        var direction = inbound ? "ricezione" : "invio";

        if (mail.Port is < 1 or > 65535)
        {
            errors.Add(portField, "La porta deve essere compresa tra 1 e 65535.");
        }

        var normalized = new MailboxInput(
            errors.OptionalMax(addressField, mail.Address, RegistryLimits.MailAddress, $"L'indirizzo di {direction} può avere al massimo 100 caratteri."),
            errors.OptionalMax(serverField, mail.Server, RegistryLimits.MailServer, $"Il server di {direction} può avere al massimo 100 caratteri."),
            mail.Port,
            errors.OptionalMax(userField, mail.User, RegistryLimits.MailUser, $"L'utente di {direction} può avere al massimo 25 caratteri."),
            errors.OptionalMax(passwordField, mail.Password, passwordMax, $"La password di {direction} può avere al massimo {passwordMax} caratteri."));

        if (normalized.Address is null
            && normalized.Server is null
            && normalized.Port is null
            && normalized.User is null
            && normalized.Password is null)
        {
            return null;
        }

        return normalized;
    }

    private static string? BlankSecret(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private sealed record NormalizedPlant(
        string? CompanyCode,
        string Code,
        string? MasterPlantCode,
        string Description,
        MailboxInput? InboundMail,
        MailboxInput? OutboundMail,
        string? ConnectionParameters,
        string? LocalQueuePath);
}
