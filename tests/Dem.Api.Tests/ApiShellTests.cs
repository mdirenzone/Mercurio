using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Dem.Api.Tests;

public sealed class ApiShellTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiShellTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_DoesNotExposeCredentials()
    {
        var client = CreateClient(mockLogin: false);
        var response = await client.GetAsync("/api/health");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("non configurato", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("User Id", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Companies_WithoutToken_ReturnsUnauthorized()
    {
        var client = CreateClient(mockLogin: true);
        var response = await client.GetAsync("/api/companies");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Companies_WithoutOracle_ReturnsConfiguredMessageWithoutStack()
    {
        var client = await CreateAuthenticatedClient();
        var response = await client.GetAsync("/api/companies");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("MERCURIO", body, StringComparison.Ordinal);
        Assert.DoesNotContain("StackTrace", body, StringComparison.Ordinal);
        Assert.DoesNotContain("at Dem.", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateCompany_RejectsBlankFieldsBeforeAnyProcedure()
    {
        var client = await CreateAuthenticatedClient();
        var response = await client.PostAsJsonAsync(
            "/api/companies",
            new { code = " ", description = "", active = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.TryGetProperty("errors", out var errors));
        Assert.True(errors.TryGetProperty("code", out _));
        Assert.True(errors.TryGetProperty("description", out _));
    }

    [Fact]
    public async Task Login_RejectsEmptyCredentials()
    {
        var client = CreateClient(mockLogin: true);
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { userName = " ", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(document.RootElement.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task Login_Mock_ReturnsTokenWithoutEchoingPassword()
    {
        var client = CreateClient(mockLogin: true);
        const string password = "segreto-non-in-risposta";
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { userName = "ada", password, remember = true });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(password, body, StringComparison.Ordinal);

        using var document = JsonDocument.Parse(body);
        Assert.True(document.RootElement.GetProperty("success").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("token").GetString()));
        Assert.Equal("ada", document.RootElement.GetProperty("userName").GetString());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("expiration").GetString()));
    }

    [Fact]
    public async Task Login_WithoutIdentityStore_DoesNotAcceptCredentials()
    {
        var client = CreateClient(mockLogin: false);
        const string password = "segreto-non-in-risposta";
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { userName = "ada", password, remember = false });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("non configurato", body, StringComparison.Ordinal);
        Assert.DoesNotContain(password, body, StringComparison.Ordinal);
    }

    private HttpClient CreateClient(bool mockLogin)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:UseMockLogin"] = mockLogin ? "true" : "false",
                    ["Auth:ConnectionString"] = "",
                    ["Oracle:ConnectionString"] = "",
                });
            });
        }).CreateClient();
    }

    private async Task<HttpClient> CreateAuthenticatedClient()
    {
        var client = CreateClient(mockLogin: true);
        var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { userName = "tester", password = "tester", remember = false });
        login.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = document.RootElement.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
