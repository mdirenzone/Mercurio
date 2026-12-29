using Dem.Anagrafiche.ActorPlants;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

public static class ActorPlantEndpoints
{
    public static IEndpointRouteBuilder MapActorPlantEndpoints(this IEndpointRouteBuilder app)
    {
        var index = app.MapGroup("/api/actor-plants").WithTags("Associazione attore-stabilimenti").RequireConfiguration();
        index.MapGet("/", async (ActorPlantService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("ActorPlants"),
                    "elenco associazioni attore stabilimenti", cancellationToken).ConfigureAwait(false))
            .WithName("ListActorPlants")
            .WithSummary("Attori con gli stabilimenti già legati.");

        var group = app.MapGroup("/api/actors/{code}/plants").WithTags("Associazione attore-stabilimenti").RequireConfiguration();

        group.MapGet("/", async (string code, ActorPlantService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.GetAsync(code, cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("ActorPlants"),
                    "lettura associazione attore stabilimenti", cancellationToken).ConfigureAwait(false))
            .WithName("GetActorPlants")
            .WithSummary("Stabilimenti associabili a un attore, con il segno su quelli già legati.");

        group.MapPut("/", async (string code, UpdateActorPlants command, ActorPlantService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.ReplaceAsync(code, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("ActorPlants"),
                    "salvataggio associazione attore stabilimenti", cancellationToken).ConfigureAwait(false))
            .WithName("ReplaceActorPlants")
            .WithSummary("Sostituisce l'insieme degli stabilimenti dell'attore, con un solo salvataggio.");

        return app;
    }
}
