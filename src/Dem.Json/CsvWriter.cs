using System.Globalization;
using System.Text;

namespace Dem.Json;

/// <summary>Scrive le righe estratte nel formato indicato dal profilo. Un valore che non ci sta è un errore, non viene adattato.</summary>
internal static class CsvWriter
{
    public static byte[] Write(ExtractedTable table, CsvFormat format, ErrorList errors)
    {
        var encoding = EncodingOf(format.Encoding);
        var newLine = format.NewLine == CsvNewLine.CrLf ? "\r\n" : "\n";
        var output = new StringBuilder();
        if (format.Header)
        {
            AppendLine(output, table.Fields.Select(field => Quote(field.Name, format)), format, newLine);
            CheckHeader(table, encoding, errors);
        }

        var cells = new string[table.Fields.Count];
        for (var row = 0; row < table.Rows.Count; row++)
        {
            for (var i = 0; i < cells.Length; i++)
            {
                var field = table.Fields[i];
                var (text, error) = Format(table.Rows[row].Values[i], field, format, encoding);
                cells[i] = Quote(text, format);
                if (error is not null)
                {
                    errors.Add(new ConversionError(error, row + 1, field.Name, table.Rows[row].Location));
                }
            }

            AppendLine(output, cells, format, newLine);
        }

        // Con errori il testo può non essere codificabile, e comunque non va consegnato.
        return errors.Count > 0 ? [] : [.. encoding.GetPreamble(), .. encoding.GetBytes(output.ToString())];
    }

    public static bool HasUnsafeText(string text, CsvFormat format)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (UnsafeLength(text, i, format) > 0)
            {
                return true;
            }
        }

        return false;
    }

    internal static string? TextOf(object? value, FieldRule field, CsvFormat format)
    {
        var (text, error) = Format(value, field, format, EncodingOf(format.Encoding));
        return error is null ? text : null;
    }

    private static (string Text, string? Error) Format(object? value, FieldRule field, CsvFormat format, Encoding encoding)
    {
        string text;
        switch (value)
        {
            case null:
                return ("", null);
            case decimal number:
                if (field.Decimals is int places && decimal.Round(number, places) != number)
                {
                    return ("", "Il numero " + number.ToString(CultureInfo.InvariantCulture) + " ha più di " + places + " decimali.");
                }

                var pattern = field.Decimals is int fixedPlaces ? "F" + fixedPlaces : "0.############################";
                text = (number == 0 ? 0 : number).ToString(pattern, CultureInfo.InvariantCulture).Replace(".", format.DecimalSeparator, StringComparison.Ordinal);
                break;
            case DateTime date:
                text = date.ToString(field.OutputDateFormat ?? format.DateFormat, CultureInfo.InvariantCulture);
                break;
            default:
                text = (string)value;
                if (HasUnsafeText(text, format))
                {
                    if (format.UnsafeTextReplacement is null)
                    {
                        return ("", "Il testo " + DocumentExtractor.Show(text) + " contiene un carattere che nel CSV sposterebbe le colonne o spezzerebbe la riga.");
                    }

                    text = Replace(text, format);
                }

                break;
        }

        // Il segno meno o le barre di una data possono coincidere con il separatore.
        if (value is not string && HasUnsafeText(text, format))
        {
            return ("", "Il valore " + DocumentExtractor.Show(text) + " contiene il separatore del CSV.");
        }

        if (text.Length == 0 && field.Required)
        {
            return ("", "Il dato è obbligatorio, ma il valore da scrivere è vuoto.");
        }

        if (field.MaxLength is int max && text.Length > max)
        {
            return ("", "Il valore " + DocumentExtractor.Show(text) + " ha " + text.Length + " caratteri: il massimo è " + max + ".");
        }

        return CanEncode(text, encoding) ? (text, null) : ("", "Il testo " + DocumentExtractor.Show(text) + " contiene un carattere non disponibile nella codifica del CSV.");
    }

    /// <summary>Caratteri da trattare in questa posizione; zero se il testo si può scrivere com'è.</summary>
    private static int UnsafeLength(string text, int index, CsvFormat format)
    {
        var character = text[index];
        if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
        {
            return 2;
        }

        // Un a capo tra virgolette è lecito nel CSV, ma molti lettori lavorano una riga alla volta.
        if (char.IsControl(character) || character is '\u2028' or '\u2029')
        {
            return 1;
        }

        if (format.Quoting != CsvQuoting.Never)
        {
            return 0;
        }

        if (character == '"')
        {
            return 1;
        }

        return string.CompareOrdinal(text, index, format.Separator, 0, format.Separator.Length) == 0 ? format.Separator.Length : 0;
    }

    private static string Replace(string text, CsvFormat format)
    {
        var output = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length;)
        {
            var length = UnsafeLength(text, i, format);
            if (length == 0)
            {
                output.Append(text[i]);
                i++;
                continue;
            }

            output.Append(format.UnsafeTextReplacement);
            i += length;
        }

        return output.ToString();
    }

    private static string Quote(string text, CsvFormat format)
    {
        var needed = format.Quoting switch
        {
            CsvQuoting.Always => true,
            CsvQuoting.WhenNeeded => text.Contains('"', StringComparison.Ordinal) || text.Contains(format.Separator, StringComparison.Ordinal),
            _ => false
        };
        return needed ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : text;
    }

    private static void AppendLine(StringBuilder output, IEnumerable<string> cells, CsvFormat format, string newLine)
    {
        output.AppendJoin(format.Separator, cells);
        if (format.TrailingSeparator)
        {
            output.Append(format.Separator);
        }

        output.Append(newLine);
    }

    private static void CheckHeader(ExtractedTable table, Encoding encoding, ErrorList errors)
    {
        foreach (var field in table.Fields.Where(field => !CanEncode(field.Name, encoding)))
        {
            errors.Add(new ConversionError("Il nome del campo contiene un carattere non disponibile nella codifica del CSV.", Field: field.Name));
        }
    }

    private static bool CanEncode(string text, Encoding encoding)
    {
        try
        {
            _ = encoding.GetByteCount(text);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    internal static Encoding EncodingOf(CsvEncoding encoding) => encoding switch
    {
        CsvEncoding.Utf8 => new UTF8Encoding(false, true),
        CsvEncoding.Utf8Bom => new UTF8Encoding(true, true),
        CsvEncoding.Windows1252 => CodePagesEncodingProvider.Instance.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!,
        _ => throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "Codifica non prevista.")
    };
}
