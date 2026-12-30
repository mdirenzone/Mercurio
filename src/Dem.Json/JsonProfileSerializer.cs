using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dem.Json;

/// <summary>Forma salvata di un profilo. Un nome sbagliato è un errore: ignorarlo cambierebbe il risultato in silenzio.</summary>
public static class JsonProfileSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.Strict,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
        // Il tipo di nodo può non essere il primo campo, per esempio dopo un salvataggio che riordina le proprietà.
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static string Serialize(JsonProfile profile) => JsonSerializer.Serialize(profile, Options);

    public static string Serialize(JsonOutputProfile profile) => JsonSerializer.Serialize(profile, Options);

    public static string Serialize(OutputNode node) => JsonSerializer.Serialize(node, Options);

    /// <exception cref="JsonException">Il testo non è un formato CSV valido.</exception>
    public static CsvFormat DeserializeFormat(string text) => Read<CsvFormat>(text);

    /// <exception cref="JsonException">Il testo non è un profilo valido.</exception>
    public static JsonOutputProfile DeserializeOutput(string text) =>
        Read<JsonOutputProfile>(text);

    /// <exception cref="JsonException">Il testo non è un profilo valido.</exception>
    public static JsonProfile Deserialize(string text) =>
        Read<JsonProfile>(text);

    private static T Read<T>(string text)
    {
        T profile;
        try
        {
            profile = JsonSerializer.Deserialize<T>(text, Options) ?? throw new JsonException("Il profilo è vuoto.");
        }
        catch (NotSupportedException exception)
        {
            // Un nodo senza "kind": per il lettore è un tipo non gestito, per chi scrive il profilo è un dato mancante.
            throw new JsonException("Un nodo del profilo non indica il suo tipo (kind).", exception);
        }

        using var document = JsonDocument.Parse(text);
        return HasNullItem(document.RootElement, false) ? throw new JsonException("Il profilo contiene un elemento nullo.") : profile;
    }

    // Il lettore controlla le proprietà nulle, ma non gli elementi di elenchi e traduzioni.
    private static bool HasNullItem(JsonElement element, bool isMap) => element.ValueKind switch
    {
        JsonValueKind.Array => element.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Null || HasNullItem(item, false)),
        JsonValueKind.Object => element.EnumerateObject().Any(item => (isMap && item.Value.ValueKind == JsonValueKind.Null) || HasNullItem(item.Value, item.Name == "valueMap")),
        _ => false
    };
}
