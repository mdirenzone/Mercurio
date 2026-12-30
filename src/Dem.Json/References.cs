namespace Dem.Json;

/// <summary>
/// Dato di un documento ricevuto da conservare perché servirà nelle risposte, per esempio l'identificativo
/// assegnato dal mittente o il numero di riga.
/// </summary>
/// <param name="Keys">Campi del profilo che lo identificano, con il valore scritto nel CSV.</param>
public sealed record ReferenceRule(string Name, IReadOnlyList<string> Keys, ValueSource Value);

public sealed record ReferenceValue(string Name, IReadOnlyList<string> Keys, string Value);

/// <summary>Riferimenti conservati. Restituisce tutti i valori trovati: se sono diversi, decide chi li usa.</summary>
public interface IReferenceSource
{
    IReadOnlyList<string> Find(string name, IReadOnlyList<string> keys);
}

public sealed class ReferenceSet(IEnumerable<ReferenceValue> values) : IReferenceSource
{
    public static readonly ReferenceSet Empty = new([]);

    private readonly ILookup<string, string> _values = values.ToLookup(item => KeyOf(item.Name, item.Keys), item => item.Value, StringComparer.Ordinal);

    public IReadOnlyList<string> Find(string name, IReadOnlyList<string> keys) =>
        [.. _values[KeyOf(name, keys)].Distinct(StringComparer.Ordinal)];

    private static string KeyOf(string name, IReadOnlyList<string> keys) => CompositeKey.Of([name, .. keys]);
}

internal static class CompositeKey
{
    // La lunghezza davanti a ogni parte evita che ("a", "bc") e ("ab", "c") coincidano.
    public static string Of(IEnumerable<string> parts) => string.Concat(parts.Select(part => part.Length + ":" + part));
}
