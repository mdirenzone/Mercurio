using System.Text;
using System.Text.Json;

namespace Dem.Json.Tests;

/// <summary>Casi in cui il motore produceva un risultato plausibile ma sbagliato: trovati nel riesame del 29/12/2026.</summary>
public sealed class SilentLossTests
{
    private static readonly CsvFormat Plain = new(Header: false);

    [Theory]
    // Il tracciato scrive ddmmYYYY: per .NET sono giorno, minuti e il testo "YYYY".
    [InlineData("ddmmYYYY")]
    [InlineData("ddmmyyyy")]
    [InlineData("DD/MM/YYYY")]
    [InlineData("d")]
    [InlineData("dd/MM/yyyy hh:mm")]
    [InlineData("dd'MM")]
    public void MisleadingDateFormat_IsRefused(string format)
    {
        var field = Field(FieldType.Date) with { InputDateFormats = ["yyyy-MM-dd"], OutputDateFormat = format };

        Assert.Contains("formato della data", Assert.Single(Assert.Throws<InvalidProfileException>(() => In(field, "{}")).Errors), StringComparison.Ordinal);
        Assert.Throws<InvalidProfileException>(() => In(Field(FieldType.Date) with { InputDateFormats = [format] }, "{}"));
        Assert.Throws<InvalidProfileException>(() => In(Field(), "{}", Plain with { DateFormat = format }));
    }

    [Fact]
    public void DateFormatWithoutYear_CanBeWrittenButNotRead()
    {
        Assert.Throws<InvalidProfileException>(() => In(Field(FieldType.Date) with { InputDateFormats = ["dd/MM"] }, "{}"));
        Assert.Equal("2026", Cell(In(Field(FieldType.Date) with { InputDateFormats = ["yyyy-MM-dd"], OutputDateFormat = "yyyy" }, """{"v":"2026-11-10"}""")));
    }

    [Theory]
    [InlineData("1.23456e-27")]
    [InlineData("0.00000000000000000000123456789012")]
    [InlineData("1e-29")]
    [InlineData("1e99999999999")]
    public void NumberThatWouldLoseDigits_IsAnError(string number) =>
        Assert.Equal(ConversionStatus.Rejected, In(Field(FieldType.Number), "{\"v\":" + number + "}").Status);

    [Theory]
    [InlineData("1.5000000000000000000000000000000000000000", "1,5")]
    [InlineData("0e50", "0")]
    [InlineData("1200e-2", "12")]
    [InlineData("0.0000000000000000000000000001", "0,0000000000000000000000000001")]
    public void NumberThatFits_IsAccepted(string number, string expected) =>
        Assert.Equal(expected, Cell(In(Field(FieldType.Number), "{\"v\":" + number + "}")));

    [Fact]
    public void RequiredValue_CannotEndUpEmpty()
    {
        Assert.Equal(ConversionStatus.Rejected, In(Field() with { Required = true }, """{"v":"\u0001"}""", Plain with { UnsafeTextReplacement = "" }).Status);
        Assert.Equal(ConversionStatus.Rejected, In(Field() with { Required = true, ValueMap = new Dictionary<string, string> { ["X"] = "" } }, """{"v":"X"}""").Status);
        Assert.Equal(ConversionStatus.Rejected, In(Field() with { Required = true, Default = "" }, "{}").Status);
    }

    [Fact]
    public void NumberOrDateContainingTheSeparator_IsAnError()
    {
        var date = Field(FieldType.Date) with { InputDateFormats = ["yyyy-MM-dd"], OutputDateFormat = "dd/MM/yyyy" };

        Assert.Equal(ConversionStatus.Rejected, In(Field(FieldType.Number), """{"v":-5}""", Plain with { Separator = "-" }).Status);
        Assert.Equal(ConversionStatus.Rejected, In(date, """{"v":"2026-11-10"}""", Plain with { Separator = "/" }).Status);
        Assert.Equal("\"10/11/2026\"", Cell(In(date, """{"v":"2026-11-10"}""", Plain with { Separator = "/", Quoting = CsvQuoting.WhenNeeded })));
    }

    [Theory]
    [InlineData("||")]
    [InlineData("a")]
    [InlineData("1")]
    [InlineData(" ")]
    public void AmbiguousSeparator_IsRefused(string separator) =>
        Assert.Throws<InvalidProfileException>(() => In(Field(), "{}", Plain with { Separator = separator }));

    [Fact]
    public void LinkedCode_IgnoresOuterSpacesButNeverMatchesBlanks()
    {
        var field = new FieldRule("V", [new ValueSource(0, "/c", [new Lookup("/cat", [new Condition("/k", Other: new ValueRef(1, "/k"))])])], Required: true);
        var converter = new JsonToCsvConverter(new JsonProfile("p", [new RowLevel("/r")], [field], Plain));

        Assert.Equal("blu", Cell(converter.Convert("""{"r":[{"k":"A "}],"cat":[{"k":" A","c":"blu"}]}"""u8.ToArray())));
        Assert.Equal(ConversionStatus.Rejected, converter.Convert("""{"r":[{"k":""}],"cat":[{"k":" ","c":"blu"}]}"""u8.ToArray()).Status);
    }

    [Theory]
    [InlineData("""{"r":[{"v":"a"},null]}""", "/r/1")]
    [InlineData("""{"r":[{"v":"a"},"b"]}""", "/r/1")]
    public void RowThatIsNotAnObject_IsNotWrittenAsBlank(string json, string location)
    {
        var profile = new JsonProfile("p", [new RowLevel("/r")], [new FieldRule("V", [new ValueSource(1, "/v")])], Plain);

        Assert.Equal(location, Assert.Single(TestFiles.Convert(profile, json).Errors).Location);
    }

    [Fact]
    public void ListOfPlainValues_StillProducesRows()
    {
        var profile = new JsonProfile("p", [new RowLevel("/r")], [new FieldRule("V", [new ValueSource(1, "")])], Plain);

        Assert.Equal("a\r\nb\r\n", Encoding.UTF8.GetString(TestFiles.Convert(profile, """{"r":["a","b"]}""").Csv!));
    }

    [Theory]
    [InlineData("""{"name":"p","rows":[null],"fields":[{"name":"a"}],"csv":{}}""")]
    [InlineData("""{"name":"p","rows":[],"fields":[{"name":"a","valueMap":{"x":null}}],"csv":{}}""")]
    public void NullInsideASavedProfile_IsRefused(string text) =>
        Assert.Throws<JsonException>(() => JsonProfileSerializer.Deserialize(text));

    [Fact]
    public void QuotedCsv_IsNotReadAsPlain()
    {
        var result = Out("K;Q\n\"A\";1\n", Object(("k", new ValueNode("K"))));

        Assert.Equal("K", Assert.Single(result.Errors).Field);
    }

    [Theory]
    [InlineData(WhenEmpty.OmitObject, true)]
    [InlineData(WhenEmpty.Omit, false)]
    public void ListItem_CannotVanishWithItsRow(WhenEmpty empty, bool refused)
    {
        var root = Object(("r", new RepeatNode(["K"], Object(("k", new ValueNode("K")), ("q", new ValueNode("Q", Empty: empty))))));

        if (refused)
        {
            Assert.Contains("andrebbe persa", Assert.Single(Assert.Throws<InvalidProfileException>(() => Out("K;Q\nA;1\nB;\n", root)).Errors), StringComparison.Ordinal);
        }
        else
        {
            Assert.Equal("""{"r":[{"k":"A","q":"1"},{"k":"B"}]}""", Text(Out("K;Q\nA;1\nB;\n", root)));
        }
    }

    [Theory]
    [InlineData("D;A;1;x\nD;;;\n", null)]
    [InlineData("D;A;1;x\nD;;2;\n", "Q")]
    [InlineData("D;A;1;x\nD;;;y\n", "N")]
    public void RowWithoutKey_IsSkippedOnlyIfItCarriesNothing(string rows, string? field)
    {
        // DOC è un dato di testata: ripetuto su ogni riga, non conta come dettaglio.
        var root = Object(("doc", new ValueNode("DOC")), ("r", new RepeatNode(["K"], Object(("doc", new ValueNode("DOC")), ("k", new ValueNode("K")), ("q", new ValueNode("Q")), ("n", new ValueNode("N"))), SkipEmptyKey: true)));

        var result = Out("DOC;K;Q;N\n" + rows, root);

        Assert.Equal(field is null ? [] : new[] { field }, result.Errors.Select(error => error.Field));
    }

    [Fact]
    public void PartialKey_IsAnErrorEvenWhenEmptyKeysAreSkipped()
    {
        var root = Object(("r", new RepeatNode(["K", "Q"], Object(("k", new ValueNode("K"))), SkipEmptyKey: true)));

        Assert.Equal("K", Assert.Single(Out("K;Q\nA;1\n;2\n", root).Errors).Field);
    }

    [Fact]
    public void WholeDocument_CannotBeNull() =>
        Assert.Single(Out("K\n;\n".Replace(";", "", StringComparison.Ordinal), new RepeatNode(["K"], Object(("k", new ValueNode("K"))), WhenEmpty.Null, true)).Errors);

    [Fact]
    public void SumThatWouldRound_IsAnError() =>
        Assert.Contains("più cifre", Assert.Single(Out("Q\n99999999999999999999999999\n0,0000000001\n", Object(("t", new ValueNode(Sum: "Q", Type: OutputType.Number)))).Errors).Message, StringComparison.Ordinal);

    [Fact]
    public void FixedOrTranslatedDate_MustBeADate()
    {
        Assert.Throws<InvalidProfileException>(() => Out("K\nA\n", Object(("d", new ValueNode(Constant: "31/02/2026", Type: OutputType.Date)))));
        Assert.Equal("""{"d":"2026-02-28"}""", Text(Out("K\nA\n", Object(("d", new ValueNode(Constant: "2026-02-28", Type: OutputType.Date))))));
        Assert.Single(Out("K\nA\n", Object(("d", new ValueNode("K", Type: OutputType.Date, ValueMap: new Dictionary<string, string> { ["A"] = "boh" })))).Errors);
    }

    [Fact]
    public void LongMessage_DoesNotCutACharacterInHalf()
    {
        var message = Assert.Single(In(Field() with { MaxLength = 5 }, "{\"v\":\"" + new string('a', 59) + "😀😀\"}").Errors).Message;

        Assert.DoesNotContain(message.EnumerateRunes(), rune => rune == Rune.ReplacementChar);
    }

    private static FieldRule Field(FieldType type = FieldType.Text) => new("V", [new ValueSource(0, "/v")], type);

    private static ConversionResult In(FieldRule field, string json, CsvFormat? csv = null) => TestFiles.Convert(new JsonProfile("p", [], [field], csv ?? Plain), json);

    private static string Cell(ConversionResult result) => Encoding.UTF8.GetString(result.Csv!).TrimEnd();

    private static JsonBuildResult Out(string csv, OutputNode root) => new CsvToJsonConverter(new JsonOutputProfile("p", new CsvFormat(), root)).Convert(Encoding.UTF8.GetBytes(csv));

    private static string Text(JsonBuildResult result) => Encoding.UTF8.GetString(result.Json!);

    private static ObjectNode Object(params (string Name, OutputNode Node)[] properties) => new([.. properties.Select(item => new OutputProperty(item.Name, item.Node))]);
}
