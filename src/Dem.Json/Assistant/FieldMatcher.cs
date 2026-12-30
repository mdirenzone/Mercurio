using System.Text;

namespace Dem.Json;

/// <summary>Un campo da riempire.</summary>
public sealed record FieldHint(string Name, FieldType Type);

/// <summary>Sorgente già usata in un altro profilo per un campo con lo stesso nome.</summary>
public sealed record KnownSource(string Field, ValueSource Source, string Profile);

/// <param name="Chosen">Posizione del dato proposto, oppure nullo se nessuno è abbastanza sicuro.</param>
/// <param name="Reason">
/// Perché è stato proposto: known (già usato in un altro profilo), name (stesso nome), similar (nome affine) oppure
/// shared (affine, ma proposto anche per altri campi: va guardato uno per uno). L'operatore deve comunque confermare.
/// </param>
/// <param name="Others">Altri dati plausibili, dal più probabile.</param>
public sealed record FieldProposal(string Field, int? Chosen, string? Reason, string? Detail, IReadOnlyList<int> Others);

/// <summary>
/// Propone da dove leggere ogni campo, confrontando nomi e forma dei valori. Il dizionario contiene solo parole
/// di uso generale: ciò che è proprio di un cliente si impara dai profili già attivi.
/// </summary>
public static class FieldMatcher
{
    private const int MaxOthers = 6;

    // Ogni riga è un concetto: parole che nei documenti indicano la stessa cosa.
    private static readonly string[][] Concepts =
    [
        ["quantita", "quantity", "qta", "qty", "metri", "lunghezza"],
        ["lunghezza", "length"],
        ["bagno", "batch", "lotto", "dyelot"],
        ["articolo", "article", "style", "prodotto", "productcode"],
        ["colore", "color", "colour"],
        ["ordine", "order"],
        ["stagione", "season"],
        ["pesogm2", "gm2"],
        ["pesogml", "pesolineare", "linearweight"],
        ["peso", "weight"],
        ["altezza", "height", "width", "larghezza"],
        ["data", "date"],
        ["nota", "note", "remark"],
        ["cliente", "customer"],
        ["fornitore", "supplier", "vendor"],
        ["mittente", "sender", "source"],
        ["bolla", "deliverynote", "ddt", "documentnumber", "shipmentnumber"],
        ["pezza", "piece", "sku", "roll"],
        ["magazzino", "warehouse", "plant"],
        ["ubicazione", "location"],
        ["prezzo", "price"],
        ["importo", "amount", "totale"],
        ["valuta", "currency"],
        ["riga", "line"],
        ["descrizione", "description"],
        ["bonifico", "allowance"],
        ["causale", "reason"],
        ["numero", "number"]
    ];

    public static IReadOnlyList<FieldProposal> Propose(IReadOnlyList<FieldHint> fields, IReadOnlyList<SourceCandidate> candidates, IReadOnlyList<KnownSource> known)
    {
        var keys = candidates.Select(candidate => KeyOf(candidate.Source)).ToList();
        var texts = candidates.Select(candidate => TextOf(candidate.Source)).ToList();
        var proposals = fields.Select(field => Propose(field, candidates, keys, texts, known)).ToList();
        var shared = proposals.Where(proposal => proposal.Chosen is not null).GroupBy(proposal => proposal.Chosen).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        return [.. proposals.Select(proposal => proposal is { Chosen: not null, Reason: not "known" } && shared.Contains(proposal.Chosen) ? proposal with { Reason = "shared" } : proposal)];
    }

    private static FieldProposal Propose(FieldHint field, IReadOnlyList<SourceCandidate> candidates, List<string> keys, List<(string Last, string All)> texts, IReadOnlyList<KnownSource> known)
    {
        foreach (var source in known.Where(item => string.Equals(item.Field, field.Name, StringComparison.OrdinalIgnoreCase)))
        {
            var index = keys.IndexOf(KeyOf(source.Source));
            if (index >= 0 && Fits(field, candidates[index]))
            {
                return new FieldProposal(field.Name, index, "known", source.Profile, []);
            }
        }

        var name = Normalize(field.Name);
        var ranked = Enumerable.Range(0, candidates.Count)
            .Where(index => Fits(field, candidates[index]))
            .Select(index => (Index: index, Score: Score(name, field, texts[index], candidates[index])))
            .Where(item => item.Score >= 1)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => candidates[item.Index].Source.Lookups?.Count ?? 0)
            .Take(MaxOthers + 1)
            .ToList();
        if (ranked.Count == 0)
        {
            return new FieldProposal(field.Name, null, null, null, []);
        }

        // Due candidati simili: scegliere spetta all'operatore.
        var sure = ranked[0].Score >= 1.25 && (ranked.Count == 1 || ranked[0].Score >= ranked[1].Score + 0.75);
        return new FieldProposal(
            field.Name,
            sure ? ranked[0].Index : null,
            sure ? (ranked[0].Score >= 50 ? "name" : "similar") : null,
            null,
            [.. ranked.Skip(sure ? 1 : 0).Take(MaxOthers).Select(item => item.Index)]);
    }

    private static bool Fits(FieldHint field, SourceCandidate candidate) => candidate.Conflict is null && field.Type switch
    {
        FieldType.Number => candidate.Kind != "boolean" && candidate.Numbers.Formats.Count > 0,
        FieldType.Date => candidate.Dates.Formats.Count > 0,
        _ => true
    };

    private static double Score(string name, FieldHint field, (string Last, string All) text, SourceCandidate candidate)
    {
        if (name.Length > 2 && (text.Last == name || text.All.EndsWith("|" + name, StringComparison.Ordinal)))
        {
            return 50;
        }

        double score = 0;
        foreach (var concept in Concepts)
        {
            var wanted = concept.Any(word => name.Contains(word, StringComparison.Ordinal));
            var inLast = concept.Any(word => text.Last.Contains(word, StringComparison.Ordinal));
            var inPath = inLast || concept.Any(word => text.All.Contains(word, StringComparison.Ordinal));
            score += (wanted, inLast, inPath) switch
            {
                (true, true, _) => 2,
                (true, false, true) => 1,
                (false, true, _) => -1,
                _ => 0
            };
        }

        if (score <= 0)
        {
            return 0;
        }

        // Copertura e vicinanza alla riga da sole non bastano mai a proporre un dato: ordinano quelli già affini per nome.
        var near = candidate.Source.Lookups is null || !candidate.Source.Lookups.Any(lookup => lookup.Where.Any(condition => condition.Other is not null));
        var alwaysZero = field.Type == FieldType.Number && candidate.Samples.All(sample => sample.All(character => character is '0' or '.' or ','));
        return score + (candidate.Filled == candidate.Rows ? 0.25 : 0) + (near ? 0.5 : 0) - (alwaysZero ? 0.5 : 0);
    }

    /// <summary>Nome del dato: ultima proprietà e, per gli attributi, il codice che li distingue.</summary>
    private static (string Last, string All) TextOf(ValueSource source)
    {
        var codes = (source.Lookups ?? []).SelectMany(lookup => lookup.Where).Where(condition => condition.Constant is not null).Select(condition => Normalize(condition.Constant!)).ToList();
        var parts = JsonPointer.Parse(source.Path).Segments.Select(Normalize).Where(part => part.Length > 0).ToList();
        var last = codes.Count > 0 ? codes[^1] : parts.LastOrDefault() ?? "";
        return (last, string.Join('|', codes.Concat(parts)));
    }

    /// <summary>Solo lettere e cifre minuscole: "BAU_BOL-DATA" e "bauBolData" diventano uguali.</summary>
    private static string Normalize(string name)
    {
        var output = new StringBuilder(name.Length);
        foreach (var character in name.Normalize(NormalizationForm.FormD).Where(char.IsAsciiLetterOrDigit))
        {
            output.Append(char.ToLowerInvariant(character));
        }

        return output.ToString();
    }

    private static string KeyOf(ValueSource source) => CompositeKey.Of(
    [
        source.Level.ToString(System.Globalization.CultureInfo.InvariantCulture),
        source.Path,
        .. (source.Lookups ?? []).SelectMany(lookup => new[] { lookup.List }.Concat(lookup.Where.SelectMany(condition => new[]
        {
            condition.Path, condition.Constant ?? "", condition.Other is null ? "" : condition.Other.Level + condition.Other.Path
        })))
    ]);
}
