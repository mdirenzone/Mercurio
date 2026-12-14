namespace Dem.Infrastructure.Oracle.Identity;

public interface IIdentityDirectory
{
    Task<IdentitySignInResult> PasswordSignInAsync(
        string userName,
        string password,
        CancellationToken cancellationToken);
}

public enum IdentitySignInStatus
{
    Success,
    Failed,
    LockedOut,
    Unavailable,
}

public sealed record IdentitySignInResult(
    IdentitySignInStatus Status,
    string? Message,
    DirectoryUser? User,
    IReadOnlyList<string> Roles,
    string PoliciesJson,
    string ContextsJson,
    bool MustChangePassword = false)
{
    public static IdentitySignInResult Success(
        DirectoryUser user,
        IReadOnlyList<string> roles,
        string policiesJson,
        string contextsJson,
        bool mustChangePassword = false) =>
        new(IdentitySignInStatus.Success, null, user, roles, policiesJson, contextsJson, mustChangePassword);

    public static IdentitySignInResult Failed(string message) =>
        new(IdentitySignInStatus.Failed, message, null, [], "[]", "[]");

    public static IdentitySignInResult Locked(string message) =>
        new(IdentitySignInStatus.LockedOut, message, null, [], "[]", "[]");

    public static IdentitySignInResult Unavailable(string message) =>
        new(IdentitySignInStatus.Unavailable, message, null, [], "[]", "[]");
}
