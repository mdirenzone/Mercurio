using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Users;
using Dem.Api.Auth;
using Dem.Api.Logs;
using Dem.Api.Options;

namespace Dem.Api.Endpoints;

public static class OptionsEndpoints
{
    public static IEndpointRouteBuilder MapOptionsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/options/status", (ConsoleOptionsService service) => Results.Ok(service.Status()))
            .WithTags("Options")
            .AllowAnonymous();

        var group = app.MapGroup("/api/options").WithTags("Options").RequireConfiguration();
        group.MapGet("/", (ConsoleOptionsService service) => Results.Ok(service.Get()));
        group.MapPut("/", async (SaveConsoleOptions command, ConsoleOptionsService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(
                () =>
                {
                    service.Save(command);
                    return Task.FromResult(Results.NoContent());
                },
                loggerFactory.CreateLogger("Options"),
                "salvataggio opzioni",
                cancellationToken).ConfigureAwait(false));
        group.MapPost("/test-mail", async (SendTestMail command, ConsoleOptionsService service, ConfigurationService configurations, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(
                async () =>
                {
                    var rows = await configurations.ListAsync(cancellationToken).ConfigureAwait(false);
                    await service.SendTestMailAsync(command.To, LogSmtp.From(rows), cancellationToken).ConfigureAwait(false);
                    return Results.NoContent();
                },
                loggerFactory.CreateLogger("Options"),
                "mail di test",
                cancellationToken).ConfigureAwait(false));
        group.MapPost("/users", async (CreateConsoleUser command, UserService users, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(
                async () =>
                {
                    await users.CreateFromConsoleAsync(command.Username, command.Password, cancellationToken).ConfigureAwait(false);
                    return Results.NoContent();
                },
                loggerFactory.CreateLogger("Options"),
                "nuovo utente da opzioni",
                cancellationToken).ConfigureAwait(false))
            .RequireUserManagement();
        return app;
    }
}

public sealed record CreateConsoleUser(string? Username, string? Password);
