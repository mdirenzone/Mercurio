using System.Globalization;
using System.Text.Json;

namespace Dem.Json;

/// <summary>JSON Pointer (RFC 6901): regge anche nomi con punti, spazi o barre.</summary>
internal sealed class JsonPointer
{
    private readonly string[] _segments;

    private JsonPointer(string[] segments) => _segments = segments;

    public bool IsEmpty => _segments.Length == 0;

    public IReadOnlyList<string> Segments => _segments;

    public static bool TryParse(string? text, out JsonPointer pointer)
    {
        pointer = new JsonPointer([]);
        if (string.IsNullOrEmpty(text))
        {
            return text is not null;
        }

        if (text[0] != '/')
        {
            return false;
        }

        var segments = text[1..].Split('/');
        for (var i = 0; i < segments.Length; i++)
        {
            if (!ValidEscapes(segments[i]))
            {
                return false;
            }

            segments[i] = segments[i].Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
        }

        pointer = new JsonPointer(segments);
        return true;
    }

    public static JsonPointer Parse(string text) =>
        TryParse(text, out var pointer) ? pointer : throw new FormatException("Percorso JSON non valido: " + text);

    /// <summary>Un nome di proprietà scritto come parte di un percorso.</summary>
    public static string Escape(string name) =>
        name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    public JsonElement? Find(JsonElement start)
    {
        var current = start;
        foreach (var segment in _segments)
        {
            if (current.ValueKind == JsonValueKind.Object)
            {
                if (!current.TryGetProperty(segment, out current))
                {
                    return null;
                }
            }
            else if (current.ValueKind == JsonValueKind.Array
                && int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                && index < current.GetArrayLength())
            {
                current = current[index];
            }
            else
            {
                return null;
            }
        }

        return current;
    }

    private static bool ValidEscapes(string segment)
    {
        for (var i = 0; i < segment.Length; i++)
        {
            if (segment[i] == '~' && (i + 1 == segment.Length || segment[i + 1] is not ('0' or '1')))
            {
                return false;
            }
        }

        return true;
    }
}
