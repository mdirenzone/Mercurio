using Dem.Anagrafiche.Registry;

namespace Dem.Api.Endpoints;

internal static class EndpointResults
{
    public static async Task<IResult> Run(
        Func<Task<IResult>> action,
        ILogger logger,
        string operation,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (RegistryConstraintException exception)
        {
            return Results.Problem(
                title: "Operazione non consentita",
                detail: exception.Message,
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?> { ["constraint"] = true });
        }
        catch (RegistryValidationException exception)
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]>(exception.Errors, StringComparer.Ordinal),
                detail: "Controlla i campi segnalati.",
                title: "Dati non validi");
        }
        catch (RegistryNotFoundException exception)
        {
            return Results.Problem(
                title: exception.Title,
                detail: exception.Message,
                statusCode: StatusCodes.Status404NotFound);
        }
        catch (RegistryStoreUnavailableException exception)
        {
            logger.LogWarning("Archivio anagrafiche non configurato durante {Operation}", operation);
            return Results.Problem(
                title: "Database non configurato",
                detail: exception.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (ProcedureContractMissingException exception)
        {
            logger.LogInformation("Contratto procedura assente durante {Operation}", operation);
            return Results.Problem(
                title: "Procedura non configurata",
                detail: exception.Message,
                statusCode: StatusCodes.Status501NotImplemented);
        }
        catch (RegistryProcedureException exception)
        {
            logger.LogWarning(
                "Procedura Oracle in errore durante {Operation}, codice {OracleCode}",
                operation,
                exception.OracleCode);
            return Results.Problem(
                title: "Errore del database",
                detail: exception.Message,
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
    }

    public static IResult NotFoundRegistry(string title, string detail) =>
        Results.Problem(title: title, detail: detail, statusCode: StatusCodes.Status404NotFound);
}
