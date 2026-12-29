using Dem.Anagrafiche.Users;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var rules = app.MapGroup("/api/rules").WithTags("Regole").RequireUserManagement();
        rules.MapGet("/", async (UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.ListRulesAsync(cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Users"),
                    "elenco regole", cancellationToken).ConfigureAwait(false))
            .WithName("ListRules")
            .WithSummary("Le quattro regole assegnabili.");

        var group = app.MapGroup("/api/users").WithTags("Utenti").RequireUserManagement();

        group.MapGet("/", async (UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Users"),
                    "elenco utenti", cancellationToken).ConfigureAwait(false))
            .WithName("ListUsers")
            .WithSummary("Elenco utenti, senza password.");

        group.MapGet("/{id:int}", async (int id, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        var user = await service.FindAsync(id, cancellationToken).ConfigureAwait(false);
                        return user is null
                            ? EndpointResults.NotFoundRegistry("Utente non trovato", "Nessun utente corrisponde all'identificativo richiesto.")
                            : Results.Ok(user);
                    },
                    loggerFactory.CreateLogger("Users"),
                    "dettaglio utente", cancellationToken).ConfigureAwait(false))
            .WithName("GetUser")
            .WithSummary("Dettaglio di un utente, senza password.");

        group.MapPost("/", async (CreateUser command, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.CreateAsync(command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "creazione utente", cancellationToken).ConfigureAwait(false))
            .WithName("CreateUser")
            .WithSummary("Crea un utente. Lo UserID non è più modificabile dopo.");

        group.MapPut("/{id:int}", async (int id, UpdateUser command, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.UpdateAsync(id, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "aggiornamento utente", cancellationToken).ConfigureAwait(false))
            .WithName("UpdateUser")
            .WithSummary("Modifica nome, email, scadenza password e stato. Non cambia la password.");

        group.MapPut("/{id:int}/password", async (int id, ResetUserPassword command, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.ResetPasswordAsync(id, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "reset password utente", cancellationToken).ConfigureAwait(false))
            .WithName("ResetUserPassword")
            .WithSummary("Reimposta la password. La risposta non la contiene.");

        group.MapDelete("/{id:int}", async (int id, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "eliminazione utente", cancellationToken).ConfigureAwait(false))
            .WithName("DeleteUser")
            .WithSummary("Elimina fisicamente l'utente e i suoi collegamenti. La disattivazione è un altro comando.");

        group.MapGet("/{id:int}/rules", async (int id, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.GetRulesAsync(id, cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Users"),
                    "lettura regole utente", cancellationToken).ConfigureAwait(false))
            .WithName("GetUserRules")
            .WithSummary("Regole dell'utente, con il segno su quelle già assegnate.");

        group.MapPut("/{id:int}/rules", async (int id, UpdateUserRules command, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.ReplaceRulesAsync(id, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "salvataggio regole utente", cancellationToken).ConfigureAwait(false))
            .WithName("ReplaceUserRules")
            .WithSummary("Sostituisce l'insieme delle regole dell'utente.");

        group.MapGet("/{id:int}/plants", async (int id, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.GetPlantsAsync(id, cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Users"),
                    "lettura stabilimenti utente", cancellationToken).ConfigureAwait(false))
            .WithName("GetUserPlants");

        group.MapPut("/{id:int}/plants", async (int id, UpdateUserPlants command, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.ReplacePlantsAsync(id, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "salvataggio stabilimenti utente", cancellationToken).ConfigureAwait(false))
            .WithName("ReplaceUserPlants");

        group.MapGet("/{id:int}/actors", async (int id, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.GetActorsAsync(id, cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Users"),
                    "lettura attori utente", cancellationToken).ConfigureAwait(false))
            .WithName("GetUserActors");

        group.MapPut("/{id:int}/actors", async (int id, UpdateUserActors command, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.ReplaceActorsAsync(id, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "salvataggio attori utente", cancellationToken).ConfigureAwait(false))
            .WithName("ReplaceUserActors");

        group.MapGet("/{id:int}/flows", async (int id, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.GetFlowsAsync(id, cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Users"),
                    "lettura flussi utente", cancellationToken).ConfigureAwait(false))
            .WithName("GetUserFlows");

        group.MapPut("/{id:int}/flows", async (int id, UpdateUserFlows command, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.ReplaceFlowsAsync(id, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "salvataggio flussi utente", cancellationToken).ConfigureAwait(false))
            .WithName("ReplaceUserFlows");

        group.MapGet("/{id:int}/actor-plants", async (int id, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.GetActorPlantsAsync(id, cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Users"),
                    "lettura coppie attore stabilimento utente", cancellationToken).ConfigureAwait(false))
            .WithName("GetUserActorPlants");

        group.MapPut("/{id:int}/actor-plants", async (int id, UpdateUserActorPlants command, UserService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.ReplaceActorPlantsAsync(id, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Users"),
                    "salvataggio coppie attore stabilimento utente", cancellationToken).ConfigureAwait(false))
            .WithName("ReplaceUserActorPlants");

        return app;
    }
}
