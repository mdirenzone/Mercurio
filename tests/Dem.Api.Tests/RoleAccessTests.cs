using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Dem.Api.Auth;
using Dem.Infrastructure.Oracle.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dem.Api.Tests;

public sealed class RoleAccessTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public RoleAccessTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:ConnectionString"] = "",
                ["Oracle:ConnectionString"] = "",
            })));
    }

    [Fact]
    public async Task EveryUserManagementEndpointIsForAdministratorOnly()
    {
        var calls = Calls();
        Assert.True(calls.Length >= 15, $"Trovati solo {calls.Length} endpoint.");

        foreach (var (method, path) in calls)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await Send(method, path, null));
            foreach (var roles in new string[][] { [], ["OPERATOR"], ["CUSTOMER"], ["LOCALADMIN"], ["LOCALADMIN", "OPERATOR"] })
            {
                var status = await Send(method, path, roles);
                Assert.True(status == HttpStatusCode.Forbidden, $"{method} {path} con [{string.Join(',', roles)}]: {status}");
            }

            // Corpo vuoto: l'Administrator passa il controllo e si ferma dopo, sui dati o su Oracle non configurato.
            var allowed = await Send(method, path, ["Administrator"]);
            Assert.True(
                allowed is HttpStatusCode.BadRequest or HttpStatusCode.ServiceUnavailable or HttpStatusCode.UnprocessableEntity,
                $"{method} {path} con Administrator: {allowed}");
        }
    }

    [Fact]
    public async Task ConfigurationIsForAdministratorAndLocalAdminOnly()
    {
        var calls = ConfigurationCalls();
        Assert.True(calls.Length >= 50, $"Trovati solo {calls.Length} endpoint.");

        await Task.WhenAll(calls.Select(async call =>
        {
            var (method, path) = call;
            Assert.Equal(HttpStatusCode.Unauthorized, await Send(method, path, null));
            foreach (var roles in new string[][] { [], ["OPERATOR"], ["CUSTOMER"], ["OPERATOR", "CUSTOMER"] })
            {
                var status = await Send(method, path, roles);
                Assert.True(status == HttpStatusCode.Forbidden, $"{method} {path} con [{string.Join(',', roles)}]: {status}");
            }
        }));

        foreach (var path in new[] { "/api/companies", "/api/flows", "/api/schemas", "/api/configurations" })
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await Send("GET", path, ["ADMINISTRATOR"]));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await Send("GET", path, ["LOCALADMIN"]));
        }
    }

    [Fact]
    public void EveryEndpointIsClassified()
    {
        // Un endpoint nuovo deve dichiarare chi può usarlo: qui restano solo quelli aperti di proposito.
        var open = Endpoints()
            .Where(item => item.Path.StartsWith("/api/", StringComparison.Ordinal))
            .Where(item => item.Endpoint.Metadata.GetMetadata<AuthorizationPolicy>() is null)
            .Select(item => item.Path)
            .Distinct()
            .Order()
            .ToArray();

        Assert.Equal(["/api/auth/login", "/api/auth/password", "/api/health", "/api/options/status"], open);
    }

    [Fact]
    public async Task EveryoneCanStillSetTheirOwnFirstPassword() =>
        Assert.NotEqual(HttpStatusCode.Forbidden, await Send("POST", "/api/auth/password", ["OPERATOR"]));

    private (string Method, string Path)[] Calls() => Matching("^/api/(users|rules|options/users)(/|$)");

    private (string Method, string Path)[] ConfigurationCalls() =>
        Matching("^/api/(?!users|rules|options/(users|status)|auth|health|monitoring)");

    private (string Method, string Path)[] Matching(string pattern) =>
        Endpoints()
            .Where(item => Regex.IsMatch(item.Path, pattern))
            .SelectMany(item => item.Endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                .Select(method => (method, Regex.Replace(item.Path, @"\{[^}]+\}", "1"))))
            .ToArray();

    private IEnumerable<(RouteEndpoint Endpoint, string Path)> Endpoints() =>
        _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => (endpoint, "/" + endpoint.RoutePattern.RawText!.Trim('/')));

    private async Task<HttpStatusCode> Send(string method, string path, string[]? roles)
    {
        using var client = _factory.CreateClient();
        if (roles is not null)
        {
            var login = _factory.Services.GetRequiredService<TokenService>()
                .Create(new DirectoryUser(1, "tester", null), remember: false, roles, "[]", "[]");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        }

        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
