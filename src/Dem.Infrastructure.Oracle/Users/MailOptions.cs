namespace Dem.Infrastructure.Oracle.Users;

public sealed class MailOptions
{
    public const string SectionName = "EmailCfg";

    public string? Sender { get; set; }

    public string? SmptServer { get; set; }

    public int SmtpPortNumber { get; set; } = 25;

    public bool UseSSL { get; set; }

    public string? User { get; set; }

    public string? Password { get; set; }
}
