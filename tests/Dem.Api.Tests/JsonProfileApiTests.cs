using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dem.Anagrafiche.JsonProfiles;
using Dem.Anagrafiche.Tests;
using Dem.Api.Auth;
using Dem.Infrastructure.Oracle.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dem.Api.Tests;

/// <summary>Giro completo via HTTP, con l'archivio in memoria al posto di Oracle.</summary>
public sealed class JsonProfileApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly MemoryJsonStore _store = new();

    public JsonProfileApiTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:ConnectionString"] = "",
                ["Oracle:ConnectionString"] = "",
            }))
            .ConfigureTestServices(services => services
                .AddSingleton<IJsonProfileStore>(_store)
                .AddSingleton<IJsonContractStore>(_store)));
    }

    [Fact]
    public async Task Profile_IsSavedActivatedCopiedAndReopened()
    {
        using var client = Client();
        var folder = Path.Combine(Root(), "tests", "Dem.Json.Tests", "CasiUscita", "conta");
        var profile = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(folder, "profilo.json")))!;
        using var swagger = new ByteArrayContent(await File.ReadAllBytesAsync(Path.Combine(Root(), "JSON Mercurio - File di esempio", "Swagger", "Flowtique_StockmoverAPI_Codetex_V1.json")));

        var contract = (await Read(await client.PostAsync("/api/json-contracts?name=Prova", swagger)))["id"]!.GetValue<int>();
        var schemas = (await Read(await client.GetAsync($"/api/json-contracts/{contract}/schemas")))["schemas"]!.AsArray();
        var schema = schemas.Select(item => item!["path"]!.GetValue<string>()).Single(path => path.EndsWith("CreateResourceRequestInboundReceipts", StringComparison.Ordinal));

        var created = await Read(await client.PostAsJsonAsync("/api/json-profiles", new { name = "Conta", direction = 2, profile, contractId = contract, contractSchema = schema }));
        var id = created["id"]!.GetValue<int>();
        Assert.Empty(created["problems"]!.AsArray());
        Assert.Empty(created["warnings"]!.AsArray());
        var withoutContract = await Read(await client.PostAsJsonAsync("/api/json-profiles/check", new { direction = 2, profile }));
        Assert.Empty(withoutContract["problems"]!.AsArray());
        Assert.Single(withoutContract["warnings"]!.AsArray());
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"/api/json-profiles/{id}/draft/activate", new { revision = created["revision"]!.GetValue<long>() })).StatusCode);

        var copy = await Read(await client.PostAsJsonAsync($"/api/json-profiles/{id}/clone", new { }));
        var reopened = await Read(await client.GetAsync($"/api/json-profiles/{copy["id"]}/versions/1"));

        // La forma salvata riporta anche i valori predefiniti: il confronto va fatto a parità di forma.
        Assert.Equal(JsonProfileRules.Normalize(JsonDirection.Tx, profile.ToJsonString()), JsonProfileRules.Normalize(JsonDirection.Tx, reopened["profile"]!.ToJsonString()));
        Assert.Equal("B", reopened["version"]!["state"]!.GetValue<string>());
        Assert.Equal(2, (await Read(await client.GetAsync("/api/json-profiles"))).AsArray().Count);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/json-contracts/{contract}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/json-profiles/{id}")).StatusCode);
    }

    [Fact]
    public async Task Errors_HaveTheUsualForm()
    {
        using var client = Client();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/json-profiles/99")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/json-contracts/99/schemas")).StatusCode);

        var invalid = await client.PostAsJsonAsync("/api/json-profiles", new { name = "x", direction = 1, profile = new { campo = 1 } });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.NotNull(JsonNode.Parse(await invalid.Content.ReadAsStringAsync())!["errors"]!["profile"]);

        var check = await Read(await client.PostAsJsonAsync("/api/json-profiles/check", new { direction = 1, profile = new { name = "p", rows = Array.Empty<int>(), fields = Array.Empty<int>(), csv = new { } } }));
        Assert.Equal(3, check["problems"]!.AsArray().Count);
        Assert.Empty((await Read(await client.GetAsync("/api/json-profiles"))).AsArray());
    }

    [Fact]
    public async Task OversizedContract_IsRefused()
    {
        using var client = Client();
        using var content = new ByteArrayContent(new byte[JsonProfileLimits.ContractBytes + 1]);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/json-contracts", content)).StatusCode);
    }

    private static async Task<JsonNode> Read(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, response.StatusCode + " " + text);
        return JsonNode.Parse(text)!;
    }

    private HttpClient Client()
    {
        var client = _factory.CreateClient();
        var login = _factory.Services.GetRequiredService<TokenService>().Create(new DirectoryUser(1, "tester", null), remember: false, ["LOCALADMIN"], "[]", "[]");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return client;
    }

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "Dem.slnx")))
        {
            folder = folder.Parent;
        }

        return folder.FullName;
    }
}
