using System.Text;

namespace Dem.Json.Tests;

/// <summary>Il motore deve fermarsi, spiegando perché, in ogni caso in cui consegnerebbe un dato sbagliato o parziale.</summary>
public sealed class RejectionTests
{
    private static readonly CsvFormat Csv = new();

    [Theory]
    [InlineData("", "vuoto")]
    [InlineData("  \r\n ", "vuoto")]
    [InlineData("{\"righe\":[", "riga 1")]
    [InlineData("{\n\"righe\": [1,]\n}", "riga 2")]
    [InlineData("{\"a\":1,\"a\":2}", "non è un JSON valido")]
    [InlineData("{\"a\":{\"b\":1,\"b\":1}}", "non è un JSON valido")]
    [InlineData("{\"\\ud800\":1}", "nome di proprietà")]
    [InlineData("12", "un oggetto o un elenco")]
    [InlineData("null", "un oggetto o un elenco")]
    public void UnreadableFile_IsRejected(string json, string expected)
    {
        var result = TestFiles.Convert(Rows(Text("/v")), json);

        Assert.Equal(ConversionStatus.Rejected, result.Status);
        Assert.Null(result.Csv);
        Assert.Contains(expected, Assert.Single(result.Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WrongEncodingOrSize_IsRejected()
    {
        const string json = "{\"righe\":[{\"v\":\"però\"}]}";
        var converter = new JsonToCsvConverter(Rows(Text("/v")));

        Assert.Contains("UTF-8", Assert.Single(converter.Convert(Encoding.Latin1.GetBytes(json)).Errors).Message, StringComparison.Ordinal);
        Assert.Contains("UTF-16", Assert.Single(converter.Convert((byte[])[.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(json)]).Errors).Message, StringComparison.Ordinal);
        Assert.Contains("dimensione", Assert.Single(new JsonToCsvConverter(Rows(Text("/v")), 10).Convert(Encoding.UTF8.GetBytes(json)).Errors).Message, StringComparison.Ordinal);
        Assert.Equal(ConversionStatus.Converted, converter.Convert((byte[])[0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(json)]).Status);
    }

    [Fact]
    public void TooDeepFile_IsRejected()
    {
        var json = new string('[', 100) + new string(']', 100);

        Assert.Equal(ConversionStatus.Rejected, TestFiles.Convert(Rows(Text("/v")), json).Status);
    }

    [Fact]
    public void OneWrongRow_StopsTheWholeDocumentAndSaysWhere()
    {
        var profile = Rows(Text("/v") with { Required = true }, Number("/n"));

        var result = TestFiles.Convert(profile, """{"righe":[{"v":"a","n":1},{"v":" ","n":"x"},{"v":"c","n":3}]}""");

        Assert.Equal(ConversionStatus.Rejected, result.Status);
        Assert.Null(result.Csv);
        Assert.Equal([(2, "V"), (2, "N")], result.Errors.Select(error => (error.Row!.Value, error.Field!)));
        Assert.All(result.Errors, error => Assert.Equal("/righe/1", error.Location));
    }

    [Theory]
    [InlineData("""{"righe":[]}""", "/righe")]
    [InlineData("""{"altro":1}""", "/righe")]
    [InlineData("""{"righe":null}""", "/righe")]
    [InlineData("""{"righe":"testo"}""", "/righe")]
    public void MissingRows_AreAnError(string json, string location)
    {
        var result = TestFiles.Convert(Rows(Text("/v")), json);

        Assert.Equal(location, Assert.Single(result.Errors).Location);
    }

    [Fact]
    public void EmptyInnerList_DoesNotMakeAnItemDisappear()
    {
        var profile = new JsonProfile("p", [new RowLevel("/righe"), new RowLevel("/pezze")], [new FieldRule("V", [new ValueSource(2, "/v")])], Csv);
        const string json = """{"righe":[{"pezze":[{"v":1}]},{"pezze":[]}]}""";

        Assert.Equal("/righe/1/pezze", Assert.Single(TestFiles.Convert(profile, json).Errors).Location);

        var tolerant = profile with { Rows = [new RowLevel("/righe"), new RowLevel("/pezze", AllowEmpty: true)] };
        Assert.Equal("V\r\n1\r\n", Csv8(TestFiles.Convert(tolerant, json)));
        // Anche se ogni elenco può essere vuoto, un CSV senza righe non è un documento.
        Assert.Equal(ConversionStatus.Rejected, TestFiles.Convert(tolerant, """{"righe":[{"pezze":[]}]}""").Status);
    }

    [Fact]
    public void AmbiguousLookup_IsAnErrorUnlessValuesAgree()
    {
        var profile = Rows(new FieldRule("COLORE", [new ValueSource(0, "/colore", [new Lookup("/catalogo", [new Condition("/id", Other: new ValueRef(1, "/id"))])])]));

        var same = TestFiles.Convert(profile, """{"righe":[{"id":1}],"catalogo":[{"id":1,"colore":"blu"},{"id":1,"colore":"blu"}]}""");
        var different = TestFiles.Convert(profile, """{"righe":[{"id":1}],"catalogo":[{"id":1,"colore":"blu"},{"id":1,"colore":"nero"}]}""");

        Assert.Equal("COLORE\r\nblu\r\n", Csv8(same));
        Assert.Contains("\"blu\" e \"nero\"", Assert.Single(different.Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LookupWithoutKey_NeverMatchesByAccident()
    {
        // Né la riga né il catalogo hanno la chiave: due assenze non sono un collegamento.
        var profile = Rows(new FieldRule("COLORE", [new ValueSource(0, "/colore", [new Lookup("/catalogo", [new Condition("/id", Other: new ValueRef(1, "/id"))])])], Required: true));

        Assert.Single(TestFiles.Convert(profile, """{"righe":[{"id":null}],"catalogo":[{"id":null,"colore":"blu"},{"colore":"nero"}]}""").Errors);
    }

    [Theory]
    [InlineData("""{"v":{"x":1}}""")]
    [InlineData("""{"v":["a"]}""")]
    [InlineData("""{"v":"\ud800"}""")]
    [InlineData("""{"v":"a;b"}""")]
    [InlineData("""{"v":"a\"b"}""")]
    [InlineData("""{"v":"a\nb"}""")]
    [InlineData("""{"v":"a\u0000b"}""")]
    [InlineData("""{"v":"12345678901"}""")]
    public void TextThatWouldBreakTheFile_IsAnError(string row)
    {
        var result = TestFiles.Convert(Rows(Text("/v") with { MaxLength = 10 }), "{\"righe\":[" + row + "]}");

        Assert.Equal("V", Assert.Single(result.Errors).Field);
        Assert.Null(result.Csv);
    }

    [Fact]
    public void CharacterOutsideTheCsvEncoding_IsAnError()
    {
        var profile = Rows(Text("/v")) with { Csv = Csv with { Encoding = CsvEncoding.Windows1252 } };

        Assert.Contains("codifica", Assert.Single(TestFiles.Convert(profile, """{"righe":[{"v":"漢"}]}""").Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmappedValue_IsAnError()
    {
        var field = Text("/v") with { ValueMap = new Dictionary<string, string> { ["true"] = "S" } };

        Assert.Contains("false", Assert.Single(TestFiles.Convert(Rows(field), """{"righe":[{"v":false}]}""").Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ManyErrors_AreCountedButNotAllListed()
    {
        var json = "{\"righe\":[" + string.Join(',', Enumerable.Repeat("{}", 5000)) + "]}";

        var result = TestFiles.Convert(Rows(Text("/v") with { Required = true }), json);

        Assert.Equal(5000, result.ErrorCount);
        Assert.Equal(200, result.Errors.Count);
    }

    private static JsonProfile Rows(params FieldRule[] fields) => new("prova", [new RowLevel("/righe")], fields, Csv);

    private static FieldRule Text(string path) => new("V", [new ValueSource(1, path)]);

    private static FieldRule Number(string path) => new("N", [new ValueSource(1, path)], FieldType.Number);

    private static string Csv8(ConversionResult result) => Encoding.UTF8.GetString(result.Csv!);
}
