using Dem.Anagrafiche.Plants;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

public static class PlantEndpoints
{
    public static IEndpointRouteBuilder MapPlantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/plants").WithTags("Stabilimenti").RequireConfiguration();

        group.MapGet("/", async (PlantService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Plants"),
                    "elenco stabilimenti", cancellationToken).ConfigureAwait(false))
            .WithName("ListPlants")
            .WithSummary("Elenco stabilimenti, senza password né stringa di connessione.");

        group.MapGet("/{code}", async (string code, PlantService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        var plant = await service.FindAsync(code, cancellationToken).ConfigureAwait(false);
                        return plant is null
                            ? EndpointResults.NotFoundRegistry("Stabilimento non trovato", "Nessuno stabilimento corrisponde al codice richiesto.")
                            : Results.Ok(plant);
                    },
                    loggerFactory.CreateLogger("Plants"),
                    "dettaglio stabilimento", cancellationToken).ConfigureAwait(false))
            .WithName("GetPlant")
            .WithSummary("Scheda stabilimento. Password e connessione non tornano al browser.");

        group.MapPost("/{code}/connection-test", async (string code, PlantService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.TestConnectionAsync(code, cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Plants"),
                    "prova connessione stabilimento", cancellationToken).ConfigureAwait(false))
            .WithName("TestPlantConnection")
            .WithSummary("Prova la connessione Oracle già salvata, senza restituirla.");

        group.MapPost("/", async (CreatePlant command, PlantService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.CreateAsync(command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Plants"),
                    "creazione stabilimento", cancellationToken).ConfigureAwait(false))
            .WithName("CreatePlant")
            .WithSummary("Crea uno stabilimento.");

        group.MapPut("/{code}", async (string code, UpdatePlant command, PlantService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.UpdateAsync(code, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Plants"),
                    "aggiornamento stabilimento", cancellationToken).ConfigureAwait(false))
            .WithName("UpdatePlant")
            .WithSummary("Modifica lo stabilimento. Password e connessione vuote non sovrascrivono.");

        return app;
    }
}
