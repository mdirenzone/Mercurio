using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Users;

public sealed class UserService(IUserProcedures procedures)
{
    public Task<IReadOnlyList<UserListItem>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListAsync(cancellationToken);

    public Task<UserListItem?> FindAsync(int id, CancellationToken cancellationToken) =>
        procedures.FindAsync(id, cancellationToken);

    public Task CreateFromConsoleAsync(string? username, string? password, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var userId = errors.RequireMax("username", username, UserLimits.UserId, "Lo username è obbligatorio.", "Lo username può avere al massimo 25 caratteri.");
        var secret = RequirePersonalPassword(errors, password);
        errors.ThrowIfAny();
        return procedures.CreateAsync(new CreateUser(userId, userId, secret, null, false, true, false), cancellationToken);
    }

    public Task CreateAsync(CreateUser command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var userId = errors.RequireMax(UserFields.UserId, command.UserId, UserLimits.UserId, "Lo UserID è obbligatorio.", "Lo UserID può avere al massimo 25 caratteri.");
        var username = errors.RequireMax(UserFields.Username, command.Username, UserLimits.Username, "Il nome è obbligatorio.", "Il nome può avere al massimo 100 caratteri.");
        var email = NormalizeEmail(errors, command.Email);
        if (email is null)
        {
            errors.Add(UserFields.Email, "L'email è obbligatoria.");
        }

        errors.ThrowIfAny();
        return procedures.CreateAsync(
            new CreateUser(userId, username, GeneratedPassword.Create(), email, command.PasswordNeverExpires, command.Active, true),
            cancellationToken);
    }

    public Task UpdateAsync(int id, UpdateUser command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var username = errors.RequireMax(UserFields.Username, command.Username, UserLimits.Username, "Il nome è obbligatorio.", "Il nome può avere al massimo 100 caratteri.");
        var email = NormalizeEmail(errors, command.Email);
        errors.ThrowIfAny();
        return procedures.UpdateAsync(id, new UpdateUser(username, email, command.PasswordNeverExpires, command.Active), cancellationToken);
    }

    public Task ResetPasswordAsync(int id, ResetUserPassword command, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var password = errors.OptionalMax(UserFields.Password, command.Password, UserLimits.Password, "La password può avere al massimo 255 caratteri.");
        errors.ThrowIfAny();
        return procedures.ResetPasswordAsync(id, new ResetUserPassword(password, command.SendCredentials), cancellationToken);
    }

    public Task SetInitialPasswordAsync(int id, string? password, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var value = RequirePersonalPassword(errors, password);
        errors.ThrowIfAny();
        return procedures.SetInitialPasswordAsync(id, value, cancellationToken);
    }

    public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
        procedures.DeleteAsync(id, cancellationToken);

    public Task<IReadOnlyList<RuleListItem>> ListRulesAsync(CancellationToken cancellationToken) =>
        procedures.ListRulesAsync(cancellationToken);

    public Task<UserRules> GetRulesAsync(int id, CancellationToken cancellationToken) =>
        procedures.GetRulesAsync(id, cancellationToken);

    public Task ReplaceRulesAsync(int id, UpdateUserRules command, CancellationToken cancellationToken) =>
        procedures.ReplaceRulesAsync(id, NormalizeIds(UserFields.RuleIds, command.RuleIds), cancellationToken);

    public Task<UserPlants> GetPlantsAsync(int id, CancellationToken cancellationToken) =>
        procedures.GetPlantsAsync(id, cancellationToken);

    public Task ReplacePlantsAsync(int id, UpdateUserPlants command, CancellationToken cancellationToken) =>
        procedures.ReplacePlantsAsync(id, NormalizeIds(UserFields.PlantIds, command.PlantIds), cancellationToken);

    public Task<UserActors> GetActorsAsync(int id, CancellationToken cancellationToken) =>
        procedures.GetActorsAsync(id, cancellationToken);

    public Task ReplaceActorsAsync(int id, UpdateUserActors command, CancellationToken cancellationToken) =>
        procedures.ReplaceActorsAsync(id, NormalizeIds(UserFields.ActorIds, command.ActorIds), cancellationToken);

    public Task<UserFlows> GetFlowsAsync(int id, CancellationToken cancellationToken) =>
        procedures.GetFlowsAsync(id, cancellationToken);

    public Task ReplaceFlowsAsync(int id, UpdateUserFlows command, CancellationToken cancellationToken) =>
        procedures.ReplaceFlowsAsync(id, NormalizeIds(UserFields.FlowIds, command.FlowIds), cancellationToken);

    public Task<UserActorPlants> GetActorPlantsAsync(int id, CancellationToken cancellationToken) =>
        procedures.GetActorPlantsAsync(id, cancellationToken);

    public Task ReplaceActorPlantsAsync(int id, UpdateUserActorPlants command, CancellationToken cancellationToken) =>
        procedures.ReplaceActorPlantsAsync(id, NormalizeIds(UserFields.ActorPlantIds, command.ActorPlantIds), cancellationToken);

    private static string? NormalizeEmail(FieldErrors errors, string? email)
    {
        var normalized = errors.OptionalMax(UserFields.Email, email, UserLimits.Email, "L'email può avere al massimo 200 caratteri.");
        if (normalized is not null && !IsEmail(normalized))
        {
            errors.Add(UserFields.Email, "L'email non è in un formato valido.");
        }

        return normalized;
    }

    private static IReadOnlyList<int> NormalizeIds(string field, IReadOnlyList<int>? ids)
    {
        var errors = new FieldErrors();
        if (ids is null)
        {
            errors.Add(field, "L'elenco è obbligatorio.");
            errors.ThrowIfAny();
            return [];
        }

        var normalized = new List<int>(ids.Count);
        var seen = new HashSet<int>();
        var duplicates = new List<int>();
        foreach (var id in ids)
        {
            if (id <= 0)
            {
                errors.Add(field, "Ogni elemento deve avere un identificativo valido.");
                continue;
            }

            if (!seen.Add(id))
            {
                duplicates.Add(id);
                continue;
            }

            normalized.Add(id);
        }

        errors.ThrowIfAny();
        if (duplicates.Count > 0)
        {
            var list = string.Join(", ", duplicates);
            throw new RegistryConstraintException(
                duplicates.Count == 1
                    ? $"L'elemento {list} è indicato più di una volta."
                    : $"Questi elementi sono indicati più di una volta: {list}.");
        }

        return normalized;
    }

    private static string RequirePersonalPassword(FieldErrors errors, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            errors.Add(UserFields.Password, "La password è obbligatoria.");
            return "";
        }

        if (password.Length < 8 || password.Length > 22)
        {
            errors.Add(UserFields.Password, "La password deve avere da 8 a 22 caratteri.");
        }

        var hasDigit = false;
        var hasUpper = false;
        var hasSpecial = false;
        foreach (var character in password)
        {
            if (char.IsDigit(character))
            {
                hasDigit = true;
            }
            else if (char.IsUpper(character))
            {
                hasUpper = true;
            }
            else if (!char.IsLetter(character))
            {
                hasSpecial = true;
            }
        }

        if (!hasDigit || !hasUpper || !hasSpecial)
        {
            errors.Add(UserFields.Password, "La password deve contenere almeno un numero, una maiuscola e un carattere speciale.");
        }

        return password;
    }

    private static bool IsEmail(string value)
    {
        var at = value.IndexOf('@');
        if (at <= 0 || at != value.LastIndexOf('@'))
        {
            return false;
        }

        var domain = value[(at + 1)..];
        return domain.Contains('.', StringComparison.Ordinal)
            && !value.Any(char.IsWhiteSpace)
            && !domain.StartsWith('.')
            && !domain.EndsWith('.');
    }
}

internal static class UserFields
{
    public const string UserId = "userId";
    public const string Username = "username";
    public const string Email = "email";
    public const string Password = "password";
    public const string RuleIds = "ruleIds";
    public const string PlantIds = "plantIds";
    public const string ActorIds = "actorIds";
    public const string FlowIds = "flowIds";
    public const string ActorPlantIds = "actorPlantIds";
}

internal static class UserLimits
{
    public const int UserId = 25;
    public const int Username = 100;
    public const int Email = 200;
    public const int Password = 255;
}
