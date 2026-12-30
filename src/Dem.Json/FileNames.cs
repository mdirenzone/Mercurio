using System.Globalization;
using System.Text;

namespace Dem.Json;

/// <summary>Nome del file da consegnare, ricavato dalla chiave del documento.</summary>
internal static class FileNames
{
    public const string KeyMark = "[key]";

    private const int MaxLength = 200;
    private const string Forbidden = "<>:\"/\\|?*%";

    /// <returns>Il motivo per cui il modello non è valido, oppure nullo.</returns>
    public static string? PatternError(string pattern)
    {
        if (pattern.Split(KeyMark).Length != 2)
        {
            return "deve contenere una volta " + KeyMark + ": senza la chiave un documento sovrascriverebbe l'altro";
        }

        if (pattern.Any(character => char.IsControl(character) || Forbidden.Contains(character, StringComparison.Ordinal)))
        {
            return "contiene un carattere non ammesso nei nomi di file";
        }

        return pattern[^1] is '.' or ' ' || pattern[0] == ' ' ? "non può iniziare con uno spazio né finire con un punto o uno spazio" : null;
    }

    public static string? Build(string pattern, string key, out string? error)
    {
        var name = pattern.Replace(KeyMark, Encode(key), StringComparison.Ordinal);
        error = name.Length > MaxLength ? "La chiave del documento è troppo lunga per il nome del file." : null;
        return error is null ? name : null;
    }

    /// <summary>
    /// Sostituisce i caratteri non ammessi con il loro codice. Con un segno unico, "A/1" e "A:1" darebbero lo stesso file.
    /// </summary>
    private static string Encode(string key)
    {
        var output = new StringBuilder(key.Length);
        foreach (var rune in key.EnumerateRunes())
        {
            if (rune.IsAscii && (Rune.IsLetterOrDigit(rune) || rune.Value is '-' or '_' or '.'))
            {
                output.Append((char)rune.Value);
                continue;
            }

            foreach (var part in Encoding.UTF8.GetBytes(rune.ToString()))
            {
                output.Append('%').Append(part.ToString("X2", CultureInfo.InvariantCulture));
            }
        }

        return output.ToString();
    }
}
