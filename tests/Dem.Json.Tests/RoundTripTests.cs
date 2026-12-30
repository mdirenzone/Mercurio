using System.Text;
using System.Text.Json.Nodes;

namespace Dem.Json.Tests;

/// <summary>Il giro completo: la bolla lascia i riferimenti, la conta li riprende senza conoscerne l'origine.</summary>
public sealed class RoundTripTests
{
    private static readonly IReadOnlyList<ReferenceRule> References =
    [
        new("resourceId", ["BAU_BOLBOLLAMITTENTE"], new ValueSource(0, "/resourceId")),
        new("lineNumber", ["BAU_BOLBOLLAMITTENTE", "BAU_MATPEZZACLIENTE"], new ValueSource(1, "/lineNumber"))
    ];

    [Fact]
    public void Count_CarriesTheIdentifiersOfItsDeliveryNote()
    {
        var note = Receive(document => document["resourceId"] = "987");
        Assert.Equal(ConversionStatus.Converted, note.Status);
        Assert.Equal(3, note.References.Count);

        // La conta riguarda solo la seconda riga della bolla: un progressivo scriverebbe 1.
        var count = Count("X000000002", new ReferenceSet(note.References));

        Assert.Equal([], count.Errors.Select(error => error.ToString()));
        var json = JsonNode.Parse(count.Json)!;
        Assert.Equal("987", json["parentResourceId"]!.GetValue<string>());
        Assert.Equal(2, json["item"]!["receivedOpenStockItems"]![0]!["inboundShipmentLineNumber"]!.GetValue<int>());
    }

    [Fact]
    public void UnknownPiece_IsNotSent()
    {
        var note = Receive(document => document["resourceId"] = "987");

        Assert.Equal("lineNumber", Assert.Single(Count("X000000099", new ReferenceSet(note.References)).Errors).Field);
    }

    [Fact]
    public void DeliveryNoteWithoutIdentifier_IsRejected()
    {
        // Entrerebbe nel sistema, ma nessuna risposta potrebbe più indicarla.
        var note = Receive(_ => { });

        Assert.Equal(ConversionStatus.Rejected, note.Status);
        Assert.Empty(note.References);
        Assert.All(note.Errors, error => Assert.Equal("resourceId", error.Field));
    }

    [Fact]
    public void SamePieceOnTwoLines_CannotBeCounted()
    {
        var note = Receive(document =>
        {
            document["resourceId"] = "987";
            document["item"]!["skuDetails"]![1]!["skuCode"] = "X000000001";
        });

        Assert.Equal(ConversionStatus.Converted, note.Status);
        Assert.Contains("Più riferimenti", Assert.Single(Count("X000000001", new ReferenceSet(note.References)).Errors).Message, StringComparison.Ordinal);
    }

    private static ConversionResult Receive(Action<JsonNode> change)
    {
        var document = JsonNode.Parse(TestFiles.Document("bolla-tracciato-v2"))!;
        change(document);
        return new JsonToCsvConverter(TestFiles.Profile("bolla-tracciato-v2") with { References = References }).Convert(Encoding.UTF8.GetBytes(document.ToJsonString()));
    }

    private static JsonBuildResult Count(string piece, IReferenceSource references)
    {
        var csv = File.ReadAllText(Path.Combine(TestFiles.OutputCases, "conta", "totale.csv")).Replace("X000000000001", piece, StringComparison.Ordinal);
        return new CsvToJsonConverter(TestFiles.OutputProfile("conta")).Convert(Encoding.UTF8.GetBytes(csv), references);
    }
}
