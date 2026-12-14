using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;

namespace Dem.Infrastructure.Oracle.Identity;

public interface IMercurioUserSignIn
{
    Task<IdentitySignInResult?> TryPasswordAsync(
        string userName,
        string password,
        CancellationToken cancellationToken);
}

internal sealed class MercurioUserSignIn(MercurioDbContext database, ILogger<MercurioUserSignIn> logger) : IMercurioUserSignIn
{
    public async Task<IdentitySignInResult?> TryPasswordAsync(
        string userName,
        string password,
        CancellationToken cancellationToken)
    {
        try
        {
            var login = userName.Trim();
            var users = await database.Utenti.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
            var user = users.FirstOrDefault(row =>
                string.Equals(row.UserId.Trim(), login, StringComparison.OrdinalIgnoreCase)
                && row.Deleted != true
                && row.Active != false);
            if (user is null || !UserPasswordHash.Matches(user.Password, password))
            {
                return null;
            }

            var links = await database.UtentiRegole.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
            var rules = await database.Regole.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
            var assigned = links
                .Where(row => string.Equals(row.UserId.Trim(), user.UserId.Trim(), StringComparison.OrdinalIgnoreCase) && row.Value != false)
                .Select(row => row.IdRule)
                .ToHashSet();
            var roles = rules
                .Where(row => row.Active == true && assigned.Contains(row.Id))
                .Select(row => row.RuleKey)
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return IdentitySignInResult.Success(
                new DirectoryUser(user.Id, user.UserId, user.Username),
                roles,
                "[]",
                "[]",
                user.DataLastUpdatePassword is null);
        }
        catch (Exception exception) when (exception is OracleException or InvalidOperationException)
        {
            logger.LogWarning("Verifica utenti Mercurio non disponibile ({Type}).", exception.GetType().Name);
            return null;
        }
    }
}
