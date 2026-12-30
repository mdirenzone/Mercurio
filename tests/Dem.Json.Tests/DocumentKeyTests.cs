using System.Text;

namespace Dem.Json.Tests;

public sealed class DocumentKeyTests
{
    private static readonly JsonProfile Inbound = new("p", [], [new FieldRule("V", Default: "1")], new CsvFormat(), Key: new ValueSource(0, "/k"), FileName: "bolla_[key].csv");

    [Theory]
    [InlineData("S01-M01-2026-01-1", "bolla_S01-M01-2026-01-1.csv")]
    [InlineData("A/1", "bolla_A%2F1.csv")]
    [InlineData("A:1", "bolla_A%3A1.csv")]
    [InlineData("A%2F1", "bolla_A%252F1.csv")]
    [InlineData("..\\\\x", "bolla_..%5Cx.csv")]
    [InlineData("è 1", "bolla_%C3%A8%201.csv")]
    public void FileName_IsSafeAndDifferentForEveryKey(string key, string expected)
    {
        var result = TestFiles.Convert(Inbound, "{\"k\":\"" + key + "\"}");

        Assert.Equal(expected, result.FileName);
        Assert.Equal(key.Replace("\\\\", "\\", StringComparison.Ordinal), result.Key);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"k":" "}""")]
    [InlineData("""{"k":[]}""")]
    public void MissingKey_StopsTheDocument(string json)
    {
        var result = TestFiles.Convert(Inbound, json);

        Assert.Equal(ConversionStatus.Rejected, result.Status);
        Assert.Equal("chiave documento", Assert.Single(result.Errors).Field);
        Assert.Null(result.FileName);
    }

    [Fact]
    public void TooLongKey_StopsTheDocument() =>
        Assert.Equal(ConversionStatus.Rejected, TestFiles.Convert(Inbound, "{\"k\":\"" + new string('a', 300) + "\"}").Status);

    [Fact]
    public void RejectedDocument_KeepsItsKey()
    {
        var profile = Inbound with { Fields = [new FieldRule("V", [new ValueSource(0, "/v")], Required: true)] };

        var result = TestFiles.Convert(profile, """{"k":"D1"}""");

        Assert.Equal(ConversionStatus.Rejected, result.Status);
        Assert.Equal("D1", result.Key);
        Assert.Null(result.FileName);
    }

    [Theory]
    [InlineData("bolla.csv")]
    [InlineData("[key]_[key].csv")]
    [InlineData("sub/[key].csv")]
    [InlineData("..\\[key].csv")]
    [InlineData("[key].")]
    public void UnsafePattern_IsRefused(string pattern) =>
        Assert.Contains("nome del file", Assert.Single(Assert.Throws<InvalidProfileException>(() => new JsonToCsvConverter(Inbound with { FileName = pattern })).Errors), StringComparison.Ordinal);

    [Fact]
    public void PatternNeedsAKeyFromTheDocumentLevel()
    {
        Assert.Throws<InvalidProfileException>(() => new JsonToCsvConverter(Inbound with { Key = null }));
        Assert.Throws<InvalidProfileException>(() => new JsonToCsvConverter(Inbound with { Rows = [new RowLevel("/r")], Key = new ValueSource(1, "/k") }));
    }

    [Theory]
    [InlineData("K;V\nD1;1\nD1;2\n", "D1")]
    [InlineData("K;V\nD1;1\nD2;2\n", null)]
    [InlineData("K;V\n;1\n", null)]
    [InlineData("V\n1\n", null)]
    public void OutboundKey_IsTheSameOnEveryRow(string csv, string? expected)
    {
        var root = new RepeatNode([], new ObjectNode([new OutputProperty("v", new ValueNode("V"))]));

        var result = new CsvToJsonConverter(new JsonOutputProfile("p", new CsvFormat(), root, KeyColumn: "K")).Convert(Encoding.UTF8.GetBytes(csv));

        Assert.Equal(expected, result.Key);
        Assert.Equal(expected is not null, result.Json is not null);
    }

    [Fact]
    public void ContractDescription_ListsItsSchemas()
    {
        var description = JsonContract.Describe(File.ReadAllBytes(Path.Combine(TestFiles.Root, "JSON Mercurio - File di esempio", "Swagger", "Flowtique_StockmoverAPI_Codetex_V1.json")));

        Assert.Equal("1.1.1", description.Version);
        Assert.Contains(new ContractSchema("CreateResourceRequestInboundReceipts", "/components/schemas/CreateResourceRequestInboundReceipts"), description.Schemas);
        Assert.Throws<InvalidContractException>(() => JsonContract.Describe("""{"openapi":"3.0.0"}"""u8.ToArray()));
    }
}
