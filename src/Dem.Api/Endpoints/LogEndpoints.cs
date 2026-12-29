using Dem.Anagrafiche.Catalog;
using Dem.Api.Auth;
using Dem.Api.Logs;

namespace Dem.Api.Endpoints;

public static class LogEndpoints
{
    public static IEndpointRouteBuilder MapLogEndpoints(this IEndpointRouteBuilder app)
    {
        var logs = app.MapGroup("/api/logs").WithTags("Log").RequireConfiguration();
        logs.MapGet("/", (ApplicationLogService service) => Results.Ok(service.List()));
        logs.MapGet("/content", async (string? name, ApplicationLogService service, CancellationToken cancellationToken) =>
            Results.Ok(new { text = await service.ReadAsync(name, cancellationToken).ConfigureAwait(false) }));
        logs.MapDelete("/", async (string? name, ApplicationLogService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(
                async () =>
                {
                    await service.DeleteAsync(name, cancellationToken).ConfigureAwait(false);
                    return Results.NoContent();
                },
                loggerFactory.CreateLogger("Logs"),
                "eliminazione log",
                cancellationToken).ConfigureAwait(false));
        logs.MapPost("/mail", async (SendLogMail command, ApplicationLogService service, ConfigurationService configurations, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(
                async () =>
                {
                    var rows = await configurations.ListAsync(cancellationToken).ConfigureAwait(false);
                    await service.SendAsync(command.Name, command.Email, LogSmtp.From(rows), cancellationToken).ConfigureAwait(false);
                    return Results.NoContent();
                },
                loggerFactory.CreateLogger("Logs"),
                "invio log",
                cancellationToken).ConfigureAwait(false));
        return app;
    }
}

public sealed record SendLogMail(string? Email, string? Name);
