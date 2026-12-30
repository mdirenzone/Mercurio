using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dem.Json.Tests;

public sealed partial class ProfileTests
{
    private static readonly FieldRule Valid = new("A", [new ValueSource(1, "/a")]);

    public static TheoryData<string, JsonProfile> Invalid() => new()
    {
        { "non contiene campi", Profile() },
        { "più volte", Profile(Valid, Valid with { Name = "a" }) },
        { "livello 2 non esiste", Profile(Valid with { Sources = [new ValueSource(2, "/a")] }) },
        { "percorso", Profile(Valid with { Sources = [new ValueSource(1, "a.b")] }) },
        { "percorso", Profile(Valid with { Sources = [new ValueSource(1, "/a~2")] }) },
        { "né una sorgente", Profile(new FieldRule("A", Required: true)) },
        { "formato della data", Profile(Valid with { Type = FieldType.Date }) },
        { "valore predefinito", Profile(Valid with { Type = FieldType.Number, Default = "zero" }) },
        { "migliaia", Profile(Valid with { Type = FieldType.Number, InputThousandSeparator = "." }) },
        { "non entrambi", Profile(Valid with { Sources = [new ValueSource(1, "/a", [new Lookup("/b", [new Condition("/c")])])] }) },
        { "livello 1 non esiste", Profile(Valid) with { Recognition = [new Condition("/a", Other: new ValueRef(1, "/b"))] } },
        { "separatore manca", Profile(Valid) with { Csv = new CsvFormat("") } },
        { "devono essere diversi", Profile(Valid) with { Csv = new CsvFormat(",") } },
        { "testo sostitutivo", Profile(Valid) with { Csv = new CsvFormat(UnsafeTextReplacement: ";") } },
        { "intestazione", Profile(Valid with { Name = "A;B" }) }
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void InvalidProfile_IsRefusedBeforeUse(string expected, JsonProfile profile)
    {
        var exception = Assert.Throws<InvalidProfileException>(() => new JsonToCsvConverter(profile));

        Assert.Contains(expected, Assert.Single(exception.Errors), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"name":"p","rows":[],"fields":[],"csv":{},"recognitions":[]}""")]
    [InlineData("""{"name":"p","rows":[],"fields":[]}""")]
    [InlineData("""{"name":"p","rows":null,"fields":[],"csv":{}}""")]
    [InlineData("""{"name":"p","rows":[],"fields":[{"name":"A","type":"numero"}],"csv":{}}""")]
    [InlineData("null")]
    public void MalformedSavedProfile_IsRefused(string text) =>
        Assert.Throws<JsonException>(() => JsonProfileSerializer.Deserialize(text));

    [Fact]
    public void Engine_ContainsNoCustomerReferences()
    {
        // Regola di progetto (docs/analisi-integrazione-json.md, 6.5): ciò che distingue un cliente sta nel profilo.
        var files = Directory.GetFiles(Path.Combine(TestFiles.Root, "src", "Dem.Json"), "*.cs");

        Assert.NotEmpty(files);
        Assert.DoesNotContain(files, file => CustomerName().IsMatch(File.ReadAllText(file)));
    }

    private static JsonProfile Profile(params FieldRule[] fields) => new("prova", [new RowLevel("/righe")], fields, new CsvFormat());

    [GeneratedRegex("zamasport|flowtique|stockmover|stealth|st3k|BAU_", RegexOptions.IgnoreCase)]
    private static partial Regex CustomerName();
}
