using System.Security.Claims;
using System.Text.Json;

namespace Dem.Api.Auth;

public static class FlowAccess
{
    public static bool IsOperatorOnly(ClaimsPrincipal principal)
    {
        var roles = Roles(principal);
        var operatorRole = roles.Any(role => role.Equals("OPERATOR", StringComparison.OrdinalIgnoreCase));
        var admin = roles.Any(role =>
            role.Equals("ADMINISTRATOR", StringComparison.OrdinalIgnoreCase)
            || role.Equals("LOCALADMIN", StringComparison.OrdinalIgnoreCase));
        return operatorRole && !admin;
    }

    public static int? UserId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(value, out var id) ? id : null;
    }

    public static int? OperatorScope(ClaimsPrincipal principal) =>
        IsOperatorOnly(principal) ? UserId(principal) ?? 0 : null;

    private static IEnumerable<string> Roles(ClaimsPrincipal principal)
    {
        var raw = principal.FindFirst("Roles")?.Value;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(raw) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
