using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dem.Json;

namespace Dem.Anagrafiche.JsonProfiles;

public static class JsonProfileRules
{
    /// <summary>Forma salvata del profilo: sempre la stessa per lo stesso contenuto, così l'impronta è confrontabile.</summary>
    /// <exception cref="JsonException">Il testo non è un profilo di questa direzione.</exception>
    public static byte[] Normalize(int direction, string text) => Encoding.UTF8.GetBytes(direction == JsonDirection.Rx
        ? JsonProfileSerializer.Serialize(JsonProfileSerializer.Deserialize(text))
        : JsonProfileSerializer.Serialize(JsonProfileSerializer.DeserializeOutput(text)));

    public static string FingerprintOf(byte[] document) => Convert.ToHexStringLower(SHA256.HashData(document));

    /// <summary>Tutto ciò che impedisce di usare il profilo in produzione.</summary>
    public static IReadOnlyList<string> Problems(int direction, byte[] document, byte[]? contract, string? contractSchema)
    {
        var problems = new List<string>();
        var text = Encoding.UTF8.GetString(document);
        if (direction == JsonDirection.Rx)
        {
            var profile = JsonProfileSerializer.Deserialize(text);
            problems.AddRange(JsonProfileValidator.Validate(profile));
            if (profile.Key is null)
            {
                problems.Add("Manca la chiave del documento: serve a riconoscere una bolla ricevuta due volte.");
            }

            if (profile.FileName is null)
            {
                problems.Add("Manca il nome del file CSV.");
            }
        }
        else
        {
            var profile = JsonProfileSerializer.DeserializeOutput(text);
            problems.AddRange(JsonOutputProfileValidator.Validate(profile));
            if (profile.KeyColumn is null)
            {
                problems.Add("Manca la colonna con la chiave del documento: serve a non inviarlo due volte.");
            }
        }

        if (contract is not null)
        {
            try
            {
                _ = JsonContract.Load(contract, contractSchema!);
            }
            catch (InvalidContractException exception)
            {
                problems.Add("Contratto: " + exception.Message);
            }
        }

        return problems;
    }

    /// <summary>Rischi che non impediscono l'attivazione: non tutti i clienti forniscono uno swagger.</summary>
    public static IReadOnlyList<string> Warnings(int direction, int? contractId) => direction == JsonDirection.Tx && contractId is null
        ? ["Nessun contratto (swagger) collegato: i documenti saranno inviati senza controllarne la conformità."]
        : [];

    /// <summary>Nome libero per una copia: "X copia", poi "X copia 2" e così via.</summary>
    public static string CopyName(string name, IEnumerable<string> existing)
    {
        var taken = existing.Select(item => item.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++)
        {
            var suffix = i == 1 ? " copia" : " copia " + i;
            var candidate = name[..Math.Min(name.Length, JsonProfileLimits.Name - suffix.Length)].TrimEnd() + suffix;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }
}
