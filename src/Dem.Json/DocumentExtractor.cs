using System.Globalization;
using System.Text.Json;

namespace Dem.Json;

/// <summary>Applica le regole del profilo a un documento. Vale per una sola conversione.</summary>
internal sealed class DocumentExtractor
{
    private readonly CompiledProfile _profile;
    private readonly ErrorList _errors;
    private readonly List<ExtractedRow> _rows = [];
    private readonly List<ReferenceValue> _references = [];
    private readonly HashSet<string> _knownReferences = new(StringComparer.Ordinal);
    private readonly Dictionary<CompiledLookup, Dictionary<string, List<JsonElement>>> _indexes = [];

    public DocumentExtractor(CompiledProfile profile, ErrorList errors)
    {
        _profile = profile;
        _errors = errors;
    }

    public IReadOnlyList<ReferenceValue> References => _references;

    public bool Recognizes(JsonElement root)
    {
        JsonElement[] levels = [root];
        return _profile.Recognition.All(condition => Matches(root, condition, levels));
    }

    public string? ReadKey(JsonElement root)
    {
        if (_profile.Key is null)
        {
            return null;
        }

        var (element, error) = Read(_profile.Key, [root]);
        if (error is null && element is JsonElement key)
        {
            return TextOf(key)!.Trim();
        }

        _errors.Add(new ConversionError(error ?? "La chiave del documento manca o è vuota.", Field: "chiave documento"));
        return null;
    }

    public IReadOnlyList<ExtractedRow> Extract(JsonElement root)
    {
        Walk([root], "");
        if (_rows.Count == 0 && _errors.Count == 0)
        {
            _errors.Add(new ConversionError("Il documento non contiene righe."));
        }

        return _rows;
    }

    private void Walk(JsonElement[] levels, string location)
    {
        var depth = levels.Length - 1;
        if (depth == _profile.Rows.Count)
        {
            ReadRow(levels, location);
            return;
        }

        var (list, name, allowEmpty) = _profile.Rows[depth];
        var found = list.Find(levels[depth]);
        var place = location + name;
        if (found is JsonElement element && element.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object or JsonValueKind.Null))
        {
            _errors.Add(new ConversionError("Qui è previsto un elenco, ma c'è un valore semplice.", Location: place));
            return;
        }

        var items = Items(found);
        if (items.Count == 0)
        {
            if (!allowEmpty)
            {
                _errors.Add(new ConversionError("L'elenco da cui si ricavano le righe manca oppure è vuoto.", Location: place));
            }

            return;
        }

        var isArray = found!.Value.ValueKind == JsonValueKind.Array;
        for (var i = 0; i < items.Count; i++)
        {
            var itemPlace = isArray ? place + "/" + i.ToString(CultureInfo.InvariantCulture) : place;
            if (items[i].ValueKind == JsonValueKind.Null)
            {
                _errors.Add(new ConversionError("Un elemento dell'elenco è nullo.", Location: itemPlace));
                continue;
            }

            Walk([.. levels, items[i]], itemPlace);
        }
    }

    private void ReadRow(JsonElement[] levels, string location)
    {
        var number = _rows.Count + 1;
        var values = new object?[_profile.Fields.Count];
        for (var i = 0; i < values.Length; i++)
        {
            var field = _profile.Fields[i];
            var (value, error) = ReadField(field, levels);
            values[i] = value;
            if (error is not null)
            {
                _errors.Add(new ConversionError(error, number, field.Rule.Name, location));
            }
        }

        foreach (var reference in _profile.References)
        {
            ReadReference(reference, levels, values, number, location);
        }

        _rows.Add(new ExtractedRow(location, values));
    }

    private void ReadReference(CompiledReference reference, JsonElement[] levels, object?[] values, int row, string location)
    {
        var (element, error) = Read(reference.Value, levels);
        if (error is null && element is null)
        {
            error = "Il dato da conservare per le risposte manca o è vuoto.";
        }

        if (error is not null)
        {
            _errors.Add(new ConversionError(error, row, reference.Name, location));
            return;
        }

        // La chiave è il testo che finisce nel CSV: è quello che tornerà nei documenti in uscita.
        var keys = reference.Keys.Select(index => CsvWriter.TextOf(values[index], _profile.Fields[index].Rule, _profile.Csv)).ToArray();
        if (keys.Any(string.IsNullOrEmpty))
        {
            _errors.Add(new ConversionError("Non si può conservare il dato per le risposte: manca un campo chiave.", row, reference.Name, location));
            return;
        }

        var value = new ReferenceValue(reference.Name, keys!, TextOf(element!.Value)!.Trim());
        // I dati di testata si ripetono su ogni riga: si conservano una volta sola.
        if (_knownReferences.Add(CompositeKey.Of([value.Name, value.Value, .. value.Keys])))
        {
            _references.Add(value);
        }
    }

    private (object? Value, string? Error) ReadField(CompiledField field, JsonElement[] levels)
    {
        foreach (var source in field.Sources)
        {
            var (element, error) = Read(source, levels);
            if (error is not null)
            {
                return (null, error);
            }

            if (element is JsonElement found)
            {
                return Convert(field.Rule, found);
            }
        }

        if (field.Default is not null)
        {
            return (field.Default, null);
        }

        return field.Rule.Required ? (null, "Il dato è obbligatorio, ma nel documento manca o è vuoto.") : (null, null);
    }

    internal (JsonElement? Element, string? Error) Read(CompiledSource source, JsonElement[] levels)
    {
        var origin = levels[source.Level];
        if (origin.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array) && (source.Lookups.Count > 0 || !source.Path.IsEmpty))
        {
            return (null, "Qui è previsto un oggetto, ma c'è un valore semplice.");
        }

        List<JsonElement> candidates = [origin];
        for (var i = 0; i < source.Lookups.Count; i++)
        {
            var lookup = source.Lookups[i];
            candidates = i == 0 && source.Level == 0 && lookup.Where.Count > 0
                ? FindIndexed(levels[0], lookup, levels)
                : [.. candidates.SelectMany(start => Items(lookup.List.Find(start))).Where(item => lookup.Where.All(condition => Matches(item, condition, levels)))];
        }

        JsonElement? result = null;
        string? text = null;
        foreach (var candidate in candidates)
        {
            if (source.Path.Find(candidate) is not JsonElement value || value.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            if (value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            {
                return (null, "Qui è previsto un valore semplice, ma c'è un oggetto o un elenco.");
            }

            if (TextOf(value) is not string current)
            {
                return (null, "Il testo contiene caratteri non validi.");
            }

            if (string.IsNullOrWhiteSpace(current))
            {
                continue;
            }

            if (text is not null && !string.Equals(text, current, StringComparison.Ordinal))
            {
                return (null, "Il documento contiene più valori possibili: " + Show(text) + " e " + Show(current) + ".");
            }

            text = current;
            result = value;
        }

        return (result, null);
    }

    /// <summary>
    /// Gli elenchi a livello di documento sono gli stessi per ogni riga: un indice sulla prima condizione
    /// evita di riscorrerli tutti ogni volta.
    /// </summary>
    private List<JsonElement> FindIndexed(JsonElement root, CompiledLookup lookup, JsonElement[] levels)
    {
        var first = lookup.Where[0];
        if (!_indexes.TryGetValue(lookup, out var index))
        {
            index = new Dictionary<string, List<JsonElement>>(first.Comparer);
            foreach (var item in Items(lookup.List.Find(root)))
            {
                if (SimpleText(first.Path.Find(item)) is not string key)
                {
                    continue;
                }

                if (!index.TryGetValue(key, out var group))
                {
                    index[key] = group = [];
                }

                group.Add(item);
            }

            _indexes[lookup] = index;
        }

        if (Expected(first, levels) is not string wanted || !index.TryGetValue(wanted, out var matches))
        {
            return [];
        }

        return lookup.Where.Count == 1
            ? matches
            : [.. matches.Where(item => lookup.Where.Skip(1).All(condition => Matches(item, condition, levels)))];
    }

    private static bool Matches(JsonElement item, CompiledCondition condition, JsonElement[] levels) =>
        SimpleText(condition.Path.Find(item)) is string actual
        && Expected(condition, levels) is string expected
        && condition.Comparer.Equals(actual, expected);

    private static string? Expected(CompiledCondition condition, JsonElement[] levels) =>
        condition.Other is { } other ? SimpleText(other.Path.Find(levels[other.Level])) : condition.Constant;

    /// <summary>Un oggetto al posto dell'elenco vale come elenco di un elemento: capita nei JSON ricavati da XML.</summary>
    internal static IReadOnlyList<JsonElement> Items(JsonElement? list) => list?.ValueKind switch
    {
        JsonValueKind.Array => [.. list.Value.EnumerateArray()],
        JsonValueKind.Object => [list.Value],
        _ => []
    };

    /// <summary>Testo da confrontare: senza spazi esterni, come i valori scritti. Un testo vuoto vale come assente.</summary>
    private static string? SimpleText(JsonElement? element) =>
        element is { ValueKind: JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False } value
        && TextOf(value)?.Trim() is { Length: > 0 } text
            ? text
            : null;

    internal static string? TextOf(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                try
                {
                    return value.GetString();
                }
                catch (InvalidOperationException)
                {
                    // Sequenza \u incompleta: il JSON è formalmente valido, il testo no.
                    return null;
                }

            case JsonValueKind.True:
                return "true";
            case JsonValueKind.False:
                return "false";
            default:
                // Il testo originale conserva zeri e cifre che un numero perderebbe.
                return value.GetRawText();
        }
    }

    private static (object? Value, string? Error) Convert(FieldRule rule, JsonElement element)
    {
        var text = TextOf(element)!.Trim();
        var mapped = false;
        if (rule.ValueMap is { Count: > 0 } map)
        {
            if (!map.TryGetValue(text, out var translated))
            {
                return (null, "Il valore " + Show(text) + " non è tra quelli previsti.");
            }

            text = translated;
            mapped = true;
        }

        switch (rule.Type)
        {
            case FieldType.Number:
                var valid = mapped || element.ValueKind == JsonValueKind.Number
                    ? ValueParser.TryInvariant(text, out var number)
                    : ValueParser.TryNumber(text, rule.InputDecimalSeparator, rule.InputThousandSeparator, out number);
                return valid ? (number, null) : (null, "Il valore " + Show(text) + " non è un numero valido.");
            case FieldType.Date:
                return ValueParser.TryDate(text, rule.InputDateFormats!, out var date)
                    ? (date, null)
                    : (null, "La data " + Show(text) + " non ha un formato previsto (" + string.Join(", ", rule.InputDateFormats!) + ").");
            default:
                return (text, null);
        }
    }

    internal static string Show(string text)
    {
        if (text.Length > 60)
        {
            // Non si taglia a metà un carattere che occupa due posizioni.
            text = text[..(char.IsHighSurrogate(text[59]) ? 59 : 60)] + "…";
        }

        return "\"" + text + "\"";
    }
}
