using Dem.Anagrafiche.JsonProfiles;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

public static class JsonProfileEndpoints
{
    public static IEndpointRouteBuilder MapJsonProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var profiles = app.MapGroup("/api/json-profiles").WithTags("Profili JSON").RequireConfiguration();
        profiles.MapGet("/", (JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "elenco profili JSON", async () => Results.Ok(await service.ListAsync(token).ConfigureAwait(false)), token));
        profiles.MapPost("/", (CreateJsonProfile command, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "creazione profilo JSON", async () => Results.Ok(await service.CreateAsync(command, token).ConfigureAwait(false)), token));
        profiles.MapPost("/check", (CheckJsonProfile command, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "controllo profilo JSON", async () => Results.Ok(await service.CheckAsync(command, token).ConfigureAwait(false)), token));
        profiles.MapGet("/{id:int}", (int id, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "dettaglio profilo JSON", async () => Results.Ok(await service.GetAsync(id, token).ConfigureAwait(false)), token));
        profiles.MapPut("/{id:int}", (int id, UpdateJsonProfile command, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "aggiornamento profilo JSON", async () => { await service.UpdateAsync(id, command, token).ConfigureAwait(false); return Results.NoContent(); }, token));
        profiles.MapDelete("/{id:int}", (int id, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "eliminazione profilo JSON", async () => { await service.DeleteAsync(id, token).ConfigureAwait(false); return Results.NoContent(); }, token));
        profiles.MapPost("/{id:int}/clone", (int id, CloneJsonProfile command, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "copia profilo JSON", async () => Results.Ok(await service.CloneAsync(id, command, token).ConfigureAwait(false)), token));
        profiles.MapPost("/{id:int}/enabled", (int id, EnabledChange command, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "stato profilo JSON", async () => { await service.SetEnabledAsync(id, command.Enabled, token).ConfigureAwait(false); return Results.NoContent(); }, token));

        profiles.MapPut("/{id:int}/draft", (int id, SaveJsonDraft command, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "salvataggio bozza JSON", async () => Results.Ok(await service.SaveDraftAsync(id, command, token).ConfigureAwait(false)), token));
        profiles.MapDelete("/{id:int}/draft", (int id, long? revision, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "eliminazione bozza JSON", async () => { await service.DeleteDraftAsync(id, revision, token).ConfigureAwait(false); return Results.NoContent(); }, token));
        profiles.MapPost("/{id:int}/draft/activate", (int id, ActivateJsonDraft command, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "attivazione profilo JSON", async () => { await service.ActivateAsync(id, command, token).ConfigureAwait(false); return Results.NoContent(); }, token));
        profiles.MapGet("/{id:int}/versions/{number:int}", (int id, int number, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "versione profilo JSON", async () => Results.Ok(await service.GetVersionAsync(id, number, token).ConfigureAwait(false)), token));
        profiles.MapPost("/{id:int}/versions/{number:int}/restore", (int id, int number, JsonProfileService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "ripristino profilo JSON", async () => Results.Ok(await service.RestoreAsync(id, number, token).ConfigureAwait(false)), token));

        profiles.MapGet("/{id:int}/flows", (int id, JsonAssistantService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "flussi del profilo JSON", async () => Results.Ok(await service.FlowsAsync(id, token).ConfigureAwait(false)), token));

        var assistant = profiles.MapGroup("/assistant");
        assistant.MapPost("/documents", (AnalyzeDocuments command, JsonAssistantService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "analisi documenti JSON", async () => Results.Ok(await service.AnalyzeAsync(command, token).ConfigureAwait(false)), token));
        assistant.MapPost("/documents/preview", (PreviewDocuments command, JsonAssistantService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "anteprima documenti JSON", () => Task.FromResult(Results.Ok(service.Preview(command))), token));
        assistant.MapPost("/message", (AnalyzeMessage command, JsonAssistantService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "analisi messaggio JSON", () => Task.FromResult(Results.Ok(service.AnalyzeMessage(command))), token));
        assistant.MapPost("/message/preview", (PreviewMessage command, JsonAssistantService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "anteprima messaggio JSON", async () => Results.Ok(await service.PreviewMessageAsync(command, token).ConfigureAwait(false)), token));

        var contracts = app.MapGroup("/api/json-contracts").WithTags("Contratti JSON").RequireConfiguration();
        contracts.MapGet("/", (JsonContractService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "elenco contratti JSON", async () => Results.Ok(await service.ListAsync(token).ConfigureAwait(false)), token));
        // Il file arriva come corpo della richiesta: il nome, facoltativo, sta nell'indirizzo.
        contracts.MapPost("/", (string? name, HttpRequest request, JsonContractService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "caricamento contratto JSON", async () => Results.Ok(new { id = await service.AddAsync(name, await BodyAsync(request, token).ConfigureAwait(false), token).ConfigureAwait(false) }), token));
        contracts.MapGet("/{id:int}/schemas", (int id, JsonContractService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "schemi contratto JSON", async () => Results.Ok(await service.SchemasAsync(id, token).ConfigureAwait(false)), token));
        contracts.MapDelete("/{id:int}", (int id, JsonContractService service, ILoggerFactory loggers, CancellationToken token) =>
            Run(loggers, "eliminazione contratto JSON", async () => { await service.DeleteAsync(id, token).ConfigureAwait(false); return Results.NoContent(); }, token));
        return app;
    }

    private static Task<IResult> Run(ILoggerFactory loggers, string operation, Func<Task<IResult>> action, CancellationToken cancellationToken) =>
        EndpointResults.Run(action, loggers.CreateLogger("JsonProfiles"), operation, cancellationToken);

    /// <summary>Si ferma appena superato il limite: la dimensione dichiarata dal chiamante non è affidabile.</summary>
    private static async Task<byte[]> BodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            memory.Write(buffer, 0, read);
            if (memory.Length > JsonProfileLimits.ContractBytes)
            {
                break;
            }
        }

        return memory.ToArray();
    }
}

public sealed record EnabledChange(bool Enabled);
