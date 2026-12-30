using System.Globalization;
using System.Text.Json;

namespace Dem.Json;

/// <summary>Spiegazione di una proposta, legata al punto dell'albero.</summary>
/// <param name="Place">Posizione nel profilo: nomi delle proprietà, <c>*</c> per l'elemento di un elenco, un numero per gli elementi fissi.</param>
/// <param name="Sample">Valore nel messaggio di esempio.</param>
/// <param name="Reason">column, sum, constant, counter, attributes, group, rows oppure nullo se non c'è una proposta.</param>
/// <param name="Columns">Altre colonne con gli stessi valori: se ce n'è più di una la scelta è incerta.</param>
public sealed record NodeHint(string Place, string? Sample, string? Reason, IReadOnlyList<string> Columns);

/// <param name="Columns">Colonne del CSV di esempio, con qualche valore.</param>
public sealed record MessageAnalysis(OutputNode Root, IReadOnlyList<NodeHint> Hints, IReadOnlyList<CsvColumnSample> Columns, int Rows);

public sealed record CsvColumnSample(string Name, IReadOnlyList<string> Samples);

/// <summary>
/// Ricava l'albero del profilo da un messaggio di esempio. Se c'è anche il CSV dello stesso documento, cerca le
/// colonne che contengono gli stessi valori: una coincidenza deve valere su tutti gli elementi, non solo sul primo.
/// </summary>
public static class MessageAnalyzer
{
    /// <exception cref="UnreadableDocumentException">Il messaggio (posizione 0) o il CSV (posizione 1) non è leggibile.</exception>
    public static MessageAnalysis Analyze(ReadOnlyMemory<byte> message, ReadOnlyMemory<byte>? csv, CsvFormat format, IReadOnlyList<string>? columns)
    {
        using var document = JsonDocumentReader.Read(message, JsonToCsvConverter.DefaultMaxBytes, out var unreadable) ?? throw new UnreadableDocumentException(0, unreadable!);
        CsvContent? content = null;
        if (csv is ReadOnlyMemory<byte> bytes)
        {
            var errors = new ErrorList();
            content = CsvReader.Read(bytes, format, format.Header ? null : columns, JsonToCsvConverter.DefaultMaxBytes, errors) ?? throw new UnreadableDocumentException(1, errors.Items[0].ToString());
        }

        var builder = new TreeBuilder(content, format);
        var root = builder.Build(Shape.Of([document.RootElement]), [new Instance(document.RootElement, content?.Rows)], "", false);
        return new MessageAnalysis(
            root,
            builder.Hints,
            content is null ? [] : [.. content.Columns.Select((name, index) => new CsvColumnSample(name, [.. content.Rows.Select(row => row.Cells[index].Trim()).Where(cell => cell.Length > 0).Distinct(StringComparer.Ordinal).Take(10)]))],
            content?.Rows.Count ?? 0);
    }

    /// <param name="Rows">Righe del CSV da cui nasce l'elemento; nullo se non si sa.</param>
    /// <param name="Position">Posizione nell'elenco che lo contiene, a partire da 1; zero fuori dagli elenchi.</param>
    private sealed record Instance(JsonElement? Element, IReadOnlyList<CsvRow>? Rows, int Position = 0);

    private sealed class TreeBuilder(CsvContent? content, CsvFormat format)
    {
        private static readonly string[] Quantities = ["quant", "qty", "qta", "amount", "importo", "total", "price", "prezzo", "weight", "peso", "length", "metri"];

        private readonly List<NodeHint> _hints = [];

        public IReadOnlyList<NodeHint> Hints => _hints;

        public OutputNode Build(Shape shape, IReadOnlyList<Instance> instances, string place, bool optional)
        {
            if (shape.IsArray)
            {
                return shape.Element is { IsObject: true } item && CodeOf(item, instances) is string code
                    ? Attributes(item, code, instances, place, optional)
                    : Repeat(shape.Element, instances, place, optional);
            }

            return shape.IsObject
                ? new ObjectNode([.. shape.Properties.Select(property => new OutputProperty(property.Name, Property(property.Name, property.Node, instances, place)))])
                : Value(instances, place, optional ? WhenEmpty.Omit : WhenEmpty.Error, place[(place.LastIndexOf('/') + 1)..]);
        }

        private OutputNode Property(string name, Shape shape, IReadOnlyList<Instance> instances, string place)
        {
            var children = instances.Where(instance => instance.Element is not null).Select(instance => new Instance(
                instance.Element!.Value.ValueKind == JsonValueKind.Object && instance.Element.Value.TryGetProperty(name, out var value) ? value : null,
                instance.Rows,
                instance.Position)).ToList();
            return Build(shape, children, place + "/" + JsonPointer.Escape(name), children.Exists(child => child.Element is null));
        }

        /// <summary>Elenco codice/valore: un elemento fisso per ogni codice, scritto solo se il valore c'è.</summary>
        private ListNode Attributes(Shape item, string code, IReadOnlyList<Instance> instances, string place, bool optional)
        {
            var codes = instances.SelectMany(instance => Items(instance.Element)).Select(element => Text(element.GetProperty(code))!).Distinct(StringComparer.Ordinal).ToList();
            _hints.Add(new NodeHint(place, null, "attributes", []));
            var items = codes.Select((value, index) =>
            {
                var elements = instances.Select(instance => new Instance(
                    Items(instance.Element).Where(element => Text(element.GetProperty(code)) == value).Select(element => (JsonElement?)element).FirstOrDefault(),
                    instance.Rows,
                    instance.Position)).ToList();
                var missing = elements.Exists(element => element.Element is null);
                var itemPlace = place + "/" + index.ToString(CultureInfo.InvariantCulture);
                return (OutputNode)new ObjectNode([.. item.Properties
                    .Where(property => elements.Exists(element => element.Element is JsonElement present && present.TryGetProperty(property.Name, out var found) && found.ValueKind != JsonValueKind.Null))
                    .Select(property =>
                    {
                        var propertyPlace = itemPlace + "/" + JsonPointer.Escape(property.Name);
                        if (property.Name == code)
                        {
                            _hints.Add(new NodeHint(propertyPlace, value, "constant", []));
                            return new OutputProperty(property.Name, new ValueNode(Constant: value));
                        }

                        var values = elements.Select(element => new Instance(element.Element is JsonElement present && present.TryGetProperty(property.Name, out var found) ? found : null, element.Rows, element.Position)).ToList();
                        return new OutputProperty(property.Name, property.Node.IsLeaf && !property.Node.IsArray && !property.Node.IsObject
                            ? Value(values, propertyPlace, missing ? WhenEmpty.OmitObject : WhenEmpty.Error, value)
                            : Build(property.Node, values, propertyPlace, false));
                    })]);
            });
            return new ListNode([.. items], optional ? WhenEmpty.Omit : WhenEmpty.Error);
        }

        private OutputNode Repeat(Shape item, IReadOnlyList<Instance> instances, string place, bool optional)
        {
            if (item is { IsLeaf: false, IsObject: false, IsArray: false })
            {
                // Sempre vuoto nell'esempio: non si sa come sono fatti gli elementi.
                _hints.Add(new NodeHint(place, "0", "constant", []));
                return new ListNode([], optional ? WhenEmpty.Omit : WhenEmpty.Empty);
            }

            var pairs = instances.Where(instance => instance.Element is not null).Select(instance => (Items: Items(instance.Element), instance.Rows)).ToList();
            var start = _hints.Count;
            var group = content is null || pairs.Exists(pair => pair.Rows is null) ? null : GroupColumn(item, pairs!);
            var perRow = group is null && content is not null && pairs.TrueForAll(pair => pair.Rows?.Count == pair.Items.Count);
            _hints.Add(new NodeHint(place, string.Join(", ", pairs.Select(pair => pair.Items.Count)), group is not null ? "group" : perRow ? "rows" : null, group?.Others ?? []));

            var children = pairs.SelectMany(pair =>
            {
                var rows = pair.Rows is null ? null : group is not null ? Groups(pair.Rows, group.Value.Column) : perRow ? [.. pair.Rows.Select(row => (IReadOnlyList<CsvRow>)[row])] : null;
                return pair.Items.Select((element, index) => new Instance(element, rows is not null && index < rows.Count ? rows[index] : null, index + 1));
            }).ToList();
            var whenEmpty = optional ? WhenEmpty.Omit : pairs.Exists(pair => pair.Items.Count == 0) ? WhenEmpty.Empty : WhenEmpty.Error;
            var built = Build(item, children, place + "/*", false);
            if (pairs.TrueForAll(pair => pair.Items.Count == 1 && pair.Rows?.Count > 1) && !JsonBuilder.UsesEveryRow(built))
            {
                // Un solo elemento con dati di testata, ripetuti su ogni riga: non nasce dalle righe.
                _hints.RemoveRange(start, _hints.Count - start);
                _hints.Add(new NodeHint(place, "1", "constant", []));
                return new ListNode([Build(item, [.. children.Select((child, index) => child with { Rows = pairs[index].Rows, Position = 0 })], place + "/0", false)], whenEmpty);
            }

            return new RepeatNode(group is null ? [] : [group.Value.Column], built, whenEmpty);
        }

        /// <summary>
        /// Colonna i cui valori diversi, nell'ordine in cui compaiono, sono proprio quelli di un dato degli elementi.
        /// </summary>
        private (string Column, IReadOnlyList<string> Others)? GroupColumn(Shape item, List<(IReadOnlyList<JsonElement> Items, IReadOnlyList<CsvRow> Rows)> pairs)
        {
            var leaves = Leaves(item, "").ToList();
            var found = new List<string>();
            foreach (var leaf in leaves.OrderBy(leaf => leaf.Numeric))
            {
                foreach (var column in content!.Columns.Where(column => !found.Contains(column, StringComparer.Ordinal)))
                {
                    if (pairs.TrueForAll(pair =>
                    {
                        var groups = Groups(pair.Rows, column);
                        return groups.Count == pair.Items.Count && pair.Items.Select((element, index) => Same(leaf.Pointer.Find(element), Cell(groups[index][0], column))).All(same => same);
                    }))
                    {
                        found.Add(column);
                    }
                }
            }

            return found.Count == 0 ? null : (found[0], [.. found.Skip(1).Take(8)]);
        }

        private IReadOnlyList<IReadOnlyList<CsvRow>> Groups(IReadOnlyList<CsvRow> rows, string column) =>
            [.. rows.GroupBy(row => Cell(row, column), StringComparer.Ordinal).Select(group => (IReadOnlyList<CsvRow>)[.. group])];

        /// <param name="label">Nome del dato: la proprietà oppure, in un attributo, il suo codice.</param>
        private ValueNode Value(IReadOnlyList<Instance> instances, string place, WhenEmpty whenEmpty, string label)
        {
            var present = instances.Where(instance => instance.Element is { ValueKind: not JsonValueKind.Null }).ToList();
            if (present.Count == 0)
            {
                _hints.Add(new NodeHint(place, null, null, []));
                return new ValueNode(Empty: WhenEmpty.Null);
            }

            var sample = Text(present[0].Element!.Value);
            var empty = present.Exists(instance => Text(instance.Element!.Value)!.Length == 0) ? WhenEmpty.Empty
                : instances.Any(instance => instance.Element is { ValueKind: JsonValueKind.Null }) ? WhenEmpty.Null
                : whenEmpty;
            var type = present[0].Element!.Value.ValueKind switch
            {
                JsonValueKind.Number => OutputType.Number,
                JsonValueKind.True or JsonValueKind.False => OutputType.Boolean,
                _ => OutputType.Text
            };

            if (content is not null && instances.All(instance => instance.Rows is not null))
            {
                var columns = content.Columns.Where(column => instances.All(instance => Matches(instance, column))).ToList();
                if (columns.Count > 0)
                {
                    // A parità di valori decide il nome, poi l'ordine delle colonne; resta comunque da confermare.
                    var column = columns.OrderByDescending(item => Likeness(item, label)).First();
                    _hints.Add(new NodeHint(place, sample, "column", [.. columns.Where(item => item != column).Take(8)]));
                    var date = type == OutputType.Text ? DateFormatOf(present, column) : null;
                    var direct = present.TrueForAll(instance => Text(instance.Element!.Value) == Cell(instance.Rows![0], column));
                    return date is not null && !direct
                        ? new ValueNode(Column: column, Type: OutputType.Date, Empty: empty, OutputDateFormat: date == "yyyy-MM-dd" ? null : date)
                        : new ValueNode(Column: column, Type: type, Empty: empty);
                }

                if (type == OutputType.Boolean && Translation(instances) is { } translation)
                {
                    _hints.Add(new NodeHint(place, sample, "column", []));
                    return new ValueNode(Column: translation.Column, Type: type, Empty: empty, ValueMap: translation.Map);
                }

                // Con un solo elemento una somma può coincidere per caso: allora conta anche il nome.
                if (type == OutputType.Number && (present.Count > 1 || Quantities.Any(part => label.Contains(part, StringComparison.OrdinalIgnoreCase))) && content.Columns.FirstOrDefault(column => instances.All(instance => SumOf(instance.Rows!, column) is decimal total && instance.Element is JsonElement element && Number(element) == total)) is string sum)
                {
                    _hints.Add(new NodeHint(place, sample, "sum", []));
                    return new ValueNode(Sum: sum, Type: type, Empty: empty);
                }
            }

            if (type == OutputType.Number && present.TrueForAll(instance => instance.Position > 0 && Number(instance.Element!.Value) == instance.Position)
                && (present.Count > 1 || new[] { "line", "pos", "row", "riga", "index", "num" }.Any(part => place[(place.LastIndexOf('/') + 1)..].Contains(part, StringComparison.OrdinalIgnoreCase))))
            {
                _hints.Add(new NodeHint(place, sample, "counter", []));
                return new ValueNode(Counter: true, Type: type, Empty: empty);
            }

            // Un valore uguale ovunque può essere fisso, ma un solo esempio non lo dimostra.
            var constant = sample!.Length > 0 && present.TrueForAll(instance => Text(instance.Element!.Value) == sample);
            _hints.Add(new NodeHint(place, sample, constant ? "constant" : null, []));
            return new ValueNode(Constant: constant ? sample : null, Type: type, Empty: empty);
        }

        /// <summary>Colonna con un codice per il vero e uno per il falso, per esempio S e N. Servono entrambi negli esempi.</summary>
        private (string Column, IReadOnlyDictionary<string, string> Map)? Translation(IReadOnlyList<Instance> instances)
        {
            foreach (var column in content!.Columns)
            {
                var map = new SortedDictionary<string, string>(StringComparer.Ordinal);
                var valid = instances.All(instance =>
                {
                    var cell = Cell(instance.Rows![0], column);
                    var wanted = instance.Element is { ValueKind: not JsonValueKind.Null } element ? Text(element) : null;
                    return instance.Rows.All(row => Cell(row, column) == cell)
                        && (wanted is null ? cell.Length == 0 : cell.Length > 0 && (map.TryAdd(cell, wanted) || map[cell] == wanted));
                });
                if (valid && map.Count == 2 && map.Values.Distinct(StringComparer.Ordinal).Count() == 2)
                {
                    return (column, map);
                }
            }

            return null;
        }

        private bool Matches(Instance instance, string column)
        {
            var cell = Cell(instance.Rows![0], column);
            return instance.Rows.All(row => Cell(row, column) == cell)
                && (instance.Element is { ValueKind: not JsonValueKind.Null } element ? Same(element, cell) : cell.Length == 0);
        }

        private bool Same(JsonElement? element, string cell)
        {
            if (element is not JsonElement value || cell.Length == 0)
            {
                return false;
            }

            if (value.ValueKind == JsonValueKind.Number)
            {
                return Number(value) is decimal number && ValueParser.TryNumber(cell, format.DecimalSeparator, null, out var written) && written == number;
            }

            var text = Text(value);
            return text == cell
                || (ValueParser.TryDate(cell, [format.DateFormat], out var date) && ValueFormats.DatesOf([text!]).Formats.Any(item => ValueParser.TryDate(text!, [item], out var read) && read == date));
        }

        private string? DateFormatOf(List<Instance> instances, string column)
        {
            var values = new List<(string, DateTime)>();
            foreach (var instance in instances)
            {
                if (!ValueParser.TryDate(Cell(instance.Rows![0], column), [format.DateFormat], out var date))
                {
                    return null;
                }

                values.Add((Text(instance.Element!.Value)!, date));
            }

            return ValueFormats.WritingFormat(values);
        }

        private decimal? SumOf(IReadOnlyList<CsvRow> rows, string column)
        {
            decimal total = 0;
            foreach (var row in rows)
            {
                if (!ValueParser.TryNumber(Cell(row, column), format.DecimalSeparator, null, out var number))
                {
                    return null;
                }

                total += number;
            }

            return total;
        }

        private string Cell(CsvRow row, string column) => row.Cells[Enumerable.Range(0, content!.Columns.Count).First(index => content.Columns[index] == column)].Trim();

        /// <summary>Nome della proprietà che distingue gli elementi di un elenco codice/valore.</summary>
        private static string? CodeOf(Shape item, IReadOnlyList<Instance> instances)
        {
            var properties = item.Properties.ToList();
            if (properties.Count is < 2 or > 5 || properties.Exists(property => property.Node.IsObject || property.Node.IsArray))
            {
                return null;
            }

            return properties.Select(property => property.Name).FirstOrDefault(name =>
                (name.Contains("code", StringComparison.OrdinalIgnoreCase) || name.Contains("codice", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("type", StringComparison.OrdinalIgnoreCase) || name.Contains("tipo", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("name", StringComparison.OrdinalIgnoreCase) || name.Contains("nome", StringComparison.OrdinalIgnoreCase))
                && properties.Exists(property => property.Name != name && property.Name.Contains("val", StringComparison.OrdinalIgnoreCase))
                && instances.All(instance =>
                {
                    var codes = Items(instance.Element).Select(element => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var code) ? Text(code) : null).ToList();
                    return codes.TrueForAll(code => !string.IsNullOrEmpty(code)) && codes.Distinct(StringComparer.Ordinal).Count() == codes.Count;
                }));
        }

        private static IEnumerable<(JsonPointer Pointer, bool Numeric)> Leaves(Shape shape, string path)
        {
            if (shape.IsLeaf && !shape.IsObject)
            {
                return [(JsonPointer.Parse(path), false)];
            }

            // Prima i nomi che sembrano un codice: raggruppare per quantità funzionerebbe solo per caso.
            return shape.Properties.SelectMany(property => property.Node.IsArray ? [] : Leaves(property.Node, path + "/" + JsonPointer.Escape(property.Name))
                .Select(leaf => (leaf.Pointer, leaf.Numeric || Quantities.Any(part => property.Name.Contains(part, StringComparison.OrdinalIgnoreCase)))));
        }

        private static IReadOnlyList<JsonElement> Items(JsonElement? element) =>
            element is { ValueKind: JsonValueKind.Array } list ? [.. list.EnumerateArray()] : [];

        private static decimal? Number(JsonElement element) =>
            element.ValueKind == JsonValueKind.Number && ValueParser.TryInvariant(element.GetRawText(), out var number) ? number : null;

        private static string? Text(JsonElement element) => element.ValueKind is JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.Null ? null : DocumentExtractor.TextOf(element);

        /// <summary>Lettere iniziali in comune tra i nomi, a parità di valori: "altezzaRiscontrata" somiglia ad ALTEZZA_RISC.</summary>
        private static int Likeness(string column, string label)
        {
            var left = Plain(column);
            var right = Plain(label);
            var common = left.Zip(right).TakeWhile(pair => pair.First == pair.Second).Count();
            return common >= 4 ? common : left.Contains(right, StringComparison.Ordinal) || right.Contains(left, StringComparison.Ordinal) ? 3 : 0;
        }

        private static string Plain(string name) => string.Concat(name.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
    }
}
