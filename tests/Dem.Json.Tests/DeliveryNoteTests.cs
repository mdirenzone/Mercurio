namespace Dem.Json.Tests;

/// <summary>La bolla del tracciato V2 applicata ai file di esempio del repository, che sono incompleti.</summary>
public sealed class DeliveryNoteTests
{
    private const string Case = "bolla-tracciato-v2";

    [Fact]
    public void SpreadsheetExample_IsStoppedWithEveryReason()
    {
        var result = Convert("ImportazioneBolla.json");

        Assert.Equal(ConversionStatus.Rejected, result.Status);
        Assert.Null(result.Csv);
        // Codice pezza di 13 caratteri contro i 10 del tracciato: punto ancora aperto.
        Assert.Equal(["BAU_MATPEZZACLIENTE"], Fields(result));
    }

    [Fact]
    public void SwaggerExample_AlsoMissesTheOrder()
    {
        var result = Convert(Path.Combine("Conformi allo swagger", "ImportazioneBolla.json"));

        Assert.Equal(ConversionStatus.Rejected, result.Status);
        Assert.Null(result.Csv);
        Assert.Equal(["BAU_MATORDINE", "BAU_MATPEZZACLIENTE"], Fields(result));
    }

    [Theory]
    [InlineData("Caricato.json")]
    [InlineData("ControllatoContaParziale.json")]
    [InlineData("Spedito.json")]
    [InlineData("FatturatoDistinta.json")]
    public void OtherMessages_AreNotRecognized(string file)
    {
        var result = Convert(file);

        Assert.Equal(ConversionStatus.NotRecognized, result.Status);
        Assert.Empty(result.Errors);
        Assert.Null(result.Csv);
    }

    private static ConversionResult Convert(string file) =>
        new JsonToCsvConverter(TestFiles.Profile(Case)).Convert(File.ReadAllBytes(Path.Combine(TestFiles.Root, "JSON Mercurio - File di esempio", file)));

    private static IEnumerable<string?> Fields(ConversionResult result) => result.Errors.Select(error => error.Field).Order(StringComparer.Ordinal);
}
