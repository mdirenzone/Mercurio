using Dem.Anagrafiche.Actors;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

public static class ActorEndpoints
{
    public static IEndpointRouteBuilder MapActorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/actors").WithTags("Attori").RequireConfiguration();

        group.MapGet("/", async (ActorService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Actors"),
                    "elenco attori", cancellationToken).ConfigureAwait(false))
            .WithName("ListActors")
            .WithSummary("Elenco attori.");

        group.MapGet("/{code}", async (string code, ActorService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        var actor = await service.FindAsync(code, cancellationToken).ConfigureAwait(false);
                        return actor is null
                            ? EndpointResults.NotFoundRegistry("Attore non trovato", "Nessun attore corrisponde al codice richiesto.")
                            : Results.Ok(actor);
                    },
                    loggerFactory.CreateLogger("Actors"),
                    "dettaglio attore", cancellationToken).ConfigureAwait(false))
            .WithName("GetActor")
            .WithSummary("Dettaglio di un attore.");

        group.MapPost("/", async (CreateActor command, ActorService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.CreateAsync(command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Actors"),
                    "creazione attore", cancellationToken).ConfigureAwait(false))
            .WithName("CreateActor")
            .WithSummary("Crea un attore legato a un'azienda.");

        group.MapPut("/{code}", async (string code, UpdateActor command, ActorService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.UpdateAsync(code, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Actors"),
                    "aggiornamento attore", cancellationToken).ConfigureAwait(false))
            .WithName("UpdateActor")
            .WithSummary("Modifica azienda, descrizione e stato. Il codice non cambia.");

        return app;
    }
}
