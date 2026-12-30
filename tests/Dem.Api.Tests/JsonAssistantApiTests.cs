using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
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

/// <summary>Le chiamate della procedura guidata, dal file di esempio al profilo attivo.</summary>
public sealed class JsonAssistantApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly MemoryJsonStore _store = new();

    public JsonAssistantApiTests(WebApplicationFactory<Program> factory)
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
    public async Task ChosenCandidates_BecomeAWorkingProfile()
    {
        using var client = Client("LOCALADMIN");
        object[] files = [Sample("a.json", """{"n":"D1","righe":[{"cod":"X","qta":"1.200,50"},{"cod":"Y","qta":"3"}]}""")];

        var first = await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/documents", new { files }));
        var rows = first["analysis"]!["structures"]!.AsArray().Single(item => item!["suggested"]!.GetValue<bool>())!["rows"]!;
        Assert.Equal("/righe", rows[0]!["list"]!.GetValue<string>());

        var second = await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/documents", new { files, rows, fields = new[] { new { name = "BAU_COD", type = "text" }, new { name = "QTA", type = "number" } } }));
        var candidates = second["analysis"]!["candidates"]!.AsArray();
        var quantity = second["proposals"]![1]!;
        Assert.Equal("name", quantity["reason"]!.GetValue<string>());
        Assert.Equal("/qta", candidates[quantity["chosen"]!.GetValue<int>()]!["source"]!["path"]!.GetValue<string>());

        // Ciò che arriva dall'analisi si rimanda così com'è, valori nulli compresi.
        var profile = new JsonObject
        {
            ["name"] = "p",
            ["rows"] = rows.DeepClone(),
            ["fields"] = new JsonArray(
                new JsonObject { ["name"] = "COD", ["sources"] = new JsonArray(candidates.Single(item => item!["source"]!["path"]!.GetValue<string>() == "/cod")!["source"]!.DeepClone()) },
                new JsonObject { ["name"] = "QTA", ["type"] = "number", ["inputDecimalSeparator"] = ",", ["inputThousandSeparator"] = ".", ["sources"] = new JsonArray(candidates[quantity["chosen"]!.GetValue<int>()]!["source"]!.DeepClone()) }),
            ["csv"] = new JsonObject(),
            ["key"] = second["analysis"]!["keys"]!.AsArray().Single(item => item!["source"]!["path"]!.GetValue<string>() == "/n")!["source"]!.DeepClone(),
            ["fileName"] = "b_[key].csv",
        };
        var preview = await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/documents/preview", new { profile, files }));
        var file = preview["files"]![0]!;
        Assert.Equal("converted", file["status"]!.GetValue<string>());
        Assert.Equal("b_D1.csv", file["fileName"]!.GetValue<string>());
        Assert.Equal("COD;QTA\r\nX;1200,5\r\nY;3\r\n", Encoding.UTF8.GetString(Convert.FromBase64String(file["csv"]!.GetValue<string>())));

        var draft = await Read(await client.PostAsJsonAsync("/api/json-profiles", new { name = "Primo", direction = 1, profile }));
        Assert.Empty(draft["problems"]!.AsArray());
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync($"/api/json-profiles/{draft["id"]}/draft/activate", new { revision = draft["revision"]!.GetValue<long>() })).StatusCode);

        // Un profilo attivo insegna gli abbinamenti, anche quando il nome da solo non basterebbe.
        var third = await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/documents", new { files, rows, fields = new[] { new { name = "cod", type = "text" } } }));
        Assert.Equal("known", third["proposals"]![0]!["reason"]!.GetValue<string>());
        Assert.Equal("Primo", third["proposals"]![0]!["detail"]!.GetValue<string>());
    }

    [Fact]
    public async Task UnusableFiles_AreExplainedOneByOne()
    {
        using var client = Client("LOCALADMIN");

        var result = await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/documents", new { files = new[] { Sample("buono.json", """{"a":1}"""), Sample("rotto.json", "{\n  \"a\": }"), Sample("vuoto.json", "") } }));

        Assert.Null(result["analysis"]);
        Assert.Null(result["files"]![0]!["error"]);
        Assert.Contains("riga 2", result["files"]![1]!["error"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("Il file è vuoto.", result["files"]![2]!["error"]!.GetValue<string>());
    }

    [Fact]
    public async Task WrongRequests_AreRefusedWithAReason()
    {
        using var client = Client("LOCALADMIN");
        object[] files = [Sample("a.json", """{"a":[{"b":1}]}""")];

        foreach (var (path, body) in new (string, object)[]
        {
            ("documents", new { files = Array.Empty<object>() }),
            ("documents", new { files, rows = new[] { new { list = "/altro" } } }),
            ("documents", new { files = new[] { Sample("grande.json", new string(' ', JsonAssistantService.MaxBytes + 1)) } }),
            ("documents/preview", new { files, profile = new { campo = 1 } }),
            ("message", new { format = new { } }),
            ("message/preview", new { csv = Sample("a.csv", "A\n1\n"), profile = new { name = "p" } }),
        })
        {
            var response = await client.PostAsJsonAsync("/api/json-profiles/assistant/" + path, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.NotEmpty(JsonNode.Parse(await response.Content.ReadAsStringAsync())!["errors"]!.AsObject());
        }

        // Un profilo incompleto non è una richiesta sbagliata: l'operatore deve vedere cosa manca.
        var incomplete = await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/documents/preview", new { files, profile = new { name = "p", rows = Array.Empty<object>(), fields = new[] { new { name = "A", required = true } }, csv = new { } } }));
        Assert.Single(incomplete["problems"]!.AsArray());
    }

    [Fact]
    public async Task Message_IsRebuiltFromItsCsv()
    {
        using var client = Client("LOCALADMIN");
        var message = Sample("m.json", """{"doc":"D1","righe":[{"cod":"X","qta":1.5},{"cod":"Y","qta":2}]}""");
        var csv = Sample("m.csv", "DOC;COD;QTA\nD1;X;1,50\nD1;Y;2,00\n");

        var analysis = await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/message", new { message, csv, format = new { } }));
        var profile = new { name = "p", csv = new { }, root = analysis["root"], keyColumn = "DOC" };
        var preview = (await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/message/preview", new { profile, csv, message })))["preview"]!;

        Assert.Equal("converted", preview["status"]!.GetValue<string>());
        Assert.Empty(preview["differences"]!.AsArray());
        Assert.Empty(preview["unusedColumns"]!.AsArray());
        var broken = await Read(await client.PostAsJsonAsync("/api/json-profiles/assistant/message", new { message, csv = Sample("m.csv", "A;B\n1\n"), format = new { } }));
        Assert.NotNull(broken["csvError"]);
    }

    [Fact]
    public async Task Flows_ComeFromTheLinkedSchema()
    {
        using var client = Client("LOCALADMIN");
        _store.Flows.Add(new JsonFlowUse(1, "Bolle", true, "Righe", "/entrata/", "b_*.csv", false));
        var profile = new { name = "p", rows = Array.Empty<object>(), fields = new[] { new { name = "A" } }, csv = new { } };

        var linked = await Read(await client.PostAsJsonAsync("/api/json-profiles", new { name = "Con schema", direction = 1, schemaId = 7, profile }));
        var free = await Read(await client.PostAsJsonAsync("/api/json-profiles", new { name = "Senza schema", direction = 1, profile }));

        Assert.Equal("b_*.csv", (await Read(await client.GetAsync($"/api/json-profiles/{linked["id"]}/flows")))[0]!["fileMask"]!.GetValue<string>());
        Assert.Empty((await Read(await client.GetAsync($"/api/json-profiles/{free["id"]}/flows"))).AsArray());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/json-profiles/99/flows")).StatusCode);
    }

    [Fact]
    public async Task Assistant_IsReservedToAdministrators()
    {
        using var client = Client("CUSTOMER");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/json-profiles/assistant/documents", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/json-profiles/assistant/message", new { })).StatusCode);
    }

    private static object Sample(string name, string text) => new { name, content = Convert.ToBase64String(Encoding.UTF8.GetBytes(text)) };

    private static async Task<JsonNode> Read(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, response.StatusCode + " " + text);
        return JsonNode.Parse(text)!;
    }

    private HttpClient Client(string role)
    {
        var client = _factory.CreateClient();
        var login = _factory.Services.GetRequiredService<TokenService>().Create(new DirectoryUser(1, "tester", null), remember: false, [role], "[]", "[]");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return client;
    }
}
