using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dem.Json;

/// <param name="Differences">Punti in cui il messaggio ottenuto è diverso dall'esempio del cliente.</param>
/// <param name="UnusedColumns">Colonne del CSV che il profilo non legge.</param>
public sealed record OutboundPreviewResult(string Status, string? Json, string? Key, IReadOnlyList<ConversionError> Errors, int ErrorCount, IReadOnlyList<string> Differences, IReadOnlyList<string> UnusedColumns);

/// <summary>Genera il messaggio con il motore vero e lo confronta con l'esempio.</summary>
public static class OutboundPreview
{
    private const int MaxDifferences = 100;
    private static readonly JsonSerializerOptions Readable = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="references">Valori di prova per i dati conservati dai documenti ricevuti.</param>
    /// <exception cref="InvalidProfileException">Il profilo contiene errori.</exception>
    public static OutboundPreviewResult Run(JsonOutputProfile profile, ReadOnlyMemory<byte> csv, ReadOnlyMemory<byte>? expected, JsonContract? contract, IReadOnlyDictionary<string, string> references)
    {
        var result = new CsvToJsonConverter(profile, contract).Convert(csv, new TestReferences(references));
        var errors = result.Errors;
        if (result.Status != ConversionStatus.Converted && contract is not null)
        {
            // Il messaggio non conforme va comunque mostrato: senza vederlo è difficile capire cosa correggere.
            result = new CsvToJsonConverter(profile).Convert(csv, new TestReferences(references));
        }

        var node = result.Json is null ? null : JsonNode.Parse(result.Json);
        var differences = new List<string>();
        if (node is not null && expected is ReadOnlyMemory<byte> example)
        {
            using var document = JsonDocumentReader.Read(example, JsonToCsvConverter.DefaultMaxBytes, out _);
            Compare(document is null ? null : JsonNode.Parse(document.RootElement.GetRawText()), node, "", differences);
        }

        return new OutboundPreviewResult(
            errors.Count == 0 ? "converted" : "rejected",
            node?.ToJsonString(Readable),
            result.Key,
            errors,
            errors.Count == 0 ? 0 : Math.Max(errors.Count, result.ErrorCount),
            differences,
            Unused(profile, csv));
    }

    private static IReadOnlyList<string> Unused(JsonOutputProfile profile, ReadOnlyMemory<byte> csv)
    {
        var content = CsvReader.Read(csv, profile.Csv, profile.Columns, JsonToCsvConverter.DefaultMaxBytes, new ErrorList());
        return content is null ? [] : [.. content.Columns.Except(JsonOutputProfileValidator.ColumnsOf(profile.Root).Append(profile.KeyColumn ?? ""), StringComparer.Ordinal)];
    }

    private static void Compare(JsonNode? expected, JsonNode? actual, string place, List<string> differences)
    {
        if (differences.Count >= MaxDifferences)
        {
            return;
        }

        switch (expected, actual)
        {
            case (JsonObject left, JsonObject right):
                foreach (var (name, value) in left)
                {
                    var child = place + "/" + name;
                    if (right.ContainsKey(name))
                    {
                        Compare(value, right[name], child, differences);
                    }
                    else
                    {
                        differences.Add(child + ": nell'esempio c'è, nel messaggio ottenuto manca.");
                    }
                }

                differences.AddRange(right.Where(item => !left.ContainsKey(item.Key)).Select(item => place + "/" + item.Key + ": nel messaggio ottenuto c'è, nell'esempio manca."));
                break;
            case (JsonArray left, JsonArray right):
                if (left.Count != right.Count)
                {
                    differences.Add(place + ": nell'esempio ci sono " + left.Count + " elementi, nel messaggio ottenuto " + right.Count + ".");
                }

                for (var i = 0; i < Math.Min(left.Count, right.Count); i++)
                {
                    Compare(left[i], right[i], place + "/" + i, differences);
                }

                break;
            default:
                if (!JsonNode.DeepEquals(expected, actual))
                {
                    differences.Add(place + ": nell'esempio " + Show(expected) + ", nel messaggio ottenuto " + Show(actual) + ".");
                }

                break;
        }
    }

    private static string Show(JsonNode? node)
    {
        var text = node is null ? "null" : node.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        return text.Length > 80 ? new StringBuilder(text, 0, 80, 81).Append('…').ToString() : text;
    }

    private sealed class TestReferences(IReadOnlyDictionary<string, string> values) : IReferenceSource
    {
        public IReadOnlyList<string> Find(string name, IReadOnlyList<string> keys) => values.TryGetValue(name, out var value) && value.Length > 0 ? [value] : [];
    }
}
