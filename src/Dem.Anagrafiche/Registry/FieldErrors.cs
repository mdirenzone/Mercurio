namespace Dem.Anagrafiche.Registry;

public sealed class FieldErrors
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            messages = [];
            _errors[field] = messages;
        }

        messages.Add(message);
    }

    public string Require(string field, string? value, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(field, message);
            return "";
        }

        return value.Trim();
    }

    public string RequireMax(string field, string? value, int max, string requiredMessage, string tooLongMessage)
    {
        var normalized = Require(field, value, requiredMessage);
        if (normalized.Length > max)
        {
            Add(field, tooLongMessage);
        }

        return normalized;
    }

    public string? Optional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public string? OptionalMax(string field, string? value, int max, string tooLongMessage)
    {
        var normalized = Optional(value);
        if (normalized is not null && normalized.Length > max)
        {
            Add(field, tooLongMessage);
        }

        return normalized;
    }

    public void Fail(string field, string message)
    {
        Add(field, message);
        ThrowIfAny();
    }

    public void ThrowIfAny()
    {
        if (_errors.Count == 0)
        {
            return;
        }

        var errors = _errors.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToArray(),
            StringComparer.Ordinal);

        throw new RegistryValidationException(errors);
    }
}

public static class RegistryFields
{
    public const string Code = "code";
    public const string Description = "description";
    public const string CompanyCode = "companyCode";
    public const string MasterPlantCode = "masterPlantCode";
    public const string InboundPort = "inboundMail.port";
    public const string OutboundPort = "outboundMail.port";
    public const string PlantCodes = "plantCodes";
    public const string InboundAddress = "inboundMail.address";
    public const string InboundServer = "inboundMail.server";
    public const string InboundUser = "inboundMail.user";
    public const string InboundPassword = "inboundMail.password";
    public const string OutboundAddress = "outboundMail.address";
    public const string OutboundServer = "outboundMail.server";
    public const string OutboundUser = "outboundMail.user";
    public const string OutboundPassword = "outboundMail.password";
    public const string ConnectionParameters = "connectionParameters";
    public const string LocalQueuePath = "localQueuePath";
}

public static class RegistryLimits
{
    public const int CompanyCode = 50;
    public const int CompanyDescription = 50;
    public const int ActorCode = 10;
    public const int ActorDescription = 255;
    public const int PlantCode = 50;
    public const int PlantDescription = 255;
    public const int MailAddress = 100;
    public const int MailServer = 100;
    public const int MailUser = 25;
    public const int InboundPassword = 15;
    public const int OutboundPassword = 100;
    public const int Connection = 500;
    public const int QueuePath = 500;
    public const int DocumentCode = 50;
    public const int DocumentDescription = 255;
    public const int AuditUser = 60;
}
