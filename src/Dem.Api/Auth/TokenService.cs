using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Dem.Infrastructure.Oracle.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Dem.Api.Auth;

public sealed class TokenService(IOptions<JwtSettings> jwtOptions)
{
    private readonly JwtSettings _jwt = jwtOptions.Value;

    public LoginResponse Create(
        DirectoryUser user,
        bool remember,
        IReadOnlyList<string> roles,
        string policiesJson,
        string contextsJson,
        bool mustChangePassword = false)
    {
        var (token, expires) = Write(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.UniqueName, user.UserName),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim("BusinessName", user.BusinessName ?? string.Empty),
                new Claim("Policies", policiesJson),
                new Claim("Contexts", contextsJson),
                new Claim("Roles", JsonSerializer.Serialize(roles)),
            ],
            remember);

        return new LoginResponse
        {
            Success = true,
            Token = token,
            Expiration = expires,
            UserName = user.UserName,
            BusinessName = user.BusinessName,
            MustChangePassword = mustChangePassword,
        };
    }

    public LoginResponse CreateMock(string userName, bool remember)
    {
        var displayName = string.IsNullOrWhiteSpace(userName) ? "mock.user" : userName.Trim();
        var (token, expires) = Write(
            [
                new Claim(ClaimTypes.NameIdentifier, "mock-user"),
                new Claim(JwtRegisteredClaimNames.UniqueName, displayName),
                new Claim(ClaimTypes.Name, displayName),
                new Claim("BusinessName", "DEM"),
                new Claim("Policies", "[]"),
                new Claim("Contexts", "[]"),
                new Claim("Roles", "[]"),
            ],
            remember);

        return new LoginResponse
        {
            Success = true,
            Token = token,
            Expiration = expires,
            UserName = displayName,
            BusinessName = "DEM",
        };
    }

    private (string Token, DateTime Expires) Write(IEnumerable<Claim> claims, bool remember)
    {
        if (string.IsNullOrWhiteSpace(_jwt.SecretKey))
        {
            throw new InvalidOperationException("JwtSettings:SecretKey is missing.");
        }

        var expires = remember
            ? DateTime.UtcNow.Date.AddDays(1)
            : DateTime.UtcNow.AddMinutes(_jwt.ExpiryMinutes > 0 ? _jwt.ExpiryMinutes : 60);

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            IssuedAt = DateTime.UtcNow,
            Expires = expires,
            Issuer = string.IsNullOrWhiteSpace(_jwt.Issuer) ? "CdtxConnect" : _jwt.Issuer,
            Audience = string.IsNullOrWhiteSpace(_jwt.Audience) ? "CdtxConnectUsers" : _jwt.Audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.ASCII.GetBytes(_jwt.SecretKey)),
                SecurityAlgorithms.HmacSha256Signature),
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(descriptor);
        return (handler.WriteToken(token), token.ValidTo);
    }
}
