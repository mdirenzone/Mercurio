using System.Text;
using System.Text.Json;

namespace Dem.Json;

/// <summary>Lettura severa: rifiuta tutto ciò che potrebbe essere interpretato in due modi.</summary>
internal static class JsonDocumentReader
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private static readonly JsonDocumentOptions Options = new()
    {
        AllowDuplicateProperties = false,
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 64
    };

    public static JsonDocument? Read(ReadOnlyMemory<byte> content, int maxBytes, out string? error)
    {
        error = null;
        if (content.Length > maxBytes)
        {
            error = "Il file supera la dimensione massima di " + (maxBytes / 1024 / 1024) + " MB.";
            return null;
        }

        var bytes = content.Span;
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) || bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            error = "Il file è in codifica UTF-16: serve UTF-8.";
            return null;
        }

        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            content = content[3..];
        }

        try
        {
            // JsonDocument accetta sequenze non valide e fallisce solo leggendo il testo: meglio saperlo subito.
            _ = StrictUtf8.GetCharCount(content.Span);
        }
        catch (DecoderFallbackException)
        {
            error = "Il file contiene caratteri non validi: la codifica deve essere UTF-8.";
            return null;
        }

        if (content.Span.IndexOfAnyExcept((ReadOnlySpan<byte>)[(byte)' ', (byte)'\t', (byte)'\r', (byte)'\n']) < 0)
        {
            error = "Il file è vuoto.";
            return null;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(content, Options);
        }
        catch (JsonException exception)
        {
            error = exception.LineNumber is long line
                ? "Il file non è un JSON valido: errore alla riga " + (line + 1) + ", posizione " + ((exception.BytePositionInLine ?? 0) + 1) + "."
                : "Il file non è un JSON valido oppure contiene una proprietà ripetuta.";
            return null;
        }
        catch (InvalidOperationException)
        {
            // Nome di proprietà con una sequenza \u incompleta: il controllo dei doppioni non riesce a leggerlo.
            error = "Il file contiene un nome di proprietà con caratteri non validi.";
            return null;
        }

        if (document.RootElement.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
        {
            return document;
        }

        document.Dispose();
        error = "Il file deve contenere un oggetto o un elenco JSON.";
        return null;
    }
}
