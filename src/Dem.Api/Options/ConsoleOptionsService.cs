using System.Net;
using System.Net.Mail;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Dem.Anagrafiche.Registry;
using Dem.Api.Logs;
using Dem.Infrastructure.Oracle.Users;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Dem.Api.Options;

public sealed partial class ConsoleOptionsService(
    IWebHostEnvironment environment,
    IConfiguration configuration,
    IOptions<MailOptions> mail,
    ILogger<ConsoleOptionsService> logger)
{
    public const string DefaultTitle = "DEM Management Console";
    public const string DefaultMaintenanceMessage = "The restart is scheduled for 12/12/2012 at 10pm";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly Lock _gate = new();

    public ConsoleStatus Status()
    {
        var stored = Read();
        if (stored is null)
        {
            return new ConsoleStatus(false, null, false, DefaultMaintenanceMessage, AllowRealExecution());
        }

        return new ConsoleStatus(true, stored.AppTitle, stored.Maintenance, stored.MaintenanceMessage, AllowRealExecution());
    }

    public ConsoleOptionsModel Get()
    {
        var stored = Read();
        if (stored is null)
        {
            return new ConsoleOptionsModel(
                DefaultTitle,
                configuration["ApplicationLog:Directory"] ?? "",
                "",
                "",
                false,
                DefaultMaintenanceMessage,
                0,
                "");
        }

        return stored.ToModel();
    }

    public void Save(SaveConsoleOptions command)
    {
        if (command.TaskRepeatSeconds is null)
        {
            throw new RegistryValidationException(new Dictionary<string, string[]>
            {
                ["taskRepeatSeconds"] = ["Campo obbligatorio"],
            });
        }

        var seconds = decimal.Round(command.TaskRepeatSeconds.Value, 2, MidpointRounding.AwayFromZero);
        if (seconds < 0)
        {
            throw new RegistryValidationException(new Dictionary<string, string[]>
            {
                ["taskRepeatSeconds"] = ["Il valore minimo è 0."],
            });
        }
        var model = new ConsoleOptionsModel(
            command.AppTitle?.Trim() ?? "",
            command.LogFolder?.Trim() ?? "",
            command.DocumentsFolder?.Trim() ?? "",
            command.AttachmentsFolder?.Trim() ?? "",
            command.Maintenance,
            command.MaintenanceMessage?.Trim() ?? "",
            seconds,
            command.TestMailTo?.Trim() ?? "");

        var file = new Stored
        {
            AppTitle = model.AppTitle,
            LogFolder = model.LogFolder,
            DocumentsFolder = model.DocumentsFolder,
            AttachmentsFolder = model.AttachmentsFolder,
            Maintenance = model.Maintenance,
            MaintenanceMessage = model.MaintenanceMessage,
            TaskRepeatSeconds = model.TaskRepeatSeconds,
            TestMailTo = model.TestMailTo,
            Saved = true,
            ApplicationLog = new LogSection { Directory = model.LogFolder },
        };

        var path = FilePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var json = JsonSerializer.Serialize(file, Json);
        var temporary = path + ".tmp";
        lock (_gate)
        {
            File.WriteAllText(temporary, json);
            File.Move(temporary, path, overwrite: true);
        }
    }

    public async Task SendTestMailAsync(string? to, LogSmtp smtp, CancellationToken cancellationToken)
    {
        var address = to?.Trim() ?? "";
        if (!EmailPattern().IsMatch(address))
        {
            throw new RegistryValidationException(new Dictionary<string, string[]>
            {
                ["testMailTo"] = [address.Length == 0
                    ? "Campo obbligatorio"
                    : "Il campo deve essere un indirizzo e-mail nel formato \"nome@esempio.it\""],
            });
        }

        var options = mail.Value;
        var sender = First(options.Sender, smtp.Sender);
        var host = First(options.SmptServer, smtp.Host);
        var user = First(options.User, smtp.User);
        var password = string.IsNullOrWhiteSpace(options.User) ? smtp.Password ?? "" : options.Password ?? "";
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(host))
        {
            throw new RegistryConstraintException("L'invio della mail non è configurato.");
        }

        try
        {
            using var message = new MailMessage(sender, address, "Mail di test", "Messaggio di prova inviato da Options.");
            using var client = CreateClient(host, options.SmtpPortNumber, options.UseSSL, user, password);
            await client.SendMailAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not RegistryConstraintException)
        {
            logger.LogWarning("Invio della mail di test non riuscito ({Type}).", exception.GetType().Name);
            throw new RegistryConstraintException("L'invio della mail non è riuscito.");
        }
    }

    private static string First(string? preferred, string? fallback) =>
        string.IsNullOrWhiteSpace(preferred) ? fallback?.Trim() ?? "" : preferred.Trim();

    private Stored? Read()
    {
        var path = FilePath();
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            lock (_gate)
            {
                var json = File.ReadAllText(path);
                var stored = JsonSerializer.Deserialize<Stored>(json, Json);
                return stored is { Saved: true } ? stored : null;
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            logger.LogWarning("Lettura delle opzioni non riuscita ({Type}).", exception.GetType().Name);
            return null;
        }
    }

    private bool AllowRealExecution() =>
        configuration.GetValue("Console:AllowRealExecution", false);

    private string FilePath() =>
        Path.Combine(environment.ContentRootPath, "App_Data", "console-options.json");

#pragma warning disable SYSLIB0014
    private static SmtpClient CreateClient(string host, int port, bool useSsl, string user, string password)
    {
        var client = new SmtpClient(host, port > 0 ? port : 25)
        {
            EnableSsl = useSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (!string.IsNullOrWhiteSpace(user))
        {
            client.Credentials = new NetworkCredential(user, password);
        }

        return client;
    }
#pragma warning restore SYSLIB0014

    [GeneratedRegex(@"^(\w+)([\-+.][\w]+)*@(\w[\-\w]*\.){1,5}([A-Za-z]){2,6}$")]
    private static partial Regex EmailPattern();

    private sealed class Stored
    {
        public string AppTitle { get; set; } = "";

        public string LogFolder { get; set; } = "";

        public string DocumentsFolder { get; set; } = "";

        public string AttachmentsFolder { get; set; } = "";

        public bool Maintenance { get; set; }

        public string MaintenanceMessage { get; set; } = "";

        public decimal TaskRepeatSeconds { get; set; }

        public string TestMailTo { get; set; } = "";

        public bool Saved { get; set; }

        public LogSection ApplicationLog { get; set; } = new();

        public ConsoleOptionsModel ToModel() =>
            new(AppTitle, LogFolder, DocumentsFolder, AttachmentsFolder, Maintenance, MaintenanceMessage, TaskRepeatSeconds, TestMailTo);
    }

    private sealed class LogSection
    {
        public string Directory { get; set; } = "";
    }
}

public sealed record ConsoleStatus(bool Saved, string? AppTitle, bool Maintenance, string MaintenanceMessage, bool AllowRealExecution);

public sealed record ConsoleOptionsModel(
    string AppTitle,
    string LogFolder,
    string DocumentsFolder,
    string AttachmentsFolder,
    bool Maintenance,
    string MaintenanceMessage,
    decimal TaskRepeatSeconds,
    string TestMailTo);

public sealed record SaveConsoleOptions(
    string? AppTitle,
    string? LogFolder,
    string? DocumentsFolder,
    string? AttachmentsFolder,
    bool Maintenance,
    string? MaintenanceMessage,
    decimal? TaskRepeatSeconds,
    string? TestMailTo);

public sealed record SendTestMail(string? To);
