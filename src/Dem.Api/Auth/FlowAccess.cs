using System.Security.Claims;
using System.Text.Json;
using Dem.Anagrafiche.Monitoring;

namespace Dem.Api.Auth;

public static class FlowAccess
{
    public static bool IsOperatorOnly(ClaimsPrincipal principal)
    {
        var roles = Roles(principal);
        var operatorRole = roles.Any(role => role.Equals("OPERATOR", StringComparison.OrdinalIgnoreCase));
        return operatorRole && !roles.Any(IsAdmin);
    }

    /// <summary>Come online: tutti e quattro i ruoli aprono il monitoraggio, Operator e Customer solo sui propri dati.</summary>
    public static bool CanReadMonitoring(ClaimsPrincipal principal)
    {
        var reader = MonitoringReader(principal);
        return reader.Unrestricted || reader.Operator || reader.Customer;
    }

    public static MonitoringReader MonitoringReader(ClaimsPrincipal principal)
    {
        var roles = Roles(principal);
        return new MonitoringReader(
            UserId(principal) ?? 0,
            roles.Any(IsAdmin),
            roles.Any(role => role.Equals("OPERATOR", StringComparison.OrdinalIgnoreCase)),
            roles.Any(role => role.Equals("CUSTOMER", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Come online: Operator e Customer hanno solo Home e monitoraggio, senza Configuration.</summary>
    public static bool CanConfigure(ClaimsPrincipal principal) => Roles(principal).Any(IsAdmin);

    /// <summary>Come online: le anagrafiche di gestione utenti e ruoli sono del solo Administrator, non del LocalAdmin.</summary>
    public static bool CanManageUsers(ClaimsPrincipal principal) => Roles(principal).Any(IsAdministrator);

    public static int? UserId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(value, out var id) ? id : null;
    }

    public static int? OperatorScope(ClaimsPrincipal principal) =>
        IsOperatorOnly(principal) ? UserId(principal) ?? 0 : null;

    private static bool IsAdministrator(string role) => role.Equals("ADMINISTRATOR", StringComparison.OrdinalIgnoreCase);

    private static bool IsAdmin(string role) =>
        IsAdministrator(role)
        || role.Equals("LOCALADMIN", StringComparison.OrdinalIgnoreCase);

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
