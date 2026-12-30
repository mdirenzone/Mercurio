using System.Text;

namespace Dem.Json;

internal sealed record CsvRow(int Number, IReadOnlyList<string> Cells);

internal sealed record CsvContent(IReadOnlyList<string> Columns, IReadOnlyList<CsvRow> Rows);

/// <summary>Lettura severa: una riga con una colonna in più o in meno ferma il documento, perché i valori sarebbero spostati.</summary>
internal static class CsvReader
{
    public static CsvContent? Read(ReadOnlyMemory<byte> content, CsvFormat format, IReadOnlyList<string>? expected, int maxBytes, ErrorList errors)
    {
        if (content.Length > maxBytes)
        {
            errors.Add(new ConversionError("Il file supera la dimensione massima di " + (maxBytes / 1024 / 1024) + " MB."));
            return null;
        }

        var bytes = content.Span;
        if (format.Encoding != CsvEncoding.Windows1252 && bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            bytes = bytes[3..];
        }

        string text;
        try
        {
            text = CsvWriter.EncodingOf(format.Encoding).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            errors.Add(new ConversionError("Il file contiene caratteri non validi per la codifica indicata nel profilo."));
            return null;
        }

        var lines = format.Quoting == CsvQuoting.Never ? SplitPlain(text, format.Separator) : SplitQuoted(text, format.Separator, errors);
        if (lines is null)
        {
            return null;
        }

        return Check(lines, format, expected, errors);
    }

    private static CsvContent? Check(List<List<string>> lines, CsvFormat format, IReadOnlyList<string>? expected, ErrorList errors)
    {
        if (format.TrailingSeparator)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Count < 2 || lines[i][^1].Length > 0)
                {
                    errors.Add(new ConversionError("La riga " + (i + 1) + " del file non termina con il separatore."));
                    return null;
                }

                lines[i].RemoveAt(lines[i].Count - 1);
            }
        }

        var columns = expected;
        if (format.Header)
        {
            if (lines.Count == 0)
            {
                errors.Add(new ConversionError("Il file è vuoto."));
                return null;
            }

            List<string> header = [.. lines[0].Select(name => name.Trim())];
            lines.RemoveAt(0);
            if (header.GroupBy(name => name, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1) is { } repeated)
            {
                errors.Add(new ConversionError("La colonna \"" + repeated.Key + "\" compare più volte nell'intestazione."));
                return null;
            }

            if (expected is not null && !header.SequenceEqual(expected, StringComparer.Ordinal))
            {
                errors.Add(new ConversionError("L'intestazione non corrisponde alle colonne del profilo: il tracciato potrebbe essere cambiato."));
                return null;
            }

            columns = header;
        }

        if (lines.Count == 0)
        {
            errors.Add(new ConversionError("Il file non contiene righe."));
            return null;
        }

        var rows = new List<CsvRow>(lines.Count);
        foreach (var cells in lines)
        {
            var number = rows.Count + 1;
            if (cells.Count != columns!.Count)
            {
                errors.Add(new ConversionError("La riga ha " + cells.Count + " colonne invece di " + columns.Count + ".", number));
            }
            else if (format.Quoting == CsvQuoting.Never && cells.FindIndex(cell => cell.Trim() is { Length: > 1 } text && text[0] == '"' && text[^1] == '"') is >= 0 and var quoted)
            {
                // Senza questo controllo le virgolette finirebbero nel documento come parte del valore.
                errors.Add(new ConversionError("Il valore è tra virgolette, ma il profilo dice che il CSV non le usa.", number, columns[quoted]));
            }

            rows.Add(new CsvRow(number, cells));
        }

        return errors.Count == 0 ? new CsvContent(columns!, rows) : null;
    }

    private static List<List<string>> SplitPlain(string text, string separator)
    {
        var lines = text.Split('\n').Select(line => line.EndsWith('\r') ? line[..^1] : line).ToList();
        if (lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return [.. lines.Select(line => line.Split(separator).ToList())];
    }

    private static List<List<string>>? SplitQuoted(string text, string separator, ErrorList errors)
    {
        var lines = new List<List<string>>();
        var cells = new List<string>();
        var position = 0;
        while (position < text.Length)
        {
            string cell;
            if (text[position] == '"')
            {
                var value = new StringBuilder();
                position++;
                while (true)
                {
                    var quote = text.IndexOf('"', position);
                    if (quote < 0)
                    {
                        errors.Add(new ConversionError("Alla riga " + (lines.Count + 1) + " del file le virgolette non vengono chiuse."));
                        return null;
                    }

                    value.Append(text, position, quote - position);
                    position = quote + 1;
                    if (position >= text.Length || text[position] != '"')
                    {
                        break;
                    }

                    value.Append('"');
                    position++;
                }

                cell = value.ToString();
            }
            else
            {
                var start = position;
                while (position < text.Length && !AtSeparator(text, position, separator) && LineBreak(text, position) == 0)
                {
                    if (text[position] == '"')
                    {
                        errors.Add(new ConversionError("Alla riga " + (lines.Count + 1) + " del file ci sono virgolette in un punto non ammesso."));
                        return null;
                    }

                    position++;
                }

                cell = text[start..position];
            }

            cells.Add(cell);
            if (position == text.Length)
            {
                break;
            }

            if (AtSeparator(text, position, separator))
            {
                position += separator.Length;
                // Il separatore a fine file lascia un'ultima colonna vuota.
                if (position == text.Length)
                {
                    cells.Add("");
                }

                continue;
            }

            var lineBreak = LineBreak(text, position);
            if (lineBreak == 0)
            {
                errors.Add(new ConversionError("Alla riga " + (lines.Count + 1) + " del file c'è del testo dopo le virgolette di chiusura."));
                return null;
            }

            position += lineBreak;
            lines.Add(cells);
            cells = [];
            // Una riga che finisce con il separatore prima dell'a capo ha già la sua colonna vuota.
        }

        if (cells.Count > 0)
        {
            lines.Add(cells);
        }

        return lines;
    }

    private static bool AtSeparator(string text, int position, string separator) =>
        string.CompareOrdinal(text, position, separator, 0, separator.Length) == 0;

    private static int LineBreak(string text, int position) => text[position] switch
    {
        '\n' => 1,
        '\r' when position + 1 < text.Length && text[position + 1] == '\n' => 2,
        _ => 0
    };
}
