using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dem.Infrastructure.Oracle.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dem.Api.Tests;

public sealed class LoginRolesTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly IdentitySignInResult Company =
        IdentitySignInResult.Success(new DirectoryUser(900, "ada", "Ada"), ["Administrator", "Manager"], "[]", "[]");

    [Fact]
    public async Task CompanyLogin_UsesMercurioRulesAndUserId()
    {
        var (status, token) = await Login(Company, Profile("ADMINISTRATOR"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""["ADMINISTRATOR"]""", Claim(token, "Roles"));
        Assert.Equal("7", Claim(token, "nameid"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Monitoring(token));
    }

    [Fact]
    public async Task CompanyLogin_OperatorKeepsItsLimits()
    {
        var (_, token) = await Login(Company, Profile("OPERATOR"));

        Assert.Equal("""["OPERATOR"]""", Claim(token, "Roles"));
        Assert.Equal("7", Claim(token, "nameid"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Monitoring(token));
    }

    [Fact]
    public async Task CompanyLogin_WithoutMercurioUserIgnoresTheOtherApplicationRoles()
    {
        var (status, token) = await Login(Company, IdentitySignInResult.Failed("assente"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("[]", Claim(token, "Roles"));
        Assert.Equal(HttpStatusCode.Forbidden, await Monitoring(token));
    }

    [Fact]
    public async Task CompanyLogin_WithoutMercurioUserCannotSetAnotherUsersPassword()
    {
        var (_, token) = await Login(Company, IdentitySignInResult.Failed("assente"));

        Assert.Equal("0", Claim(token, "nameid"));
        // Respinta prima di arrivare all'archivio, che nei test risponderebbe 503.
        Assert.Equal(HttpStatusCode.BadRequest, await SetPassword(token));
    }

    [Fact]
    public async Task CompanyLogin_WithMercurioUserReachesItsOwnRecord()
    {
        var (_, token) = await Login(Company, Profile("OPERATOR"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await SetPassword(token));
    }

    [Fact]
    public async Task CompanyLogin_StopsWhenRulesAreUnreadable()
    {
        var (status, token) = await Login(Company, IdentitySignInResult.Unavailable("Regole utente non leggibili."));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        Assert.Null(token);
    }

    [Fact]
    public async Task MercurioProfile_NeverReplacesAFailedPassword()
    {
        var (status, token) = await Login(IdentitySignInResult.Failed("Credenziali non valide."), Profile("ADMINISTRATOR"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Null(token);
    }

    private static IdentitySignInResult Profile(string role) =>
        IdentitySignInResult.Success(new DirectoryUser(7, "ADA", "Ada"), [role], "[]", "[]");

    private static string Claim(string? token, string type) =>
        new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.First(claim => claim.Type == type).Value;

    private async Task<(HttpStatusCode Status, string? Token)> Login(IdentitySignInResult directory, IdentitySignInResult profile)
    {
        using var client = Client(directory, profile);
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { userName = "ada", password = "prova", remember = false });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (response.StatusCode, body.RootElement.TryGetProperty("token", out var token) ? token.GetString() : null);
    }

    private async Task<HttpStatusCode> Monitoring(string? token)
    {
        using var client = Client(Company, Profile("CUSTOMER"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.GetAsync("/api/monitoring/tree");
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> SetPassword(string? token)
    {
        using var client = Client(Company, Profile("CUSTOMER"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.PostAsJsonAsync("/api/auth/password", new { password = "Prova-2026" });
        return response.StatusCode;
    }

    private HttpClient Client(IdentitySignInResult directory, IdentitySignInResult profile) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:UseMockLogin"] = "false",
                ["Auth:ConnectionString"] = "",
                ["Oracle:ConnectionString"] = "",
            }));
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IIdentityDirectory>(new FakeDirectory(directory));
                services.AddSingleton<IMercurioUserSignIn>(new FakeMercurio(profile));
            });
        }).CreateClient();

    private sealed class FakeDirectory(IdentitySignInResult result) : IIdentityDirectory
    {
        public Task<IdentitySignInResult> PasswordSignInAsync(string userName, string password, CancellationToken cancellationToken) =>
            Task.FromResult(result);
    }

    private sealed class FakeMercurio(IdentitySignInResult profile) : IMercurioUserSignIn
    {
        public Task<IdentitySignInResult?> TryPasswordAsync(string userName, string password, CancellationToken cancellationToken) =>
            Task.FromResult<IdentitySignInResult?>(null);

        public Task<IdentitySignInResult> FindProfileAsync(string userName, CancellationToken cancellationToken) =>
            Task.FromResult(profile);
    }
}
