using System.Globalization;

namespace Dem.Json;

/// <summary>Trasforma un testo nel valore del campo. Non arrotonda, non tronca e non indovina.</summary>
internal static class ValueParser
{
    // Oltre 28 cifre significative, o 28 decimali, decimal arrotonda senza segnalarlo.
    private const int MaxDigits = 28;

    public static bool TryNumber(string text, string? decimalSeparator, string? thousandSeparator, out decimal value)
    {
        value = 0;
        var clean = text.Trim();
        if (!string.IsNullOrEmpty(thousandSeparator) && clean.Contains(thousandSeparator, StringComparison.Ordinal))
        {
            if (!ValidGroups(clean, decimalSeparator, thousandSeparator))
            {
                return false;
            }

            clean = clean.Replace(thousandSeparator, "", StringComparison.Ordinal);
        }

        if (!string.IsNullOrEmpty(decimalSeparator) && decimalSeparator != ".")
        {
            if (clean.Contains('.', StringComparison.Ordinal))
            {
                return false;
            }

            clean = clean.Replace(decimalSeparator, ".", StringComparison.Ordinal);
        }

        return TryInvariant(clean, out value);
    }

    /// <summary>Numero scritto con la sintassi JSON, esponente compreso.</summary>
    public static bool TryInvariant(string text, out decimal value)
    {
        return decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out value)
            && FitsExactly(text);
    }

    private static bool FitsExactly(string text)
    {
        var exponent = 0;
        var mantissa = text.TrimStart('+', '-');
        var mark = mantissa.IndexOfAny(['e', 'E']);
        if (mark >= 0)
        {
            if (!int.TryParse(mantissa.AsSpan(mark + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
            {
                return false;
            }

            mantissa = mantissa[..mark];
        }

        var point = mantissa.IndexOf('.', StringComparison.Ordinal);
        long decimals = point < 0 ? 0 : mantissa.Length - point - 1;
        var digits = mantissa.Replace(".", "", StringComparison.Ordinal).TrimStart('0');
        var significant = digits.TrimEnd('0');
        decimals -= digits.Length - significant.Length;
        return significant.Length == 0 || (significant.Length <= MaxDigits && decimals - exponent <= MaxDigits);
    }

    public static bool TryDate(string text, IReadOnlyList<string> formats, out DateTime value)
    {
        value = default;
        // DateTimeOffset conserva l'ora scritta nel documento, senza convertirla nel fuso del server.
        if (!DateTimeOffset.TryParseExact(text.Trim(), [.. formats], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return false;
        }

        value = parsed.DateTime;
        return true;
    }

    private static bool ValidGroups(string text, string? decimalSeparator, string thousandSeparator)
    {
        var whole = text.TrimStart('+', '-');
        var cut = string.IsNullOrEmpty(decimalSeparator) ? -1 : whole.IndexOf(decimalSeparator, StringComparison.Ordinal);
        if (cut >= 0)
        {
            whole = whole[..cut];
            if (text.LastIndexOf(thousandSeparator, StringComparison.Ordinal) > text.IndexOf(decimalSeparator!, StringComparison.Ordinal))
            {
                return false;
            }
        }

        var groups = whole.Split(thousandSeparator);
        return groups[0].Length is >= 1 and <= 3 && groups.Skip(1).All(group => group.Length == 3);
    }
}
