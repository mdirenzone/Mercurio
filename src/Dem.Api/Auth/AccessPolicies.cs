using System.Security.Claims;

namespace Dem.Api.Auth;

public static class AccessPolicies
{
    public static TBuilder RequireConfiguration<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.Require(FlowAccess.CanConfigure);

    public static TBuilder RequireUserManagement<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.Require(FlowAccess.CanManageUsers);

    private static TBuilder Require<TBuilder>(this TBuilder builder, Func<ClaimsPrincipal, bool> allowed)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => allowed(context.User)));
}
