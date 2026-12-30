using System.Diagnostics;
using System.Text;

namespace Dem.Json.Tests;

public sealed class ValueTests
{
    [Theory]
    [InlineData("30", null, "30")]
    [InlineData("30.50", null, "30,5")]
    [InlineData("30.5", 2, "30,50")]
    [InlineData("0.1", null, "0,1")]
    [InlineData("-0.0", 2, "0,00")]
    [InlineData("1E3", null, "1000")]
    [InlineData("1.5e-3", null, "0,0015")]
    [InlineData("1234567890123456789012345678", null, "1234567890123456789012345678")]
    [InlineData("\"12.5\"", null, "12,5")]
    public void Number_IsWrittenExactly(string json, int? decimals, string expected) =>
        Assert.Equal(expected, Cell(new FieldRule("N", [new ValueSource(0, "/n")], FieldType.Number, Decimals: decimals), json));

    [Theory]
    [InlineData("0.125", 2)]
    [InlineData("12345678901234567890123456789", null)]
    [InlineData("1e-40", null)]
    [InlineData("1e40", null)]
    [InlineData("\"1,5\"", null)]
    [InlineData("\"1.234,5\"", null)]
    [InlineData("\"NaN\"", null)]
    [InlineData("\"12 m\"", null)]
    [InlineData("true", null)]
    public void Number_IsNeverRoundedOrGuessed(string json, int? decimals) =>
        Assert.Null(Cell(new FieldRule("N", [new ValueSource(0, "/n")], FieldType.Number, Decimals: decimals), json));

    [Theory]
    [InlineData("1.234,50", "1234,5")]
    [InlineData("1.234.567", "1234567")]
    [InlineData("12,5", "12,5")]
    [InlineData("-1.000,25", "-1000,25")]
    [InlineData("1.5", null)]
    [InlineData("1.23,4", null)]
    [InlineData("1234.567", null)]
    [InlineData("1,234.5", null)]
    [InlineData("1,2,3", null)]
    [InlineData("1,5.000", null)]
    public void ItalianNumber_RequiresWellFormedGroups(string text, string? expected) =>
        Assert.Equal(expected, Cell(new FieldRule("N", [new ValueSource(0, "/n")], FieldType.Number, InputDecimalSeparator: ",", InputThousandSeparator: "."), "\"" + text + "\""));

    [Theory]
    [InlineData("\"000123\"", "000123")]
    [InlineData("12345678901234567890123", "12345678901234567890123")]
    [InlineData("1.50", "1.50")]
    [InlineData("\"  a  \"", "a")]
    [InlineData("true", "true")]
    public void Text_KeepsTheOriginalDigits(string json, string expected) =>
        Assert.Equal(expected, Cell(new FieldRule("N", [new ValueSource(0, "/n")]), json));

    [Theory]
    [InlineData("2026-11-10", "10112026")]
    [InlineData("2026-11-10T23:30:00Z", "10112026")]
    [InlineData("2026-11-10T00:30:00+05:00", "10112026")]
    [InlineData("2026-02-30", null)]
    [InlineData("10/11/2026", null)]
    public void Date_KeepsTheWrittenDay(string text, string? expected) =>
        Assert.Equal(expected, Cell(new FieldRule("N", [new ValueSource(0, "/n")], FieldType.Date, InputDateFormats: ["yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ssK"], OutputDateFormat: "ddMMyyyy"), "\"" + text + "\""));

    [Theory]
    [InlineData("""{"a":"uno","b":"due"}""", "uno")]
    [InlineData("""{"a":"","b":"due"}""", "due")]
    [InlineData("""{"a":null,"b":"due"}""", "due")]
    [InlineData("""{}""", "zero")]
    public void Sources_AreTriedInOrder(string json, string expected)
    {
        var field = new FieldRule("N", [new ValueSource(0, "/a"), new ValueSource(0, "/b")], Required: true, Default: "zero");

        Assert.Equal(expected, Line(TestFiles.Convert(Single(field), json)));
    }

    [Fact]
    public void WrongFirstSource_IsNotHiddenByTheSecond()
    {
        var field = new FieldRule("N", [new ValueSource(0, "/a"), new ValueSource(0, "/b")], FieldType.Number);

        Assert.Equal(ConversionStatus.Rejected, TestFiles.Convert(Single(field), """{"a":"x","b":1}""").Status);
    }

    [Theory]
    [InlineData(CsvNewLine.CrLf, "N\r\n1\r\n")]
    [InlineData(CsvNewLine.Lf, "N\n1\n")]
    public void NewLine_FollowsTheFormat(CsvNewLine newLine, string expected)
    {
        var profile = Single(new FieldRule("N", Default: "1")) with { Csv = new CsvFormat(NewLine: newLine) };

        Assert.Equal(expected, Encoding.UTF8.GetString(TestFiles.Convert(profile, "{}").Csv!));
    }

    [Theory]
    [InlineData(CsvEncoding.Utf8, new byte[] { 0xC3, 0xA0, 0x0A })]
    [InlineData(CsvEncoding.Utf8Bom, new byte[] { 0xEF, 0xBB, 0xBF, 0xC3, 0xA0, 0x0A })]
    [InlineData(CsvEncoding.Windows1252, new byte[] { 0xE0, 0x0A })]
    public void Encoding_FollowsTheFormat(CsvEncoding encoding, byte[] expected)
    {
        var profile = Single(new FieldRule("N", Default: "à")) with { Csv = new CsvFormat(Header: false, NewLine: CsvNewLine.Lf, Encoding: encoding) };

        Assert.Equal(expected, TestFiles.Convert(profile, "{}").Csv);
    }

    [Fact]
    public void LargeDocument_DoesNotSlowDownWithTheSquareOfTheRows()
    {
        const int count = 20_000;
        var rows = string.Join(',', Enumerable.Range(0, count).Select(i => $$"""{"id":{{i}}}"""));
        var catalog = string.Join(',', Enumerable.Range(0, count).Select(i => $$"""{"id":{{i}},"colore":"C{{i}}"}"""));
        var profile = new JsonProfile("p", [new RowLevel("/righe")], [new FieldRule("C", [new ValueSource(0, "/colore", [new Lookup("/catalogo", [new Condition("/id", Other: new ValueRef(1, "/id"))])])], Required: true)], new CsvFormat());

        var clock = Stopwatch.StartNew();
        var result = TestFiles.Convert(profile, $$"""{"righe":[{{rows}}],"catalogo":[{{catalog}}]}""");

        Assert.Equal(count, result.Table!.Rows.Count);
        Assert.Equal("C19999", result.Table.Rows[^1].Values[0]);
        // Senza indice servirebbero 400 milioni di confronti. Il limite è largo per non dipendere dalla macchina.
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "Durata: " + clock.Elapsed);
    }

    private static JsonProfile Single(FieldRule field) => new("prova", [], [field], new CsvFormat());

    private static string? Cell(FieldRule field, string json) => Line(TestFiles.Convert(Single(field), "{\"n\":" + json + "}"));

    private static string? Line(ConversionResult result) =>
        result.Csv is null ? null : Encoding.UTF8.GetString(result.Csv).Split("\r\n")[1];
}
