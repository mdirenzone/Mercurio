using Dem.Anagrafiche.DocumentTypes;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

public static class DocumentTypeEndpoints
{
    public static IEndpointRouteBuilder MapDocumentTypeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/document-types").WithTags("Tipi documento").RequireConfiguration();

        group.MapGet("/", async (DocumentTypeService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("DocumentTypes"),
                    "elenco tipi documento", cancellationToken).ConfigureAwait(false))
            .WithName("ListDocumentTypes")
            .WithSummary("Elenco tipi documento.");

        group.MapGet("/{code}", async (string code, DocumentTypeService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        var documentType = await service.FindAsync(code, cancellationToken).ConfigureAwait(false);
                        return documentType is null
                            ? EndpointResults.NotFoundRegistry("Tipo documento non trovato", "Nessun tipo documento corrisponde al codice richiesto.")
                            : Results.Ok(documentType);
                    },
                    loggerFactory.CreateLogger("DocumentTypes"),
                    "dettaglio tipo documento", cancellationToken).ConfigureAwait(false))
            .WithName("GetDocumentType")
            .WithSummary("Dettaglio di un tipo documento.");

        group.MapPost("/", async (CreateDocumentType command, DocumentTypeService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.CreateAsync(command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("DocumentTypes"),
                    "creazione tipo documento", cancellationToken).ConfigureAwait(false))
            .WithName("CreateDocumentType")
            .WithSummary("Crea un tipo documento.");

        group.MapPut("/{code}", async (string code, UpdateDocumentType command, DocumentTypeService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.UpdateAsync(code, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("DocumentTypes"),
                    "aggiornamento tipo documento", cancellationToken).ConfigureAwait(false))
            .WithName("UpdateDocumentType")
            .WithSummary("Modifica descrizione e stato. La disattivazione è active=false.");

        return app;
    }
}
