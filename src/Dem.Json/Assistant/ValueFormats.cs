using System.Globalization;

namespace Dem.Json;

public sealed record NumberFormat(string DecimalSeparator, string? ThousandSeparator);

/// <param name="Ambiguous">Più formati leggono gli stessi valori in modo diverso: deve scegliere l'operatore.</param>
public sealed record FormatGuess<T>(IReadOnlyList<T> Formats, bool Ambiguous);

/// <summary>Formati compatibili con tutti i valori di esempio. Non sceglie: segnala quando la scelta non è sicura.</summary>
public static class ValueFormats
{
    private static readonly string[] Dates =
    [
        "yyyy-MM-dd", "dd/MM/yyyy", "MM/dd/yyyy", "yyyyMMdd", "ddMMyyyy", "MMddyyyy", "dd-MM-yyyy", "MM-dd-yyyy", "dd.MM.yyyy", "yyyy/MM/dd",
        "d/M/yyyy", "M/d/yyyy", "dd/MM/yy", "MM/dd/yy", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ssK", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
        "yyyy-MM-ddTHH:mmK", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss", "yyyyMMddHHmmss"
    ];

    // Solo per scrivere: la Z è testo, quindi l'ora non viene convertita.
    private static readonly string[] Written = [.. Dates, "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.fffZ", "yyyy-MM-ddTHH:mm:ss.fff"];

    private static readonly NumberFormat[] Numbers = [new(".", null), new(",", null), new(",", "."), new(".", ",")];

    public static FormatGuess<string> DatesOf(IReadOnlyList<string> values)
    {
        if (values.Count == 0 || values.Any(value => value.Trim().Length < 6))
        {
            return new([], false);
        }

        var formats = Dates.Where(format => values.All(value => ValueParser.TryDate(value, [format], out _))).ToList();
        return new(formats, formats.Count > 1 && values.Any(value => formats.Select(format => DateOf(value, format)).Distinct().Count() > 1));
    }

    public static FormatGuess<NumberFormat> NumbersOf(IReadOnlyList<string> values)
    {
        if (values.Count == 0)
        {
            return new([], false);
        }

        var formats = Numbers.Where(format => values.All(value => Parse(value, format) is not null)).ToList();
        var ambiguous = formats.Count > 1 && values.Any(value => formats.Select(format => Parse(value, format)).Distinct().Count() > 1);
        // Senza separatori nei valori ogni formato è uguale all'altro: basta il primo.
        return new(ambiguous ? formats : [.. formats.Take(1)], ambiguous);
    }

    /// <summary>Formato che riscrive le date esattamente come nell'esempio.</summary>
    internal static string? WritingFormat(IReadOnlyList<(string Text, DateTime Date)> values) =>
        Written.FirstOrDefault(format => values.All(value => value.Date.ToString(format, CultureInfo.InvariantCulture) == value.Text));

    private static DateTime DateOf(string value, string format) => ValueParser.TryDate(value, [format], out var date) ? date : default;

    private static decimal? Parse(string value, NumberFormat format) =>
        // Un esponente in un testo è quasi sempre un codice, per esempio "12E5".
        value.Any(char.IsLetter) || !ValueParser.TryNumber(value, format.DecimalSeparator, format.ThousandSeparator, out var number) ? null : number;

    internal static string Invariant(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}
