using System.Text;

namespace Dem.Json.Tests;

public sealed class ContractTests
{
    private const string Prefix = "/components/schemas/";

    [Theory]
    // Stesso esito del confronto fatto a mano nell'analisi (docs/analisi-integrazione-json.md, 3.3): conformi solo le conte.
    [InlineData("ImportazioneBolla.json", "FetchedResourceResponseInboundShipments", false)]
    [InlineData("Caricato.json", "CreateResourceRequestInboundReceipts", false)]
    [InlineData("ControllatoContaParziale.json", "CreateResourceRequestInboundReceipts", true)]
    [InlineData("ControllatoContaTotale.json", "CreateResourceRequestInboundReceipts", true)]
    [InlineData("Spedito.json", "CreateResourceRequestInternalMovements", false)]
    [InlineData("FatturatoDistinta.json", "CreateResourceRequestServiceInvoices", false)]
    [InlineData("FatturatoDocItem.json", "CreateResourceRequestServiceInvoices", false)]
    public void RealContract_JudgesTheExamples(string file, string schema, bool originalIsValid)
    {
        var contract = JsonContract.Load(File.ReadAllBytes(Path.Combine(TestFiles.Root, "JSON Mercurio - File di esempio", "Swagger", "Flowtique_StockmoverAPI_Codetex_V1.json")), Prefix + schema);
        var folder = Path.Combine(TestFiles.Root, "JSON Mercurio - File di esempio");

        Assert.Equal(originalIsValid, contract.Validate(File.ReadAllBytes(Path.Combine(folder, file))).Count == 0);
        Assert.Equal([], contract.Validate(File.ReadAllBytes(Path.Combine(folder, "Conformi allo swagger", file))).Select(error => error.Location + " " + error.Message));
    }

    [Theory]
    [InlineData("""{"id":1}""", null)]
    [InlineData("""{"id":1,"nome":null,"data":"2026-02-28","ora":"2026-02-28T10:00:00Z","righe":[{"tipo":"a","a":1}],"extra":{"x":"y"}}""", null)]
    [InlineData("""{}""", "/id")]
    [InlineData("""{"id":1.5}""", "/id")]
    [InlineData("""{"id":"1"}""", "/id")]
    [InlineData("""{"id":0}""", "/id")]
    [InlineData("""{"id":11}""", "/id")]
    [InlineData("""{"id":10}""", "/id")]
    [InlineData("""{"id":null}""", "/id")]
    [InlineData("""{"id":1,"nome":"abcdef"}""", "/nome")]
    [InlineData("""{"id":1,"nome":"ab1"}""", "/nome")]
    [InlineData("""{"id":1,"data":"2026-02-30"}""", "/data")]
    [InlineData("""{"id":1,"data":"28/02/2026"}""", "/data")]
    [InlineData("""{"id":1,"ora":"2026-02-28T10:00:00"}""", "/ora")]
    [InlineData("""{"id":1,"righe":[]}""", "/righe")]
    [InlineData("""{"id":1,"righe":[{"tipo":"a","a":1},{"tipo":"c","a":1}]}""", "/righe/1/tipo")]
    [InlineData("""{"id":1,"righe":[{"tipo":"a"}]}""", "/righe/0/a")]
    [InlineData("""{"id":1,"righe":[{"tipo":"a","a":1,"b":1}]}""", "/righe/0")]
    [InlineData("""{"id":1,"nmoe":"x"}""", "/nmoe")]
    [InlineData("""{"id":1,"extra":{"x":1}}""", "/extra/x")]
    [InlineData("""[]""", "/")]
    public void Rules_AreEnforced(string json, string? location)
    {
        const string schema = """
            {"s":{"allOf":[{"type":"object","required":["id"],"properties":{"id":{"type":"integer","minimum":1,"maximum":10,"exclusiveMaximum":true}}},
              {"properties":{"nome":{"type":"string","nullable":true,"maxLength":5,"pattern":"^[a-z]+$"},"data":{"type":"string","format":"date"},"ora":{"type":"string","format":"date-time"},
                "righe":{"type":"array","minItems":1,"items":{"$ref":"#/riga"}},"extra":{"type":"object","additionalProperties":{"type":"string"}}}}]},
             "riga":{"type":"object","required":["tipo"],"properties":{"tipo":{"type":"string","enum":["a","b"]},"a":{"type":"number"},"b":{"type":"number"}},
               "oneOf":[{"required":["a"]},{"required":["b"]}]}}
            """;

        var errors = JsonContract.Load(Encoding.UTF8.GetBytes(schema), "/s").Validate(Encoding.UTF8.GetBytes(json));

        Assert.Equal(location is null ? [] : new[] { location }, errors.Select(error => error.Location).Distinct());
    }

    [Theory]
    [InlineData("""{"s":{"type":"object","uniqueItems":true}}""", "uniqueItems")]
    [InlineData("""{"s":{"type":["string","null"]}}""", "type")]
    [InlineData("""{"s":{"type":"number","exclusiveMinimum":3}}""", "exclusiveMinimum")]
    [InlineData("""{"s":{"properties":{"a":{"items":{"multipleOf":2}}}}}""", "multipleOf")]
    [InlineData("""{"s":{"$ref":"#/manca"}}""", "#/manca")]
    [InlineData("""{"s":{"$ref":"altro.json#/x"}}""", "altro.json")]
    [InlineData("""{"s":{"type":"string","pattern":"("}}""", "espressione")]
    [InlineData("""{"altro":{}}""", "/s")]
    [InlineData("""{"s":{"type":"array","minItems":"x"}}""", "minItems")]
    [InlineData("""{"s":{"type":"string","format":"ipv4"}}""", "ipv4")]
    [InlineData("""{"s":{"$ref":"#/t"},"t":{"allOf":[{"$ref":"#/s"}]}}""", "senza fine")]
    [InlineData("""{"s":{"properties":{"a":{"$ref":"#/t"}}},"t":{"oneOf":[{"$ref":"#/t"}]}}""", "senza fine")]
    public void UnsupportedContract_IsRefusedInsteadOfHalfChecked(string document, string expected) =>
        Assert.Contains(expected, Assert.Throws<InvalidContractException>(() => JsonContract.Load(Encoding.UTF8.GetBytes(document), "/s")).Message, StringComparison.Ordinal);

    [Fact]
    public void RecursiveContract_WorksOnFiniteDocuments()
    {
        var contract = JsonContract.Load("""{"s":{"type":"object","properties":{"figli":{"type":"array","items":{"$ref":"#/s"}}}}}"""u8.ToArray(), "/s");

        Assert.Empty(contract.Validate("""{"figli":[{"figli":[]},{}]}"""u8.ToArray()));
        Assert.Equal("/figli/0/figli", Assert.Single(contract.Validate("""{"figli":[{"figli":1}]}"""u8.ToArray())).Location);
    }

    [Theory]
    [InlineData("string", "email", "\"a@b.it\"", "\"a@\"")]
    [InlineData("string", "email", "\"a@b.it\"", "\"a b@c.it\"")]
    [InlineData("string", "uuid", "\"0f8fad5b-d9cb-469f-a165-70867728950e\"", "\"0f8fad5b\"")]
    [InlineData("string", "uri", "\"https://esempio.it/a\"", "\"esempio\"")]
    [InlineData("integer", "int32", "2147483647", "2147483648")]
    [InlineData("integer", "int64", "-9223372036854775808", "9223372036854775808")]
    public void Format_IsChecked(string type, string format, string valid, string invalid)
    {
        var contract = JsonContract.Load(Encoding.UTF8.GetBytes($$"""{"s":{"properties":{"a":{"type":"{{type}}","format":"{{format}}"} } } }"""), "/s");

        Assert.Empty(contract.Validate(Encoding.UTF8.GetBytes("{\"a\":" + valid + "}")));
        Assert.Equal("/a", Assert.Single(contract.Validate(Encoding.UTF8.GetBytes("{\"a\":" + invalid + "}"))).Location);
    }

    [Fact]
    public void DeepDocument_IsCheckedToTheEnd()
    {
        var contract = JsonContract.Load("""{"s":{"allOf":[{"$ref":"#/t"}]},"t":{"allOf":[{"type":"object","properties":{"f":{"$ref":"#/s"}}}]}}"""u8.ToArray(), "/s");
        var deep = string.Concat(Enumerable.Repeat("{\"f\":", 60)) + "VALORE" + new string('}', 60);

        Assert.Empty(contract.Validate(Encoding.UTF8.GetBytes(deep.Replace("VALORE", "{}", StringComparison.Ordinal))));
        Assert.Single(contract.Validate(Encoding.UTF8.GetBytes(deep.Replace("VALORE", "1", StringComparison.Ordinal))));
    }

    [Theory]
    [InlineData("""{"type":"string","maxLength":1}""", "e\u0301", false)]
    [InlineData("""{"type":"string","maxLength":1}""", "😀", true)]
    [InlineData("""{"type":"string","pattern":"^\\d$"}""", "٣", false)]
    public void Text_IsMeasuredAsTheStandardRequires(string rule, string text, bool valid)
    {
        var contract = JsonContract.Load(Encoding.UTF8.GetBytes("{\"s\":{\"type\":\"object\",\"properties\":{\"a\":" + rule + "}}}"), "/s");

        Assert.Equal(valid, contract.Validate(Encoding.UTF8.GetBytes("{\"a\":\"" + text + "\"}")).Count == 0);
    }

    [Fact]
    public void DocumentAgainstTheContract_IsNotDelivered()
    {
        // Senza unità di misura il JSON si costruisce, ma il contratto lo rifiuta.
        var profile = TestFiles.OutputProfile("spedito");
        var text = JsonProfileSerializer.Serialize(profile).Replace("\"quantityUom\"", "\"quantityUm\"", StringComparison.Ordinal);

        var result = OutputCaseTests.Convert("spedito", "ddt.csv", JsonProfileSerializer.DeserializeOutput(text));

        Assert.Equal(ConversionStatus.Rejected, result.Status);
        Assert.Null(result.Json);
        Assert.Contains(result.Errors, error => error.Location == "/item/lines/0/quantityUom");
    }
}
