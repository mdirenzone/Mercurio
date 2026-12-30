using System.Globalization;

namespace Dem.Json;

/// <summary>
/// Controlla i formati di data. Quelli di .NET distinguono maiuscole e minuscole e non segnalano gli scambi:
/// con <c>ddmmYYYY</c> scriverebbe i minuti al posto del mese e il testo "YYYY" al posto dell'anno.
/// </summary>
internal static class DateFormats
{
    private const string Hint = "usare dd per il giorno, MM per il mese (mm indica i minuti), yyyy per l'anno, HH per le ore";

    private static readonly DateTime[] Samples = [new(2026, 1, 24, 23, 34, 45), new(2031, 11, 2, 1, 5, 6)];

    /// <summary>Formato per scrivere una data: può essere parziale, per esempio il solo anno.</summary>
    public static string? WritingError(string? format)
    {
        if (format is null || format.Length < 2)
        {
            return "manca o è troppo corto; " + Hint;
        }

        var letters = new HashSet<char>();
        for (var i = 0; i < format.Length; i++)
        {
            switch (format[i])
            {
                case '\'' or '"':
                    var end = format.IndexOf(format[i], i + 1);
                    if (end < 0)
                    {
                        return "ha virgolette non chiuse";
                    }

                    i = end;
                    break;
                case '\\' or '%':
                    return "contiene un carattere non ammesso";
                case var letter when char.IsLetter(letter):
                    letters.Add(letter);
                    break;
            }
        }

        // T e Z compaiono come testo nelle date ISO.
        if (letters.Any(letter => !"dMyHhmsfFtzKTZ".Contains(letter, StringComparison.Ordinal)))
        {
            return "contiene lettere non previste; " + Hint;
        }

        if (letters.Contains('m') && !letters.Contains('H') && !letters.Contains('h'))
        {
            return "indica i minuti senza le ore; " + Hint;
        }

        if (letters.Contains('h') && !letters.Contains('t'))
        {
            return "indica ore da 1 a 12 senza dire se mattina o pomeriggio; " + Hint;
        }

        try
        {
            _ = Samples[0].ToString(format, CultureInfo.InvariantCulture);
            return null;
        }
        catch (FormatException)
        {
            return "non è valido; " + Hint;
        }
    }

    /// <summary>Formato per leggere una data: deve contenere giorno, mese e anno, altrimenti la parte mancante sarebbe inventata.</summary>
    public static string? ReadingError(string? format)
    {
        if (WritingError(format) is string error)
        {
            return error;
        }

        return Array.TrueForAll(Samples, sample => ValueParser.TryDate(sample.ToString(format, CultureInfo.InvariantCulture), [format!], out var read) && read.Date == sample.Date)
            ? null
            : "non basta a ricavare giorno, mese e anno; " + Hint;
    }
}
