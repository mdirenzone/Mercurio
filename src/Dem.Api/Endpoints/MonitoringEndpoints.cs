using System.Security.Claims;
using Dem.Anagrafiche.Monitoring;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

/// <summary>
/// Data flows monitoring, in sola consultazione. Rework, Upload, Send e Unlock non esistono qui: i servizi RX/TX
/// leggono il SQL Server, quindi una scrittura su Oracle non verrebbe mai elaborata.
/// </summary>
public static class MonitoringEndpoints
{
    public static IEndpointRouteBuilder MapMonitoringEndpoints(this IEndpointRouteBuilder app)
    {
        // Il controllo del ruolo sta sul gruppo: vale per ogni endpoint, compresi quelli per ID.
        var group = app.MapGroup("/api/monitoring")
            .WithTags("Monitoring")
            .RequireAuthorization(policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context => FlowAccess.CanReadMonitoring(context.User)));

        group.MapGet("/status", (MonitoringService service, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            Run(loggers, "stato della copia", async () => Results.Ok(await service.StatusAsync(cancellationToken).ConfigureAwait(false)), cancellationToken));

        group.MapGet("/tree", (
                bool? activeOnly,
                bool? todayOnly,
                int? companyId,
                int? plantId,
                int? actorId,
                string? view,
                ClaimsPrincipal user,
                MonitoringService service,
                ILoggerFactory loggers,
                CancellationToken cancellationToken) =>
            Run(
                loggers,
                "albero del monitoraggio",
                async () => Results.Ok(await service
                    .TreeAsync(FlowAccess.MonitoringReader(user), new MonitoringTreeFilter(View(view), activeOnly ?? true, todayOnly ?? false, companyId, plantId, actorId), cancellationToken)
                    .ConfigureAwait(false)),
                cancellationToken));

        group.MapGet("/grid", (
                [AsParameters] ScopeQuery scope,
                DateOnly? lastDay,
                ClaimsPrincipal user,
                MonitoringService service,
                ILoggerFactory loggers,
                CancellationToken cancellationToken) =>
            Run(
                loggers,
                "griglia Monitor",
                async () => Results.Ok(await service.GridAsync(FlowAccess.MonitoringReader(user), scope.ToScope(), lastDay, cancellationToken).ConfigureAwait(false)),
                cancellationToken));

        group.MapGet("/transmissions", (
                [AsParameters] ScopeQuery scope,
                DateOnly? day,
                int? hour,
                string? docKey,
                string? masterInfo,
                ClaimsPrincipal user,
                MonitoringService service,
                ILoggerFactory loggers,
                CancellationToken cancellationToken) =>
            Run(
                loggers,
                "elenco trasmissioni",
                async () => Results.Ok(await service
                    .TransmissionsAsync(FlowAccess.MonitoringReader(user), scope.ToScope(), new MonitoringSearch(day, hour, docKey, masterInfo), cancellationToken)
                    .ConfigureAwait(false)),
                cancellationToken));

        group.MapGet("/transmissions/{id:long}", (long id, ClaimsPrincipal user, MonitoringService service, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            Run(loggers, "dettaglio trasmissione", async () => Results.Ok(await service.DetailAsync(FlowAccess.MonitoringReader(user), id, cancellationToken).ConfigureAwait(false)), cancellationToken));

        group.MapGet("/transmissions/{id:long}/host-errors", (long id, ClaimsPrincipal user, MonitoringService service, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            Run(loggers, "errori host", async () => Results.Ok(await service.HostErrorsAsync(FlowAccess.MonitoringReader(user), id, cancellationToken).ConfigureAwait(false)), cancellationToken));

        return app;
    }

    private static Task<IResult> Run(ILoggerFactory loggers, string operation, Func<Task<IResult>> action, CancellationToken cancellationToken) =>
        EndpointResults.Run(action, loggers.CreateLogger("Monitoring"), operation, cancellationToken);

    private static MonitoringView View(string? value) =>
        string.Equals(value, "po", StringComparison.OrdinalIgnoreCase) ? MonitoringView.Po : MonitoringView.Flows;

    private sealed record ScopeQuery(int? CompanyId, int? PlantId, int? ActorId, int? DocTypeId, bool? ActiveOnly, string? View)
    {
        public MonitoringScope ToScope() =>
            new(MonitoringEndpoints.View(View), CompanyId ?? 0, PlantId, ActorId, DocTypeId, ActiveOnly ?? true);
    }
}
