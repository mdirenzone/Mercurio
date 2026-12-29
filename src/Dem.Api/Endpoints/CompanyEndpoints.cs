using Dem.Anagrafiche.Companies;
using Dem.Api.Auth;

namespace Dem.Api.Endpoints;

public static class CompanyEndpoints
{
    public static IEndpointRouteBuilder MapCompanyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/companies").WithTags("Aziende").RequireConfiguration();

        group.MapGet("/", async (CompanyService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () => Results.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false)),
                    loggerFactory.CreateLogger("Companies"),
                    "elenco aziende", cancellationToken).ConfigureAwait(false))
            .WithName("ListCompanies")
            .WithSummary("Elenco aziende.");

        group.MapGet("/{code}", async (string code, CompanyService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        var company = await service.FindAsync(code, cancellationToken).ConfigureAwait(false);
                        return company is null
                            ? EndpointResults.NotFoundRegistry("Azienda non trovata", "Nessuna azienda corrisponde al codice richiesto.")
                            : Results.Ok(company);
                    },
                    loggerFactory.CreateLogger("Companies"),
                    "dettaglio azienda", cancellationToken).ConfigureAwait(false))
            .WithName("GetCompany")
            .WithSummary("Dettaglio di un'azienda.");

        group.MapPost("/", async (CreateCompany command, CompanyService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.CreateAsync(command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Companies"),
                    "creazione azienda", cancellationToken).ConfigureAwait(false))
            .WithName("CreateCompany")
            .WithSummary("Crea un'azienda. Il codice non è più modificabile dopo.");

        group.MapPut("/{code}", async (string code, UpdateCompany command, CompanyService service, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                await EndpointResults.Run(
                    async () =>
                    {
                        await service.UpdateAsync(code, command, cancellationToken).ConfigureAwait(false);
                        return Results.NoContent();
                    },
                    loggerFactory.CreateLogger("Companies"),
                    "aggiornamento azienda", cancellationToken).ConfigureAwait(false))
            .WithName("UpdateCompany")
            .WithSummary("Modifica descrizione e stato. La disattivazione è active=false.");

        return app;
    }
}
