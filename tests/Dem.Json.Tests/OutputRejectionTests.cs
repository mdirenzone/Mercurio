using System.Text;
using System.Text.Json.Nodes;

namespace Dem.Json.Tests;

/// <summary>In uscita un errore arriva al cliente: ogni dubbio deve fermare il documento.</summary>
public sealed class OutputRejectionTests
{
    private const string Header = "DOC;PEZZA;MT;NOTA\n";

    private static readonly ObjectNode Root = Object(
        ("doc", new ValueNode("DOC")),
        ("totale", new ValueNode(Sum: "MT", Type: OutputType.Number)),
        ("pezze", new RepeatNode(["PEZZA"], Object(("codice", new ValueNode("PEZZA")), ("metri", new ValueNode("MT", Type: OutputType.Number)), ("nota", new ValueNode("NOTA", Empty: WhenEmpty.Omit))))));

    private static readonly JsonOutputProfile Profile = new("prova", new CsvFormat(), Root);

    [Fact]
    public void ValidDocument_IsWrittenInTheProfileOrder() =>
        Assert.Equal("""{"doc":"D1","totale":4,"pezze":[{"codice":"A","metri":1.5,"nota":"è \"ok\""},{"codice":"B","metri":2.5}]}""", Text(Convert(Header + "D1;A;1,50;è \"ok\"\nD1;B;2,5;\n")));

    [Theory]
    [InlineData("D1;A;1;\nD2;B;1;\n", "DOC", "cambia tra la riga 1")]
    [InlineData("D1;A;1;\nD1;A;1;\n", "PEZZA", "ripete lo stesso elemento della riga 1")]
    [InlineData("D1;A;1;\nD1;;1;\n", "PEZZA", "identifica un elemento")]
    [InlineData("D1;A;1;\nD1;B;;\n", "MT", "manca alla riga 2")]
    [InlineData("D1;A;1.5;\n", "MT", "non è un numero valido")]
    [InlineData("D1;A;dieci;\n", "MT", "non è un numero valido")]
    [InlineData(";A;1;\n", "DOC", "è vuoto")]
    [InlineData("D1;A;1\n", null, "3 colonne invece di 4")]
    [InlineData("D1;A;1;x;y\n", null, "5 colonne invece di 4")]
    [InlineData("D1;A;1;\n\nD1;B;1;\n", null, "1 colonne invece di 4")]
    [InlineData("", null, "non contiene righe")]
    public void WrongRow_StopsTheDocument(string rows, string? field, string message)
    {
        var result = Convert(Header + rows);

        Assert.Equal(ConversionStatus.Rejected, result.Status);
        Assert.Null(result.Json);
        Assert.Contains(result.Errors, error => error.Field == field && error.Message.Contains(message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", "vuoto")]
    [InlineData("DOC;PEZZA;MT\nD1;A;1\n", "colonna manca")]
    [InlineData("DOC;PEZZA;MT;MT\nD1;A;1;1\n", "più volte")]
    public void WrongHeader_StopsTheDocument(string csv, string message) =>
        Assert.Contains(message, Assert.Single(Convert(csv).Errors).Message, StringComparison.Ordinal);

    [Fact]
    public void ChangedLayout_IsNoticedWhenColumnsAreDeclared()
    {
        var profile = Profile with { Columns = ["DOC", "PEZZA", "MT", "NOTA"] };

        Assert.Equal(ConversionStatus.Converted, Convert(Header + "D1;A;1;\n", profile).Status);
        Assert.Contains("tracciato", Assert.Single(Convert("DOC;MT;PEZZA;NOTA\nD1;1;A;\n", profile).Errors).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"D1;A;1;\n", "non vengono chiuse")]
    [InlineData("D\"1;A;1;\n", "punto non ammesso")]
    [InlineData("\"D1\"x;A;1;\n", "dopo le virgolette")]
    public void BrokenQuotes_StopTheDocument(string row, string message)
    {
        var profile = Profile with { Csv = new CsvFormat(Quoting: CsvQuoting.WhenNeeded) };

        Assert.Contains(message, Assert.Single(Convert(Header + row, profile).Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WrongEncoding_StopsTheDocument() =>
        Assert.Contains("codifica", Assert.Single(new CsvToJsonConverter(Profile).Convert(Encoding.Latin1.GetBytes(Header + "D1;A;1;è\n")).Errors).Message, StringComparison.Ordinal);

    [Fact]
    public void ObjectWithoutItsKeyValue_DisappearsWithoutOtherErrors()
    {
        // La data obbligatoria manca, ma manca anche il numero: è un documento assente, non incompleto.
        var root = Object(
            ("doc", new ValueNode("DOC")),
            ("rif", Object(("data", new ValueNode("DATA", Type: OutputType.Date)), ("numero", new ValueNode("NUM", Empty: WhenEmpty.OmitObject)))));
        var profile = new JsonOutputProfile("p", new CsvFormat(), root);

        Assert.Equal("""{"doc":"D1"}""", Text(Convert("DOC;DATA;NUM\nD1;;\n", profile)));
        Assert.Equal("DATA", Assert.Single(Convert("DOC;DATA;NUM\nD1;;7\n", profile).Errors).Field);
    }

    [Fact]
    public void Reference_MustExistAndBeUnique()
    {
        var root = Object(("rif", new ValueNode(Reference: new ReferenceNode("id", ["DOC", "PEZZA"]))));
        var converter = new CsvToJsonConverter(new JsonOutputProfile("p", new CsvFormat(), root));
        var csv = Encoding.UTF8.GetBytes("DOC;PEZZA\nD1;A\n");

        Assert.Contains("Nessun riferimento", Assert.Single(converter.Convert(csv).Errors).Message, StringComparison.Ordinal);
        Assert.Equal("""{"rif":"7"}""", Text(converter.Convert(csv, new ReferenceSet([new("id", ["D1", "A"], "7"), new("id", ["D1", "A"], "7"), new("id", ["D1A", ""], "9")]))));
        Assert.Contains("Più riferimenti", Assert.Single(converter.Convert(csv, new ReferenceSet([new("id", ["D1", "A"], "7"), new("id", ["D1", "A"], "8")])).Errors).Message, StringComparison.Ordinal);
    }

    public static TheoryData<string, OutputNode> InvalidNodes() => new()
    {
        { "una sola origine", new ValueNode() },
        { "una sola origine", new ValueNode("DOC", Constant: "x") },
        { "contatore", new ValueNode(Counter: true) },
        { "somma", new ValueNode(Sum: "MT") },
        { "valore fisso", new ValueNode(Constant: "sì", Type: OutputType.Boolean) },
        { "valore fisso", new ValueNode(Constant: "1,5", Type: OutputType.Number) },
        { "riferimento", new ValueNode(Reference: new ReferenceNode("id", [])) },
        { "non è tra quelle", new ValueNode("ALTRA") },
        { "non è tra quelle", new RepeatNode(["ALTRA"], new ValueNode("DOC")) },
        { "più volte", Object(("a", new ValueNode("DOC")), ("a", new ValueNode("DOC"))) },
        { "formato della data", new ValueNode("DOC", Type: OutputType.Date, InputDateFormats: []) }
    };

    [Theory]
    [MemberData(nameof(InvalidNodes))]
    public void InvalidProfile_IsRefusedBeforeUse(string expected, OutputNode node)
    {
        var profile = new JsonOutputProfile("p", new CsvFormat(), Object(("x", node)), ["DOC", "MT"]);

        Assert.Contains(expected, Assert.Single(Assert.Throws<InvalidProfileException>(() => new CsvToJsonConverter(profile)).Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void NodeKind_MayFollowOtherProperties()
    {
        const string text = """{"name":"p","csv":{},"root":{"properties":[{"name":"a","value":{"constant":"1","kind":"value"}}],"kind":"object"}}""";

        Assert.Equal("""{"a":"1"}""", Text(Convert("X\n1\n", JsonProfileSerializer.DeserializeOutput(text))));
    }

    [Theory]
    [MemberData(nameof(OutputCaseTests.Documents), MemberType = typeof(OutputCaseTests))]
    public void DamagedCsv_AlwaysGetsAnOutcome(string name, string csv)
    {
        var original = File.ReadAllBytes(Path.Combine(TestFiles.OutputCases, name, csv));
        string[] fragments = ["", ";", "\t", "\"", "\n", "\r", "\0", "-", "9999999999999999999999999999", ",", "è"];
        var random = new Random(20261229);
        var profile = TestFiles.OutputProfile(name);
        var converter = new CsvToJsonConverter(profile);
        var rejected = 0;
        for (var i = 0; i < 2000; i++)
        {
            var start = random.Next(original.Length);
            var end = Math.Min(original.Length, start + random.Next(4));

            var result = converter.Convert((byte[])[.. original[..start], .. Encoding.UTF8.GetBytes(fragments[random.Next(fragments.Length)]), .. original[end..]], AnyReference.Instance);

            Assert.Equal(result.Status == ConversionStatus.Converted, result.Json is not null);
            Assert.Equal(result.Status == ConversionStatus.Rejected, result.ErrorCount > 0);
            rejected += result.ErrorCount > 0 ? 1 : 0;
            if (result.Json is not null)
            {
                Assert.NotNull(JsonNode.Parse(result.Json));
            }
        }

        Assert.InRange(rejected, 1, 1999);
    }

    [Theory]
    [InlineData("15,00", "15")]
    [InlineData("0,10", "0.1")]
    [InlineData("-0,00", "0")]
    [InlineData("1234567890123456789012345678", "1234567890123456789012345678")]
    [InlineData("0,0000000000000000000000000001", "0.0000000000000000000000000001")]
    [InlineData("100", "100")]
    public void Number_LosesOnlyTrailingZeros(string cell, string expected)
    {
        var profile = new JsonOutputProfile("p", new CsvFormat(), Object(("n", new ValueNode("N", Type: OutputType.Number))));

        Assert.Equal("{\"n\":" + expected + "}", Text(Convert("N\n" + cell + "\n", profile)));
    }

    private static ObjectNode Object(params (string Name, OutputNode Node)[] properties) => new([.. properties.Select(item => new OutputProperty(item.Name, item.Node))]);

    private static JsonBuildResult Convert(string csv, JsonOutputProfile? profile = null) => new CsvToJsonConverter(profile ?? Profile).Convert(Encoding.UTF8.GetBytes(csv));

    private static string Text(JsonBuildResult result)
    {
        Assert.Equal([], result.Errors.Select(error => error.ToString()));
        return Encoding.UTF8.GetString(result.Json!);
    }

    private sealed class AnyReference : IReferenceSource
    {
        public static readonly AnyReference Instance = new();

        public IReadOnlyList<string> Find(string name, IReadOnlyList<string> keys) => ["1"];
    }
}
