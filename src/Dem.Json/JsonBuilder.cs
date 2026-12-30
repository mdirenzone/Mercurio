using System.Globalization;
using System.Text.Json.Nodes;

namespace Dem.Json;

/// <summary>Costruisce l'albero del documento dalle righe del CSV. Vale per una sola conversione.</summary>
internal sealed class JsonBuilder(JsonOutputProfile profile, CsvContent content, IReferenceSource references, ErrorList errors)
{
    private const string DefaultDate = "yyyy-MM-dd";

    private readonly Dictionary<string, int> _columns = content.Columns.Select((name, index) => (name, index)).ToDictionary(item => item.name, item => item.index, StringComparer.Ordinal);
    private readonly Dictionary<RepeatNode, IReadOnlyList<string>> _detailColumns = new(ReferenceEqualityComparer.Instance);

    private enum Outcome
    {
        Written,
        Omitted,
        ObjectOmitted
    }

    public string? ReadKey()
    {
        if (profile.KeyColumn is null)
        {
            return null;
        }

        var (key, error) = Same(profile.KeyColumn, new Scope(content.Rows, 0));
        if (error is null && key is { Length: > 0 })
        {
            return key;
        }

        errors.Add(new ConversionError(error ?? "La chiave del documento è vuota.", Field: profile.KeyColumn));
        return null;
    }

    public JsonNode? Build()
    {
        var before = errors.Count;
        var (node, outcome) = Build(profile.Root, new Scope(content.Rows, 0), "");
        if ((outcome != Outcome.Written || node is null) && errors.Count == before)
        {
            errors.Add(new ConversionError("Con questi dati il documento risulta vuoto."));
        }

        return node;
    }

    /// <summary>
    /// Un elemento le cui righe non sono né sommate né distribuite in un elenco interno deve venire da una riga sola:
    /// altrimenti le altre sparirebbero senza avviso.
    /// </summary>
    internal static bool UsesEveryRow(OutputNode node) => node switch
    {
        RepeatNode => true,
        ValueNode value => value.Sum is not null,
        ObjectNode item => item.Properties.Any(property => UsesEveryRow(property.Value)),
        ListNode list => list.Items.Any(UsesEveryRow),
        _ => false
    };

    private (JsonNode? Node, Outcome Outcome) Build(OutputNode node, Scope scope, string location) => node switch
    {
        ObjectNode item => BuildObject(item, scope, location),
        RepeatNode repeat => BuildRepeat(repeat, scope, location),
        ListNode list => BuildList(list, scope, location),
        ValueNode value => BuildValue(value, scope, location),
        _ => throw new InvalidOperationException("Nodo non previsto: " + node.GetType().Name)
    };

    private (JsonNode?, Outcome) BuildObject(ObjectNode item, Scope scope, string location)
    {
        var built = new (JsonNode? Node, Outcome Outcome)[item.Properties.Count];
        // Prima i dati che decidono se l'oggetto esiste: se manca, gli altri non sono errori.
        foreach (var deciding in new[] { true, false })
        {
            for (var i = 0; i < built.Length; i++)
            {
                var property = item.Properties[i];
                if (EmptyOf(property.Value) == WhenEmpty.OmitObject != deciding)
                {
                    continue;
                }

                built[i] = Build(property.Value, scope, location + "/" + JsonPointer.Escape(property.Name));
                if (built[i].Outcome == Outcome.ObjectOmitted)
                {
                    return (null, Outcome.Omitted);
                }
            }
        }

        var result = new JsonObject();
        for (var i = 0; i < built.Length; i++)
        {
            if (built[i].Outcome == Outcome.Written)
            {
                result.Add(item.Properties[i].Name, built[i].Node);
            }
        }

        return (result, Outcome.Written);
    }

    private (JsonNode?, Outcome) BuildRepeat(RepeatNode repeat, Scope scope, string location)
    {
        var groups = new Dictionary<string, List<CsvRow>>(StringComparer.Ordinal);
        var ordered = new List<List<CsvRow>>();
        foreach (var row in scope.Rows)
        {
            if (repeat.GroupBy.Count == 0)
            {
                ordered.Add([row]);
                continue;
            }

            var keys = repeat.GroupBy.Select(column => Cell(row, column)).ToArray();
            var missing = Array.FindIndex(keys, key => key.Length == 0);
            if (missing >= 0)
            {
                if (!repeat.SkipEmptyKey || !Array.TrueForAll(keys, key => key.Length == 0))
                {
                    errors.Add(new ConversionError("La colonna identifica un elemento dell'elenco, ma è vuota.", row.Number, repeat.GroupBy[missing], location));
                }
                else if (DetailColumns(repeat).FirstOrDefault(column => Cell(row, column).Length > 0) is string orphan)
                {
                    errors.Add(new ConversionError("La riga non ha una chiave, ma questa colonna contiene un dato che andrebbe perso.", row.Number, orphan, location));
                }

                continue;
            }

            var id = CompositeKey.Of(keys);
            if (!groups.TryGetValue(id, out var group))
            {
                groups[id] = group = [];
                ordered.Add(group);
            }

            group.Add(row);
        }

        var before = errors.Count;
        var result = new JsonArray();
        var usesEveryRow = UsesEveryRow(repeat.Item);
        foreach (var group in ordered)
        {
            if (group.Count > 1 && !usesEveryRow)
            {
                errors.Add(new ConversionError("La riga ripete lo stesso elemento della riga " + group[0].Number + ".", group[1].Number, string.Join(", ", repeat.GroupBy), location));
                continue;
            }

            var (node, outcome) = Build(repeat.Item, new Scope(group, result.Count + 1), location + "/" + result.Count);
            if (outcome == Outcome.Written)
            {
                result.Add(node);
            }
        }

        // Se gli elementi mancano per un errore già segnalato, "elenco vuoto" sarebbe fuorviante.
        return result.Count == 0 && errors.Count == before ? OnEmpty(repeat.Empty, new JsonArray(), scope, null, location) : (result, Outcome.Written);
    }

    /// <summary>Colonne del dettaglio: quelle usate dagli elementi, esclusi i dati di testata ripetuti su ogni riga.</summary>
    private IReadOnlyList<string> DetailColumns(RepeatNode repeat)
    {
        if (!_detailColumns.TryGetValue(repeat, out var columns))
        {
            var header = PlainColumns(profile.Root, repeat).ToHashSet(StringComparer.Ordinal);
            _detailColumns[repeat] = columns = [.. JsonOutputProfileValidator.ColumnsOf(repeat.Item).Distinct(StringComparer.Ordinal).Where(column => !header.Contains(column))];
        }

        return columns;
    }

    private static IEnumerable<string> PlainColumns(OutputNode node, RepeatNode except) => node switch
    {
        RepeatNode repeat when ReferenceEquals(repeat, except) => [],
        RepeatNode repeat => repeat.GroupBy.Concat(PlainColumns(repeat.Item, except)),
        ObjectNode item => item.Properties.SelectMany(property => PlainColumns(property.Value, except)),
        ListNode list => list.Items.SelectMany(child => PlainColumns(child, except)),
        ValueNode { Sum: null } => JsonOutputProfileValidator.ColumnsOf(node),
        _ => []
    };

    private (JsonNode?, Outcome) BuildList(ListNode list, Scope scope, string location)
    {
        var before = errors.Count;
        var result = new JsonArray();
        foreach (var item in list.Items)
        {
            var (node, outcome) = Build(item, scope, location + "/" + result.Count);
            if (outcome == Outcome.Written)
            {
                result.Add(node);
            }
        }

        return result.Count == 0 && errors.Count == before ? OnEmpty(list.Empty, new JsonArray(), scope, null, location) : (result, Outcome.Written);
    }

    private (JsonNode?, Outcome) BuildValue(ValueNode value, Scope scope, string location)
    {
        var name = value.Column ?? value.Sum ?? value.Reference?.Name;
        var (text, error) = Read(value, scope);
        JsonNode? node = null;
        if (error is null && text is { Length: > 0 })
        {
            (node, error) = Convert(value, text);
        }

        if (error is not null)
        {
            errors.Add(new ConversionError(error, scope.Rows[0].Number, name, location));
            return (null, Outcome.Omitted);
        }

        return node is null ? OnEmpty(value.Empty, JsonValue.Create(""), scope, name, location) : (node, Outcome.Written);
    }

    private (JsonNode?, Outcome) OnEmpty(WhenEmpty rule, JsonNode empty, Scope scope, string? name, string location)
    {
        switch (rule)
        {
            case WhenEmpty.Omit:
                return (null, Outcome.Omitted);
            case WhenEmpty.OmitObject:
                return (null, Outcome.ObjectOmitted);
            case WhenEmpty.Null:
                return (null, Outcome.Written);
            case WhenEmpty.Empty:
                return (empty, Outcome.Written);
            default:
                errors.Add(new ConversionError(name is null ? "L'elenco è vuoto, ma il profilo richiede almeno un elemento." : "Il dato è obbligatorio, ma è vuoto.", scope.Rows[0].Number, name, location));
                return (null, Outcome.Omitted);
        }
    }

    private (string? Text, string? Error) Read(ValueNode value, Scope scope)
    {
        if (value.Constant is not null)
        {
            return (value.Constant, null);
        }

        if (value.Counter)
        {
            return (scope.Position.ToString(CultureInfo.InvariantCulture), null);
        }

        if (value.Sum is not null)
        {
            return Sum(value.Sum, scope);
        }

        if (value.Reference is null)
        {
            return Same(value.Column!, scope);
        }

        var keys = new List<string>();
        foreach (var column in value.Reference.Keys)
        {
            var (key, error) = Same(column, scope);
            if (error is not null || key is not { Length: > 0 })
            {
                return (null, error is null ? null : column + ": " + error);
            }

            keys.Add(key);
        }

        var found = references.Find(value.Reference.Name, keys);
        return found.Count switch
        {
            1 => (found[0], null),
            0 => (null, "Nessun riferimento conservato per " + string.Join(", ", keys.Select(DocumentExtractor.Show)) + "."),
            _ => (null, "Più riferimenti diversi per " + string.Join(", ", keys.Select(DocumentExtractor.Show)) + ": non si può scegliere.")
        };
    }

    private (string? Text, string? Error) Same(string column, Scope scope)
    {
        var first = Cell(scope.Rows[0], column);
        var other = scope.Rows.FirstOrDefault(row => !string.Equals(Cell(row, column), first, StringComparison.Ordinal));
        return other is null
            ? (first, null)
            : (null, "Il valore deve essere unico, ma cambia tra la riga " + scope.Rows[0].Number + " (" + DocumentExtractor.Show(first) + ") e la riga " + other.Number + " (" + DocumentExtractor.Show(Cell(other, column)) + ").");
    }

    private (string? Text, string? Error) Sum(string column, Scope scope)
    {
        decimal total = 0;
        foreach (var row in scope.Rows)
        {
            var text = Cell(row, column);
            if (!ValueParser.TryNumber(text, profile.Csv.DecimalSeparator, null, out var number))
            {
                return (null, text.Length == 0
                    ? "Non si può calcolare la somma: il valore manca alla riga " + row.Number + "."
                    : "Non si può calcolare la somma: alla riga " + row.Number + " il valore " + DocumentExtractor.Show(text) + " non è un numero valido.");
            }

            try
            {
                var sum = total + number;
                if (sum - total != number || sum - number != total)
                {
                    return (null, "La somma ha più cifre di quelle rappresentabili.");
                }

                total = sum;
            }
            catch (OverflowException)
            {
                return (null, "La somma supera il massimo rappresentabile.");
            }
        }

        // La somma è già un numero: qui torna testo nella forma usata per i valori fissi.
        return (total.ToString(CultureInfo.InvariantCulture), null);
    }

    private (JsonNode? Node, string? Error) Convert(ValueNode value, string text)
    {
        var fromColumn = value.Column is not null;
        if (value.ValueMap is { Count: > 0 } map)
        {
            if (!map.TryGetValue(text, out var translated))
            {
                return (null, "Il valore " + DocumentExtractor.Show(text) + " non è tra quelli previsti.");
            }

            text = translated;
            fromColumn = false;
        }

        switch (value.Type)
        {
            case OutputType.Number:
                var valid = fromColumn
                    ? ValueParser.TryNumber(text, profile.Csv.DecimalSeparator, null, out var number)
                    : ValueParser.TryInvariant(text, out number);
                return valid ? (JsonValue.Create(Compact(number)), null) : (null, "Il valore " + DocumentExtractor.Show(text) + " non è un numero valido.");
            case OutputType.Boolean:
                return text switch
                {
                    "true" => (JsonValue.Create(true), null),
                    "false" => (JsonValue.Create(false), null),
                    _ => (null, "Il valore " + DocumentExtractor.Show(text) + " non è true o false: indicare come tradurlo.")
                };
            case OutputType.Date when fromColumn || value.Reference is not null:
                var formats = value.InputDateFormats ?? [profile.Csv.DateFormat];
                return ValueParser.TryDate(text, formats, out var date)
                    ? (JsonValue.Create(date.ToString(value.OutputDateFormat ?? DefaultDate, CultureInfo.InvariantCulture)), null)
                    : (null, "La data " + DocumentExtractor.Show(text) + " non ha un formato previsto (" + string.Join(", ", formats) + ").");
            case OutputType.Date when !IsWrittenDate(text, value):
                return (null, "Il valore " + DocumentExtractor.Show(text) + " non è una data nel formato da scrivere.");
            default:
                return (JsonValue.Create(text), null);
        }
    }

    /// <summary>I valori fissi e quelli tradotti sono già nella forma del documento: si controlla solo che siano date.</summary>
    internal static bool IsWrittenDate(string text, ValueNode value) =>
        ValueParser.TryDate(text, [value.OutputDateFormat ?? DefaultDate], out _);

    private string Cell(CsvRow row, string column) => row.Cells[_columns[column]].Trim();

    /// <summary>Toglie gli zeri finali: 15,00 diventa 15.</summary>
    private static decimal Compact(decimal number) => number == 0 ? 0 : number / 1.0000000000000000000000000000m;

    internal static WhenEmpty EmptyOf(OutputNode node) => node switch
    {
        ValueNode value => value.Empty,
        RepeatNode repeat => repeat.Empty,
        ListNode list => list.Empty,
        _ => WhenEmpty.Error
    };

    private sealed record Scope(IReadOnlyList<CsvRow> Rows, int Position);
}
