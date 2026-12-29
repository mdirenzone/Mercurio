using System.Net;
using System.Net.Http.Headers;
using Dem.Api.Auth;
using Dem.Infrastructure.Oracle.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dem.Api.Tests;

public sealed class MonitoringAccessTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public MonitoringAccessTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:ConnectionString"] = "",
                ["Oracle:ConnectionString"] = "",
            })));
    }

    public static TheoryData<string> Paths =>
    [
        "/api/monitoring/status",
        "/api/monitoring/tree",
        "/api/monitoring/grid?companyId=1",
        "/api/monitoring/transmissions?companyId=1&day=2026-12-17&hour=12",
        "/api/monitoring/transmissions/1",
        "/api/monitoring/transmissions/1/host-errors",
    ];

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task OnlyTheFourRolesReachTheData(string path)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await Get(path, null));
        Assert.Equal(HttpStatusCode.Forbidden, await Get(path, []));
        Assert.Equal(HttpStatusCode.Forbidden, await Get(path, ["Manager", "User"]));

        // Il ruolo passa: ci si ferma solo perché nei test Oracle non è configurato.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Get(path, ["ADMINISTRATOR"]));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Get(path, ["LocalAdmin"]));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Get(path, ["OPERATOR"]));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Get(path, ["CUSTOMER"]));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Get(path, ["OPERATOR", "ADMINISTRATOR"]));
    }

    [Theory]
    [InlineData("/api/monitoring/grid")]
    [InlineData("/api/monitoring/transmissions?day=2026-12-17&hour=12")]
    [InlineData("/api/monitoring/transmissions?companyId=1&docKey=")]
    [InlineData("/api/monitoring/transmissions?companyId=1&masterInfo=")]
    [InlineData("/api/monitoring/transmissions?companyId=1&day=2026-12-17&hour=24")]
    [InlineData("/api/monitoring/grid?companyId=1&lastDay=0001-01-01")]
    public async Task IncompleteRequestsAreRejected(string path) =>
        Assert.Equal(HttpStatusCode.BadRequest, await Get(path, ["ADMINISTRATOR"]));

    [Fact]
    public void EveryMonitoringEndpointIsReadOnly()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("/api/monitoring", StringComparison.Ordinal) == true)
            .ToArray();

        Assert.Equal(Paths.Count, endpoints.Length);
        Assert.All(endpoints, endpoint =>
            Assert.Equal(["GET"], endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods));
    }

    private async Task<HttpStatusCode> Get(string path, string[]? roles)
    {
        using var client = _factory.CreateClient();
        if (roles is not null)
        {
            var login = _factory.Services.GetRequiredService<TokenService>()
                .Create(new DirectoryUser(1, "tester", null), remember: false, roles, "[]", "[]");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        }

        using var response = await client.GetAsync(path);
        return response.StatusCode;
    }
}
