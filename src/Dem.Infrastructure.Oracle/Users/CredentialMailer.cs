using System.Net;
using System.Net.Mail;
using Dem.Anagrafiche.Registry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dem.Infrastructure.Oracle.Users;

internal sealed class CredentialMailer(IOptions<MailOptions> options, ILogger<CredentialMailer> logger)
{
    public async Task SendAsync(string to, string userId, string? password, CancellationToken cancellationToken)
    {
        var mail = options.Value;
        if (string.IsNullOrWhiteSpace(mail.Sender) || string.IsNullOrWhiteSpace(mail.SmptServer))
        {
            throw new RegistryConstraintException("L'invio delle credenziali non è configurato.");
        }

        var body = string.IsNullOrEmpty(password)
            ? $"UserID: {userId}{Environment.NewLine}Password non impostata. Al primo accesso inserire solo lo UserID."
            : $"UserID: {userId}{Environment.NewLine}Password: {password}";

        try
        {
            using var message = new MailMessage(mail.Sender, to, "Credenziali di accesso Mercurio", body);
            using var client = CreateClient(mail);
            await client.SendMailAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Invio credenziali non riuscito ({Type}).", exception.GetType().Name);
            throw new RegistryConstraintException("Le credenziali non sono state inviate. Controlla la configurazione della posta e riprova.");
        }
    }

#pragma warning disable SYSLIB0014
    private static SmtpClient CreateClient(MailOptions mail)
    {
        var client = new SmtpClient(mail.SmptServer, mail.SmtpPortNumber > 0 ? mail.SmtpPortNumber : 25)
        {
            EnableSsl = mail.UseSSL,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (!string.IsNullOrWhiteSpace(mail.User))
        {
            client.Credentials = new NetworkCredential(mail.User, mail.Password ?? "");
        }

        return client;
    }
#pragma warning restore SYSLIB0014
}
