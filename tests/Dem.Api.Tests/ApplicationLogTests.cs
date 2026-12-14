using Dem.Anagrafiche.Catalog;
using Dem.Api.Logs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dem.Api.Tests;

public sealed class ApplicationLogTests
{
    [Fact]
    public async Task Session_IsAppendedToTodaysFile_AndMailUsesThatFileWithConfigurationSmtp()
    {
        var root = Path.Combine(Path.GetTempPath(), "dem-log-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var transport = new RecordingTransport();
            var service = Create(root, transport);
            service.ApplicationStarted();
            const string agent = "Mozilla/5.0 (Windows NT 10.0) Chrome/147.0.0.0";
            service.SessionStarted("abc123sessionid", agent, "1920, 1080");
            service.SessionStarted("abc123sessionid", agent, "1920, 1080");

            var today = await service.ReadAsync(null, CancellationToken.None);
            Assert.Contains("INIZIALIZZAZIONE ISTANZA LOG SYSTEM", today, StringComparison.Ordinal);
            Assert.Contains("APPLICATION STARTED [DEM_WEB_MANAGEMENT_CONSOLE]", today, StringComparison.Ordinal);
            Assert.Contains("*** REQUEST RECEIVED, SESSION STARTED [DEM_WEB_MANAGEMENT_CONSOLE]", today, StringComparison.Ordinal);
            Assert.Contains("*** SESSION ID: abc123sessionid", today, StringComparison.Ordinal);
            Assert.Contains("*** Browser : Chrome ver. 147.0", today, StringComparison.Ordinal);
            Assert.Contains("*** Screen : 1920, 1080", today, StringComparison.Ordinal);
            Assert.Contains("*** Platform: WinNT", today, StringComparison.Ordinal);
            Assert.Equal(1, Count(today, "SESSION STARTED"));

            var viewed = "FILE_LOG_1_1_2020.txt";
            await File.WriteAllTextAsync(Path.Combine(root, viewed), "riga del file aperto");
            var smtp = LogSmtp.From(
            [
                new ConfigurationRow(22, "MSMTP", null, "mail.codetex.com", false),
                new ConfigurationRow(23, "SENDER", null, "concierge@codetex.com", false),
                new ConfigurationRow(24, "MUSER", null, "concierge@codetex.com", false),
                new ConfigurationRow(25, "MPSW", null, "secret", true),
            ]);

            await service.SendAsync(viewed, "mdirenzone@codetex.com", smtp, CancellationToken.None);

            var sent = Assert.Single(transport.Messages);
            Assert.Equal("mail.codetex.com", sent.Host);
            Assert.Equal(25, sent.Port);
            Assert.Equal("concierge@codetex.com", sent.From);
            Assert.Equal("concierge@codetex.com", sent.User);
            Assert.Equal("secret", sent.Password);
            Assert.Equal("mdirenzone@codetex.com", sent.To);
            Assert.Equal(viewed, sent.Subject);
            Assert.Equal("riga del file aperto", sent.Body);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Mail_WithoutSmtpKeys_DoesNotSend()
    {
        var root = Path.Combine(Path.GetTempPath(), "dem-log-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var transport = new RecordingTransport();
            var service = Create(root, transport);
            await File.WriteAllTextAsync(Path.Combine(root, "FILE_LOG_2_2_2020.txt"), "testo");

            var error = await Assert.ThrowsAsync<Dem.Anagrafiche.Registry.RegistryConstraintException>(() =>
                service.SendAsync("FILE_LOG_2_2_2020.txt", "mdirenzone@codetex.com", LogSmtp.From([]), CancellationToken.None));

            Assert.Equal("L'invio della mail non è configurato.", error.Message);
            Assert.Empty(transport.Messages);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static ApplicationLogService Create(string root, RecordingTransport transport)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ApplicationLog:Directory"] = root })
            .Build();
        return new ApplicationLogService(new Env(root), configuration, transport, NullLogger<ApplicationLogService>.Instance);
    }

    private static int Count(string text, string token)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(token, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += token.Length;
        }

        return count;
    }

    private sealed class RecordingTransport : ILogMailTransport
    {
        public List<Sent> Messages { get; } = [];

        public Task SendAsync(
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
            Messages.Add(new Sent(host, port, from, user, password, to, subject, body));
            return Task.CompletedTask;
        }
    }

    private sealed record Sent(string Host, int Port, string From, string User, string Password, string To, string Subject, string Body);

    private sealed class Env(string root) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";

        public string ApplicationName { get; set; } = "Dem.Api";

        public string ContentRootPath { get; set; } = root;

        public string WebRootPath { get; set; } = root;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
