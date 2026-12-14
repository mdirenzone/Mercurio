using System.Security.Claims;
using Dem.Anagrafiche.Users;
using Dem.Api.Auth;
using Dem.Infrastructure.Oracle.Identity;
using Microsoft.Extensions.Options;

namespace Dem.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", Login)
            .AllowAnonymous()
            .WithName("Login")
            .WithTags("Auth")
            .WithSummary("Accesso con username e password. Restituisce un JWT, come HumanWare.");

        app.MapPost("/api/auth/password", SetInitialPassword)
            .RequireAuthorization()
            .WithName("SetInitialPassword")
            .WithTags("Auth")
            .WithSummary("Imposta la password personale al primo accesso.");

        return app;
    }

    private static async Task<IResult> Login(
        LoginRequest? model,
        IOptions<AuthOptions> authOptions,
        IIdentityDirectory directory,
        IMercurioUserSignIn mercurioUsers,
        TokenService tokens,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("Auth");
        if (model is null
            || string.IsNullOrWhiteSpace(model.UserName)
            || string.IsNullOrWhiteSpace(model.Password))
        {
            return Results.BadRequest(Fail("Richiesta di accesso non valida."));
        }

        var userName = model.UserName.Trim();
        if (authOptions.Value.UseMockLogin)
        {
            logger.LogInformation("Mock login for user {UserName}.", userName);
            return Results.Ok(tokens.CreateMock(userName, model.Remember));
        }

        var result = await directory.PasswordSignInAsync(userName, model.Password, cancellationToken)
            .ConfigureAwait(false);
        if (result.Status == IdentitySignInStatus.Failed)
        {
            var mercurio = await mercurioUsers.TryPasswordAsync(userName, model.Password, cancellationToken)
                .ConfigureAwait(false);
            if (mercurio is not null)
            {
                result = mercurio;
            }
        }

        switch (result.Status)
        {
            case IdentitySignInStatus.Success when result.User is not null:
                logger.LogInformation("User logged in.");
                return Results.Ok(tokens.Create(
                    result.User,
                    model.Remember,
                    result.Roles,
                    result.PoliciesJson,
                    result.ContextsJson,
                    result.MustChangePassword));
            case IdentitySignInStatus.LockedOut:
                logger.LogWarning("User account locked out.");
                return Results.BadRequest(Fail(result.Message ?? "Account bloccato."));
            case IdentitySignInStatus.Unavailable:
                logger.LogWarning("Archivio utenti non disponibile: {Message}", result.Message);
                return Results.Json(
                    Fail(result.Message ?? "Archivio utenti non raggiungibile."),
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            default:
                return Results.BadRequest(Fail(result.Message ?? "Credenziali non valide."));
        }
    }

    private static async Task<IResult> SetInitialPassword(
        SetInitialPasswordRequest? model,
        ClaimsPrincipal principal,
        UserService users,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var idValue = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(idValue, out var id))
        {
            return Results.BadRequest(Fail("Utente non riconosciuto."));
        }

        return await EndpointResults.Run(
            async () =>
            {
                await users.SetInitialPasswordAsync(id, model?.Password, cancellationToken).ConfigureAwait(false);
                return Results.NoContent();
            },
            loggerFactory.CreateLogger("Auth"),
            "impostazione password iniziale",
            cancellationToken).ConfigureAwait(false);
    }

    private static LoginResponse Fail(string message) => new()
    {
        Success = false,
        Message = message,
    };
}
