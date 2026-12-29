using System.Security.Claims;
using Dem.Anagrafiche.Users;
using Dem.Api.Auth;
using Dem.Infrastructure.Oracle.Identity;
using Microsoft.Extensions.Options;

namespace Dem.Api.Endpoints;

public static class AuthEndpoints
{
    private const int NoMercurioUser = 0;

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
        else if (result.Status == IdentitySignInStatus.Success && result.User is not null)
        {
            var profile = await mercurioUsers.FindProfileAsync(result.User.UserName, cancellationToken)
                .ConfigureAwait(false);
            result = WithMercurioRules(result, result.User, profile);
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

    // I ruoli dell'archivio aziendale sono di un'altra applicazione: qui valgono solo le regole Mercurio. L'ID segue le
    // regole, perché i limiti dell'operatore si leggono per ID utente Mercurio. Se le regole non sono leggibili ci si
    // ferma: senza ruoli, un operatore risulterebbe senza limiti. Chi non ha un utente Mercurio non deve portarsi dietro
    // l'ID aziendale: qui verrebbe letto come quello di un altro utente.
    private static IdentitySignInResult WithMercurioRules(
        IdentitySignInResult directory,
        DirectoryUser user,
        IdentitySignInResult profile) =>
        profile.Status switch
        {
            IdentitySignInStatus.Success when profile.User is not null =>
                directory with { User = user with { Id = profile.User.Id }, Roles = profile.Roles },
            IdentitySignInStatus.Unavailable => profile,
            _ => directory with { User = user with { Id = NoMercurioUser }, Roles = [] },
        };

    private static async Task<IResult> SetInitialPassword(
        SetInitialPasswordRequest? model,
        ClaimsPrincipal principal,
        UserService users,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var idValue = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(idValue, out var id) || id <= NoMercurioUser)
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
