using Dem.Infrastructure.Oracle;

namespace Dem.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", async (OracleHealthProbe probe, CancellationToken cancellationToken) =>
            {
                var oracle = await probe.CheckAsync(cancellationToken).ConfigureAwait(false);
                var oracleLabel = oracle switch
                {
                    OracleHealthStatus.NotConfigured => "non configurato",
                    OracleHealthStatus.Reachable => "raggiungibile",
                    _ => "non raggiungibile",
                };

                return Results.Ok(new HealthResponse(
                    oracle == OracleHealthStatus.Unreachable ? "degraded" : "ok",
                    oracleLabel));
            })
            .WithName("GetHealth")
            .WithTags("Sistema")
            .WithSummary("Stato dell'API e della connessione Oracle, senza credenziali.")
            .AllowAnonymous();

        return app;
    }

    private sealed record HealthResponse(string Status, string Oracle);
}
