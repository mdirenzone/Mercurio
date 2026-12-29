using System.Security.Claims;
using System.Text.RegularExpressions;
using Dem.Anagrafiche.Catalog;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

public static class CatalogEndpoints
{
    private static readonly Regex FlowIdOnly = new(@"^/api/flows/\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var schemas = app.MapGroup("/api/schemas").WithTags("Schemi").RequireConfiguration();
        schemas.MapGet("/lookups", async (SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.LookupsAsync(cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("Schemas"), "lookup catalogo", cancellationToken).ConfigureAwait(false));
        schemas.MapGet("/", async (SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("Schemas"), "elenco schemi", cancellationToken).ConfigureAwait(false));
        schemas.MapGet("/{id:int}", async (int id, SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => await One(await service.FindAsync(id, cancellationToken).ConfigureAwait(false), "Schema non trovato", "Nessuno schema corrisponde all'id richiesto.").ConfigureAwait(false), loggerFactory.CreateLogger("Schemas"), "dettaglio schema", cancellationToken).ConfigureAwait(false));
        schemas.MapPost("/", async (SaveSchema command, SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(new { id = await service.SaveAsync(null, command, cancellationToken).ConfigureAwait(false) }), loggerFactory.CreateLogger("Schemas"), "creazione schema", cancellationToken).ConfigureAwait(false));
        schemas.MapPut("/{id:int}", async (int id, SaveSchema command, SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(new { id = await service.SaveAsync(id, command, cancellationToken).ConfigureAwait(false) }), loggerFactory.CreateLogger("Schemas"), "aggiornamento schema", cancellationToken).ConfigureAwait(false));
        schemas.MapDelete("/{id:int}", async (int id, SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.DeleteAsync(id, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Schemas"), "eliminazione schema", cancellationToken).ConfigureAwait(false));
        schemas.MapPost("/{id:int}/clone", async (int id, SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(new { id = await service.CloneAsync(id, cancellationToken).ConfigureAwait(false) }), loggerFactory.CreateLogger("Schemas"), "clone schema", cancellationToken).ConfigureAwait(false));
        schemas.MapPost("/{id:int}/active", async (int id, ActiveChange command, SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.SetActiveAsync(id, command.Active, command.DisableUsingFlows, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Schemas"), "stato schema", cancellationToken).ConfigureAwait(false));
        schemas.MapPost("/preview", async (HttpRequest request, SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(service.Preview(await ReadFileAsync(request, cancellationToken).ConfigureAwait(false), Int(request, "formatId"), request.Form["separator"].ToString(), Bool(request, "hasHeader"), null)), loggerFactory.CreateLogger("Schemas"), "anteprima file", cancellationToken).ConfigureAwait(false));
        schemas.MapPost("/propose", async (HttpRequest request, SchemaService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(service.Propose(await ReadFileAsync(request, cancellationToken).ConfigureAwait(false), Int(request, "formatId"), request.Form["separator"].ToString(), Bool(request, "hasHeader"))), loggerFactory.CreateLogger("Schemas"), "proposta campi", cancellationToken).ConfigureAwait(false));
        schemas.MapPost("/format-number", (NumberRequest command, SchemaService service) =>
            Results.Ok(service.FormatNumber(command.Raw, command.Decimals, command.Thousand, command.DecimalSeparator, command.Minus, command.Factor)));
        schemas.MapGet("/date-sample", (string? pattern, SchemaService service) => Results.Ok(new { sample = service.DateSample(pattern) }));

        var outputs = app.MapGroup("/api/outputs").WithTags("Output").RequireConfiguration();
        outputs.MapGet("/", async (OutputService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("Outputs"), "elenco output", cancellationToken).ConfigureAwait(false));
        outputs.MapGet("/{id:int}", async (int id, OutputService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => await One(await service.FindAsync(id, cancellationToken).ConfigureAwait(false), "Output non trovato", "Nessun output corrisponde all'id richiesto.").ConfigureAwait(false), loggerFactory.CreateLogger("Outputs"), "dettaglio output", cancellationToken).ConfigureAwait(false));
        outputs.MapPost("/", async (SaveOutput command, OutputService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(new { id = await service.SaveAsync(null, command, cancellationToken).ConfigureAwait(false) }), loggerFactory.CreateLogger("Outputs"), "creazione output", cancellationToken).ConfigureAwait(false));
        outputs.MapPut("/{id:int}", async (int id, SaveOutput command, OutputService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(new { id = await service.SaveAsync(id, command, cancellationToken).ConfigureAwait(false) }), loggerFactory.CreateLogger("Outputs"), "aggiornamento output", cancellationToken).ConfigureAwait(false));
        outputs.MapDelete("/{id:int}", async (int id, OutputService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.DeleteAsync(id, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Outputs"), "eliminazione output", cancellationToken).ConfigureAwait(false));
        outputs.MapPost("/{id:int}/active", async (int id, ActiveChange command, OutputService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.SetActiveAsync(id, command.Active, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Outputs"), "stato output", cancellationToken).ConfigureAwait(false));

        var flows = app.MapGroup("/api/flows").WithTags("Flussi").RequireConfiguration();
        flows.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method) || !FlowAccess.IsOperatorOnly(http.User))
            {
                return await next(context).ConfigureAwait(false);
            }

            var path = http.Request.Path.Value ?? "";
            if (HttpMethods.IsPut(http.Request.Method) && FlowIdOnly.IsMatch(path))
            {
                return await next(context).ConfigureAwait(false);
            }

            return Results.Problem(
                title: "Operazione non consentita",
                detail: "Un operatore può modificare solo la mailing list dei destinatari di un flow data classificato come estrazione.",
                statusCode: StatusCodes.Status403Forbidden,
                extensions: new Dictionary<string, object?> { ["constraint"] = true });
        });
        flows.MapGet("/", async (ClaimsPrincipal user, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.ListAsync(cancellationToken, FlowAccess.OperatorScope(user)).ConfigureAwait(false)), loggerFactory.CreateLogger("Flows"), "elenco flussi", cancellationToken).ConfigureAwait(false));
        flows.MapGet("/{id:int}", async (int id, ClaimsPrincipal user, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => await One(await service.FindAsync(id, cancellationToken, FlowAccess.OperatorScope(user)).ConfigureAwait(false), "Flusso non trovato", "Nessun flusso corrisponde all'id richiesto.").ConfigureAwait(false), loggerFactory.CreateLogger("Flows"), "dettaglio flusso", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/", async (SaveFlow command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(new { id = await service.SaveAsync(null, command, cancellationToken).ConfigureAwait(false) }), loggerFactory.CreateLogger("Flows"), "creazione flusso", cancellationToken).ConfigureAwait(false));
        flows.MapPut("/{id:int}", async (int id, SaveFlow command, ClaimsPrincipal user, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () =>
            {
                if (FlowAccess.IsOperatorOnly(user))
                {
                    return Results.Ok(new { id = await service.SaveAsync(id, command, cancellationToken, true, FlowAccess.UserId(user) ?? 0).ConfigureAwait(false) });
                }

                return Results.Ok(new { id = await service.SaveAsync(id, command, cancellationToken).ConfigureAwait(false) });
            }, loggerFactory.CreateLogger("Flows"), "aggiornamento flusso", cancellationToken).ConfigureAwait(false));
        flows.MapDelete("/{id:int}", async (int id, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.DeleteAsync(id, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "eliminazione flusso", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/{id:int}/clone", async (int id, CloneFlow command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(new { id = await service.CloneAsync(id, command, cancellationToken).ConfigureAwait(false) }), loggerFactory.CreateLogger("Flows"), "clone flusso", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/{id:int}/active", async (int id, ActiveChange command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.SetActiveAsync(id, command.Active, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "stato flusso", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/{id:int}/test", async (int id, TestChange command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.SetTestAsync(id, command.Test, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "test flusso", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/{id:int}/test-step", async (int id, StepChange command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(new { step = await service.MoveTestStepAsync(id, command.Delta, cancellationToken).ConfigureAwait(false) }), loggerFactory.CreateLogger("Flows"), "passo test", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/{id:int}/run-test", async (int id, RunChange command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.RunTestAsync(id, command.ButtonId, command.HostStep, cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("Flows"), "esecuzione test", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/connection-test", async (FlowConnectionTest command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.TestOracleConnectionAsync(command, cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("Flows"), "test connessione", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/host-procedures", async (FlowConnectionTest command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.ListHostProceduresAsync(command, cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("Flows"), "procedure host", cancellationToken).ConfigureAwait(false));
        flows.MapGet("/{id:int}/mapping", async (int id, ClaimsPrincipal user, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () =>
            {
                if (FlowAccess.IsOperatorOnly(user) && await service.FindAsync(id, cancellationToken, FlowAccess.OperatorScope(user)).ConfigureAwait(false) is null)
                {
                    return EndpointResults.NotFoundRegistry("Flusso non trovato", "Nessun flusso corrisponde all'id richiesto.");
                }

                return Results.Ok(await service.MappingAsync(id, cancellationToken).ConfigureAwait(false));
            }, loggerFactory.CreateLogger("Flows"), "mapping flusso", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/{id:int}/flow-data/{flowDataId:int}/add-output", async (int id, int flowDataId, int? schemaFieldId, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.AddOutputAsync(id, flowDataId, schemaFieldId, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "aggiunta output", cancellationToken).ConfigureAwait(false));
        flows.MapPut("/{id:int}/flow-data/{flowDataId:int}/mapping", async (int id, int flowDataId, SaveMappingRow command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.SaveMappingAsync(id, flowDataId, command, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "salvataggio mapping", cancellationToken).ConfigureAwait(false));
        flows.MapPut("/{id:int}/flow-data/{flowDataId:int}/mapping/order", async (int id, int flowDataId, ReorderMapping command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.ReorderMappingAsync(id, flowDataId, command, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "riordino mapping", cancellationToken).ConfigureAwait(false));
        flows.MapDelete("/{id:int}/flow-data/{flowDataId:int}/mapping/{flowOutputId:int}", async (int id, int flowDataId, int flowOutputId, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.DeleteMappingAsync(id, flowDataId, flowOutputId, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "rimozione mapping", cancellationToken).ConfigureAwait(false));
        flows.MapGet("/{id:int}/documents", async (int id, ClaimsPrincipal user, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () =>
            {
                if (FlowAccess.IsOperatorOnly(user) && await service.FindAsync(id, cancellationToken, FlowAccess.OperatorScope(user)).ConfigureAwait(false) is null)
                {
                    return EndpointResults.NotFoundRegistry("Flusso non trovato", "Nessun flusso corrisponde all'id richiesto.");
                }

                return Results.Ok(await service.DocumentsAsync(id, cancellationToken).ConfigureAwait(false));
            }, loggerFactory.CreateLogger("Flows"), "allegati flusso", cancellationToken).ConfigureAwait(false));
        flows.MapPost("/{id:int}/documents", async (int id, HttpRequest request, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () =>
            {
                var form = await request.ReadFormAsync(cancellationToken).ConfigureAwait(false);
                var file = form.Files["file"] ?? throw new Dem.Anagrafiche.Registry.RegistryValidationException(new Dictionary<string, string[]> { ["file"] = ["Il file è obbligatorio."] });
                await using var stream = file.OpenReadStream();
                using var memory = new MemoryStream();
                await stream.CopyToAsync(memory, cancellationToken).ConfigureAwait(false);
                return Results.Ok(await service.AddDocumentAsync(id, file.FileName, memory.ToArray(), form["description"], form["note"], cancellationToken).ConfigureAwait(false));
            }, loggerFactory.CreateLogger("Flows"), "caricamento allegato", cancellationToken).ConfigureAwait(false));
        flows.MapPut("/{id:int}/documents/{guid}", async (int id, string guid, SaveFlowDocument command, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.UpdateDocumentAsync(id, guid, command, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "aggiornamento allegato", cancellationToken).ConfigureAwait(false));
        flows.MapGet("/{id:int}/documents/{guid}", async (int id, string guid, ClaimsPrincipal user, FlowService service, CancellationToken cancellationToken) =>
        {
            if (FlowAccess.IsOperatorOnly(user) && await service.FindAsync(id, cancellationToken, FlowAccess.OperatorScope(user)).ConfigureAwait(false) is null)
            {
                return Results.NotFound();
            }

            var file = await service.ReadDocumentAsync(id, guid, cancellationToken).ConfigureAwait(false);
            return file is null ? Results.NotFound() : Results.File(file.Value.Content, "application/octet-stream", file.Value.Name);
        });
        flows.MapDelete("/{id:int}/documents/{guid}", async (int id, string guid, FlowService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.DeleteDocumentAsync(id, guid, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Flows"), "rimozione allegato", cancellationToken).ConfigureAwait(false));

        var templates = app.MapGroup("/api/excel-templates").WithTags("Template Excel").RequireConfiguration();
        templates.MapGet("/", async (ExcelTemplateService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("ExcelTemplates"), "elenco template Excel", cancellationToken).ConfigureAwait(false));
        templates.MapPost("/", async (HttpRequest request, ExcelTemplateService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () =>
            {
                var (name, content) = await ReadUploadAsync(request, cancellationToken).ConfigureAwait(false);
                return Results.Ok(new { id = await service.CreateAsync(name, content, cancellationToken).ConfigureAwait(false) });
            }, loggerFactory.CreateLogger("ExcelTemplates"), "caricamento template Excel", cancellationToken).ConfigureAwait(false));
        templates.MapPost("/{id:int}/file", async (int id, HttpRequest request, ExcelTemplateService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () =>
            {
                var (name, content) = await ReadUploadAsync(request, cancellationToken).ConfigureAwait(false);
                await service.ReplaceAsync(id, name, content, cancellationToken).ConfigureAwait(false);
                return Results.Ok(new { id });
            }, loggerFactory.CreateLogger("ExcelTemplates"), "sostituzione template Excel", cancellationToken).ConfigureAwait(false));
        templates.MapPut("/{id:int}", async (int id, RenameExcelTemplate command, ExcelTemplateService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.RenameAsync(id, command.FileNameOut, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("ExcelTemplates"), "rinomina template Excel", cancellationToken).ConfigureAwait(false));
        templates.MapGet("/{id:int}/file", async (int id, ExcelTemplateService service, CancellationToken cancellationToken) =>
        {
            var file = await service.ReadAsync(id, cancellationToken).ConfigureAwait(false);
            return file is null ? Results.NotFound() : Results.File(file.Value.Content, "application/octet-stream", file.Value.Name);
        });
        templates.MapDelete("/{id:int}", async (int id, ExcelTemplateService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.DeleteAsync(id, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("ExcelTemplates"), "eliminazione template Excel", cancellationToken).ConfigureAwait(false));

        var counters = app.MapGroup("/api/counters").WithTags("Counter").RequireConfiguration();
        counters.MapGet("/", async (CounterService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("Counters"), "elenco counter", cancellationToken).ConfigureAwait(false));
        counters.MapPut("/{id:int}", async (int id, UpdateCounter command, CounterService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.UpdateAsync(id, command, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Counters"), "aggiornamento progressivo", cancellationToken).ConfigureAwait(false));

        var configurations = app.MapGroup("/api/configurations").WithTags("Configuration").RequireConfiguration();
        configurations.MapGet("/", async (ConfigurationService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)), loggerFactory.CreateLogger("Configurations"), "elenco configurazioni", cancellationToken).ConfigureAwait(false));
        configurations.MapPut("/{id:int}", async (int id, UpdateConfiguration command, ConfigurationService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            await EndpointResults.Run(async () => { await service.UpdateAsync(id, command, cancellationToken).ConfigureAwait(false); return Results.NoContent(); }, loggerFactory.CreateLogger("Configurations"), "aggiornamento configurazione", cancellationToken).ConfigureAwait(false));
        return app;
    }

    private static Task<IResult> One<T>(T? value, string title, string detail) where T : class =>
        Task.FromResult<IResult>(value is null ? EndpointResults.NotFoundRegistry(title, detail) : Results.Ok(value));

    private static async Task<(string Name, byte[] Content)> ReadUploadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        var form = await request.ReadFormAsync(cancellationToken).ConfigureAwait(false);
        var file = form.Files["file"];
        if (file is null)
        {
            return ("", []);
        }

        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken).ConfigureAwait(false);
        return (file.FileName, memory.ToArray());
    }

    private static async Task<byte[]> ReadFileAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        var form = await request.ReadFormAsync(cancellationToken).ConfigureAwait(false);
        var file = form.Files["file"];
        if (file is null)
        {
            return [];
        }

        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken).ConfigureAwait(false);
        return memory.ToArray();
    }

    private static int? Int(HttpRequest request, string name) =>
        int.TryParse(request.Form[name], out var value) ? value : null;

    private static bool Bool(HttpRequest request, string name) =>
        string.Equals(request.Form[name], "true", StringComparison.OrdinalIgnoreCase) || request.Form[name] == "on";
}

public sealed record ActiveChange(bool Active, bool DisableUsingFlows = false);

public sealed record TestChange(bool Test);

public sealed record StepChange(int Delta);

public sealed record RunChange(int ButtonId, int? HostStep = null);

public sealed record NumberRequest(string? Raw, int? Decimals, string? Thousand, string? DecimalSeparator, string? Minus, double? Factor);
