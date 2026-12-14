using System.Collections.Concurrent;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Registry;

namespace Dem.Api.Logs;

public sealed partial class ApplicationLogService(
    IWebHostEnvironment environment,
    IConfiguration configuration,
    ILogMailTransport mail,
    ILogger<ApplicationLogService> logger)
{
    public const string Application = "DEM_WEB_MANAGEMENT_CONSOLE";
    public const string Missing = "Log file not found";

    private const string LongRule = "---------------------------------------------";
    private const string ShortRule = "---------------------------------";
    private const string Stars = "*******************************************";

    private readonly Lock _gate = new();
    private readonly ConcurrentDictionary<string, byte> _sessions = new();
    private int _applicationStarted;

    public IReadOnlyList<string> List()
    {
        var root = Root();
        if (!Directory.Exists(root))
        {
            return [];
        }

        return Directory.EnumerateFiles(root, "FILE_LOG_*.txt")
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(IsLogName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    public Task<string> ReadAsync(string? name, CancellationToken cancellationToken) =>
        ReadFileAsync(Target(name), cancellationToken);

    public Task DeleteAsync(string? name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var target = RequireName(name);
        if (!TryPath(target, out var path) || !File.Exists(path))
        {
            throw new RegistryConstraintException("File assente.");
        }

        lock (_gate)
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public void ApplicationStarted()
    {
        if (Interlocked.Exchange(ref _applicationStarted, 1) == 1)
        {
            return;
        }

        Line("INIZIALIZZAZIONE ISTANZA LOG SYSTEM");
        Line($"APPLICATION STARTED [{Application}]");
        Line(Stars);
    }

    public void SessionStarted(string sessionId, string? userAgent, string? screen)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || !_sessions.TryAdd(sessionId, 0))
        {
            return;
        }

        Line(LongRule);
        Line($"*** REQUEST RECEIVED, SESSION STARTED [{Application}]");
        Line($"*** SESSION ID: {sessionId.Trim()}");
        Line(LongRule);
        Line($"*** Browser : {Browser(userAgent)}");
        Line("*** Cookies : Enabled");
        Line($"*** Screen : {Screen(screen)}");
        Line($"*** Platform: {Platform(userAgent)}");
        Line("*** Input : keyboard");
        Line(LongRule);
    }

    public void ApplicationEnded()
    {
        if (_sessions.IsEmpty && _applicationStarted == 0)
        {
            return;
        }

        foreach (var _ in _sessions)
        {
            Line("REQUEST RECEIVED, SESSION END");
            Line(ShortRule);
        }

        _sessions.Clear();
        Line("APPLICATION END");
        Line(Stars);
    }

    public async Task SendAsync(string? name, string? email, LogSmtp smtp, CancellationToken cancellationToken)
    {
        var address = email?.Trim() ?? "";
        if (!EmailPattern().IsMatch(address))
        {
            throw new RegistryValidationException(new Dictionary<string, string[]>
            {
                ["email"] = [address.Length == 0
                    ? "Campo obbligatorio"
                    : "Il campo deve essere un indirizzo e-mail nel formato \"nome@esempio.it\""],
            });
        }

        var file = RequireName(name);
        var text = await ReadFileAsync(file, cancellationToken).ConfigureAwait(false);
        if (text == Missing)
        {
            throw new RegistryConstraintException(Missing);
        }

        if (string.IsNullOrWhiteSpace(smtp.Sender) || string.IsNullOrWhiteSpace(smtp.Host))
        {
            throw new RegistryConstraintException("L'invio della mail non è configurato.");
        }

        try
        {
            await mail.SendAsync(
                smtp.Host.Trim(),
                25,
                smtp.Sender.Trim(),
                smtp.User?.Trim() ?? "",
                smtp.Password ?? "",
                address,
                file,
                text,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not RegistryConstraintException)
        {
            logger.LogWarning("Invio del log non riuscito ({Type}).", exception.GetType().Name);
            throw new RegistryConstraintException("L'invio della mail non è riuscito.");
        }
    }

    private void Line(string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss} --> {message}{Environment.NewLine}";
        lock (_gate)
        {
            var root = Root();
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, Today());
            using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(line);
        }
    }

    private async Task<string> ReadFileAsync(string name, CancellationToken cancellationToken)
    {
        if (!TryPath(name, out var path) || !File.Exists(path))
        {
            return Missing;
        }

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken).ConfigureAwait(false);
        return Decode(memory.ToArray());
    }

    private bool TryPath(string name, out string path)
    {
        path = "";
        if (!IsLogName(name))
        {
            return false;
        }

        var root = Path.GetFullPath(Root());
        var full = Path.GetFullPath(Path.Combine(root, name));
        var prefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        path = full;
        return true;
    }

    private string Root()
    {
        var configured = configuration["ApplicationLog:Directory"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        return Path.Combine(environment.ContentRootPath, "App_Data", "application-logs");
    }

    private static string Target(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        return trimmed.Length == 0 ? Today() : trimmed;
    }

    private static string RequireName(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            throw new RegistryValidationException(new Dictionary<string, string[]>
            {
                ["name"] = ["Selezionare un file di log."],
            });
        }

        return trimmed;
    }

    private static string Today()
    {
        var today = DateTime.Now;
        return $"FILE_LOG_{today.Day}_{today.Month}_{today.Year}.txt";
    }

    private static bool IsLogName(string name) => LogNamePattern().IsMatch(name);

    private static string Browser(string? userAgent)
    {
        var agent = userAgent ?? "";
        var edge = EdgePattern().Match(agent);
        if (edge.Success)
        {
            return "Edge ver. " + edge.Groups[1].Value;
        }

        var chrome = ChromePattern().Match(agent);
        if (chrome.Success)
        {
            return "Chrome ver. " + chrome.Groups[1].Value;
        }

        var firefox = FirefoxPattern().Match(agent);
        if (firefox.Success)
        {
            return "Firefox ver. " + firefox.Groups[1].Value;
        }

        return "Mozilla ver. 0.0";
    }

    private static string Platform(string? userAgent)
    {
        var agent = userAgent ?? "";
        if (agent.Contains("Windows NT", StringComparison.OrdinalIgnoreCase))
        {
            return "WinNT";
        }

        if (agent.Contains("Macintosh", StringComparison.OrdinalIgnoreCase))
        {
            return "MacPPC";
        }

        return "Unknown";
    }

    private static string Screen(string? screen)
    {
        var value = screen?.Trim() ?? "";
        return ScreenPattern().IsMatch(value) ? value : "640, 480";
    }

    private static string Decode(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    [GeneratedRegex(@"^FILE_LOG_[0-9]+_[0-9]+_[0-9]+\.txt$", RegexOptions.CultureInvariant)]
    private static partial Regex LogNamePattern();

    [GeneratedRegex(@"^([A-Za-z0-9_]+)([\-+.][A-Za-z0-9_]+)*@([A-Za-z0-9_][\-A-Za-z0-9_]*\.){1,5}([A-Za-z]){2,6}$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"Edg/(\d+\.\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex EdgePattern();

    [GeneratedRegex(@"Chrome/(\d+\.\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex ChromePattern();

    [GeneratedRegex(@"Firefox/(\d+\.\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex FirefoxPattern();

    [GeneratedRegex(@"^\d{2,5}, \d{2,5}$", RegexOptions.CultureInvariant)]
    private static partial Regex ScreenPattern();
}

public sealed record LogSmtp(string Host, string Sender, string User, string Password)
{
    public static LogSmtp From(IReadOnlyList<ConfigurationRow> rows)
    {
        string Value(string key) =>
            rows.FirstOrDefault(row => string.Equals(row.Key, key, StringComparison.Ordinal))?.Value?.Trim() ?? "";

        return new LogSmtp(Value("MSMTP"), Value("SENDER"), Value("MUSER"), Value("MPSW"));
    }
}

public interface ILogMailTransport
{
    Task SendAsync(
        string host,
        int port,
        string from,
        string user,
        string password,
        string to,
        string subject,
        string body,
        CancellationToken cancellationToken);
}

public sealed class SmtpLogMailTransport : ILogMailTransport
{
    public async Task SendAsync(
        string host,
        int port,
        string from,
        string user,
        string password,
        string to,
        string subject,
        string body,
        CancellationToken cancellationToken)
    {
#pragma warning disable SYSLIB0014
        using var message = new MailMessage(from, to, subject, body);
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = false,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (!string.IsNullOrWhiteSpace(user))
        {
            client.Credentials = new NetworkCredential(user, password);
        }

        await client.SendMailAsync(message, cancellationToken).ConfigureAwait(false);
#pragma warning restore SYSLIB0014
    }
}
