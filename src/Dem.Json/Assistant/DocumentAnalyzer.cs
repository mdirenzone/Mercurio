using System.Text.Json;

namespace Dem.Json;

/// <summary>Un modo di ricavare le righe da un documento.</summary>
/// <param name="Path">Nomi delle proprietà attraversate, per mostrarli all'operatore.</param>
/// <param name="Counts">Righe prodotte da ogni file.</param>
/// <param name="Kind">list, single (oggetto che in altri file potrebbe ripetersi), attributes (coppie codice/valore) o document (una sola riga).</param>
public sealed record RowStructure(IReadOnlyList<RowLevel> Rows, IReadOnlyList<string> Path, IReadOnlyList<int> Counts, string Kind, bool Suggested);

/// <summary>Un dato leggibile dal documento, con i valori trovati negli esempi.</summary>
/// <param name="Filled">Righe in cui è valorizzato, su <paramref name="Rows"/> righe esaminate.</param>
/// <param name="Kind">number e boolean se il JSON lo scrive così, altrimenti text; mixed se cambia.</param>
/// <param name="Conflict">Motivo per cui non è utilizzabile così com'è, per esempio più valori diversi per la stessa riga.</param>
public sealed record SourceCandidate(
    ValueSource Source,
    IReadOnlyList<string> Samples,
    int Distinct,
    int Filled,
    int Rows,
    string Kind,
    FormatGuess<string> Dates,
    FormatGuess<NumberFormat> Numbers,
    string? Conflict);

/// <param name="EmptyLists">Elenchi vuoti o assenti lungo il percorso delle righe: con la regola normale fermerebbero il documento.</param>
/// <param name="Keys">Dati di testata, uno per documento: servono a scegliere la chiave e a riconoscere il tipo di documento.</param>
public sealed record DocumentAnalysis(
    IReadOnlyList<RowStructure> Structures,
    IReadOnlyList<RowLevel> Rows,
    int EmptyLists,
    IReadOnlyList<SourceCandidate> Candidates,
    IReadOnlyList<SourceCandidate> Keys);

/// <summary>
/// Esplora i file di esempio ed elenca ciò che si può leggere, senza decidere nulla. Riconosce le forme più comuni:
/// elenchi annidati, attributi codice/valore ed elementi collegati ad altri elenchi da un codice in comune.
/// </summary>
public static class DocumentAnalyzer
{
    private const int MaxCandidates = 3000;
    private const int MaxRowsPerFile = 500;
    private const int MaxSamples = 30;
    private const int MaxSampleLength = 120;
    private const int MaxCodes = 60;
    private const int MaxNesting = 3;

    private static readonly string[] RowNames = ["detail", "line", "row", "righe", "riga", "dettagli", "articoli", "articles", "lots", "pieces", "pezze", "packages", "colli"];
    private static readonly string[] SideNames = ["catalog", "anagraf", "master", "rule", "document", "attribute", "attribut", "address", "contact", "party", "reference"];
    private static readonly string[] CodeNames = ["type", "tipo", "code", "codice", "name", "nome", "key", "chiave", "kind", "classification", "id"];

    /// <returns>Perché il file non è leggibile, oppure nullo.</returns>
    public static string? ProblemOf(ReadOnlyMemory<byte> file)
    {
        using var document = JsonDocumentReader.Read(file, JsonToCsvConverter.DefaultMaxBytes, out var error);
        return error;
    }

    /// <exception cref="UnreadableDocumentException">Un file non è leggibile.</exception>
    public static DocumentAnalysis Analyze(IReadOnlyList<ReadOnlyMemory<byte>> files, IReadOnlyList<RowLevel>? rows = null)
    {
        var documents = new List<JsonDocument>();
        try
        {
            for (var i = 0; i < files.Count; i++)
            {
                documents.Add(JsonDocumentReader.Read(files[i], JsonToCsvConverter.DefaultMaxBytes, out var error) ?? throw new UnreadableDocumentException(i, error!));
            }

            return Analyze([.. documents.Select(document => document.RootElement)], rows);
        }
        finally
        {
            documents.ForEach(document => document.Dispose());
        }
    }

    private static DocumentAnalysis Analyze(IReadOnlyList<JsonElement> roots, IReadOnlyList<RowLevel>? wanted)
    {
        var shape = Shape.Of(roots);
        var structures = Structures(shape, roots);
        var rows = wanted ?? structures.First(structure => structure.Suggested).Rows;
        var levels = Levels(shape, rows) ?? throw new ArgumentException("Le righe scelte non esistono nei file di esempio.", nameof(wanted));
        var emptyLists = 0;
        var samples = roots.Select(root => RowsOf(root, rows, () => emptyLists++).Take(MaxRowsPerFile).ToList()).ToList();
        var candidates = Evaluate(new Explorer(shape, levels, rows, samples).Sources(), roots, samples);
        JsonElement[][] documents = [.. roots.Select(root => new[] { root })];
        var keys = Evaluate(HeaderSources(shape), roots, [.. documents.Select(level => new List<JsonElement[]> { level })]);
        return new DocumentAnalysis(structures, rows, emptyLists, candidates, keys);
    }

    private static List<RowStructure> Structures(Shape shape, IReadOnlyList<JsonElement> roots)
    {
        var found = new List<(List<RowLevel> Rows, List<string> Path, string Kind, Shape Element)>();
        Walk(shape, "", [], [], true);
        found.Add(([], [], "document", shape));

        var scores = found.Select(item => item.Kind switch
        {
            "document" => 0,
            "single" => -5,
            "attributes" => -20,
            _ => Hint(item.Path.LastOrDefault() ?? "") + item.Rows.Count
        }).ToList();
        var best = scores.IndexOf(scores.Max());
        return [.. found
            .Select((item, index) => (Structure: new RowStructure(item.Rows, item.Path, [.. roots.Select(root => RowsOf(root, item.Rows).Count())], item.Kind, index == best), Score: scores[index]))
            .OrderByDescending(item => item.Score)
            .Select(item => item.Structure)];

        void Walk(Shape node, string path, List<RowLevel> chain, List<string> names, bool isRoot)
        {
            if (node.IsArray)
            {
                List<RowLevel> rows = [.. chain, new RowLevel(path)];
                var item = node.Element;
                found.Add((rows, names, IsAttributeList(item) ? "attributes" : "list", item));
                if (item.IsArray)
                {
                    Walk(item, "", rows, names, false);
                    return;
                }

                Children(item, "", rows, names);
                return;
            }

            if (!isRoot && node.IsObject && path.Length > 0 && node.Properties.Any(property => property.Node.IsLeaf))
            {
                found.Add(([.. chain, new RowLevel(path)], names, "single", node));
            }

            Children(node, path, chain, names);
        }

        void Children(Shape node, string path, List<RowLevel> chain, List<string> names)
        {
            foreach (var (name, child) in node.Properties)
            {
                Walk(child, path + "/" + JsonPointer.Escape(name), chain, [.. names, name], false);
            }
        }
    }

    private static int Hint(string name) =>
        RowNames.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase)) ? 5
        : SideNames.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase)) ? -5
        : 1;

    /// <summary>Elementi con un codice e pochi valori semplici, per esempio "attributeCode" e "stringValue".</summary>
    private static bool IsAttributeList(Shape item)
    {
        var properties = item.Properties.ToList();
        return properties.Count is >= 2 and <= 5
            && properties.TrueForAll(property => property.Node is { IsLeaf: true, IsArray: false, IsObject: false })
            && properties.Exists(property => IsCodeName(property.Name) && !property.Name.Equals("id", StringComparison.OrdinalIgnoreCase))
            && properties.Exists(property => property.Name.Contains("val", StringComparison.OrdinalIgnoreCase) || property.Name.StartsWith('#'));
    }

    private static bool IsCodeName(string name) => CodeNames.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase));

    /// <summary>Forma del documento e di ogni livello di righe, oppure nullo se il percorso non esiste.</summary>
    private static List<Shape>? Levels(Shape shape, IReadOnlyList<RowLevel> rows)
    {
        List<Shape> levels = [shape];
        foreach (var row in rows)
        {
            if (!JsonPointer.TryParse(row.List, out var pointer) || levels[^1].Find(pointer) is not Shape next)
            {
                return null;
            }

            levels.Add(next.Element);
        }

        return levels;
    }

    private static IEnumerable<JsonElement[]> RowsOf(JsonElement root, IReadOnlyList<RowLevel> rows, Action? onEmpty = null)
    {
        IEnumerable<JsonElement[]> current = [[root]];
        foreach (var row in rows)
        {
            var pointer = JsonPointer.Parse(row.List);
            current = current.SelectMany(levels =>
            {
                var items = DocumentExtractor.Items(pointer.Find(levels[^1]));
                if (items.Count == 0)
                {
                    onEmpty?.Invoke();
                }

                return items.Where(item => item.ValueKind != JsonValueKind.Null).Select(item => (JsonElement[])[.. levels, item]);
            });
        }

        return current;
    }

    private static IEnumerable<ValueSource> HeaderSources(Shape shape)
    {
        // Con un elenco alla radice il documento non ha una testata: resta il primo elemento.
        var start = shape.IsArray ? (Node: shape.Element, Path: "/0") : (Node: shape, Path: "");
        return new Explorer(shape, [start.Node], [], []).Direct(start.Node, start.Path);
    }

    private static List<SourceCandidate> Evaluate(IEnumerable<ValueSource> sources, IReadOnlyList<JsonElement> roots, IReadOnlyList<List<JsonElement[]>> rows)
    {
        // Un estrattore per file: tiene l'indice degli elenchi di quel documento.
        var empty = new CompiledProfile(new JsonProfile("analisi", [], [], new CsvFormat()));
        var extractors = roots.Select(_ => new DocumentExtractor(empty, new ErrorList())).ToList();
        var result = new List<SourceCandidate>();
        foreach (var source in sources.Take(MaxCandidates))
        {
            var compiled = CompiledProfile.Compile(source);
            var values = new List<string>();
            var distinct = new HashSet<string>(StringComparer.Ordinal);
            var kinds = new HashSet<string>(StringComparer.Ordinal);
            string? conflict = null;
            var total = 0;
            var filled = 0;
            for (var file = 0; file < roots.Count; file++)
            {
                foreach (var levels in rows[file])
                {
                    total++;
                    var (element, error) = extractors[file].Read(compiled, levels);
                    conflict ??= error;
                    if (element is not JsonElement value)
                    {
                        continue;
                    }

                    filled++;
                    kinds.Add(value.ValueKind switch { JsonValueKind.Number => "number", JsonValueKind.True or JsonValueKind.False => "boolean", _ => "text" });
                    var text = DocumentExtractor.TextOf(value)!.Trim();
                    if (distinct.Add(text))
                    {
                        values.Add(text);
                    }
                }
            }

            // Un dato mai valorizzato negli esempi non dice nulla all'operatore.
            if (filled > 0 || conflict is not null)
            {
                var kind = kinds.Count == 1 ? kinds.First() : kinds.Count == 0 ? "text" : "mixed";
                result.Add(new SourceCandidate(
                    source,
                    [.. values.Take(MaxSamples).Select(Short)],
                    distinct.Count,
                    filled,
                    total,
                    kind,
                    kind == "boolean" ? new([], false) : ValueFormats.DatesOf(values),
                    kind switch
                    {
                        "number" => new([new(".", null)], false),
                        "boolean" => new([], false),
                        _ => ValueFormats.NumbersOf(values)
                    },
                    conflict));
            }
        }

        return result;
    }

    private static string Short(string text) =>
        text.Length <= MaxSampleLength ? text : text[..(char.IsHighSurrogate(text[MaxSampleLength - 1]) ? MaxSampleLength - 1 : MaxSampleLength)] + "…";

    /// <summary>Elenca le sorgenti raggiungibili da una riga.</summary>
    private sealed class Explorer(Shape root, IReadOnlyList<Shape> levels, IReadOnlyList<RowLevel> rows, IReadOnlyList<List<JsonElement[]>> samples)
    {
        // Le righe si trovano per posizione nella forma, non per nome: lo stesso nome può comparire altrove.
        private readonly HashSet<Shape> _chain = Chain(root, rows);

        public IEnumerable<ValueSource> Sources()
        {
            // Dal livello più interno: sono i dati più vicini alla riga.
            for (var level = levels.Count - 1; level >= 0; level--)
            {
                foreach (var source in Walk(level, levels[level], "", []))
                {
                    yield return source;
                }
            }
        }

        public IEnumerable<ValueSource> Direct(Shape node, string path) => Walk(0, node, path, []);

        private IEnumerable<ValueSource> Walk(int level, Shape node, string path, IReadOnlyList<Lookup> lookups)
        {
            if (node.IsArray)
            {
                return _chain.Contains(node) ? [] : FromList(level, node, path, lookups);
            }

            var own = node.IsLeaf ? [new ValueSource(level, path, lookups.Count == 0 ? null : lookups)] : Enumerable.Empty<ValueSource>();
            return own.Concat(node.Properties
                .Where(property => !_chain.Contains(property.Node))
                .SelectMany(property => Walk(level, property.Node, path + "/" + JsonPointer.Escape(property.Name), lookups)));
        }

        private IEnumerable<ValueSource> FromList(int level, Shape list, string path, IReadOnlyList<Lookup> lookups)
        {
            var item = list.Element;
            if (item.IsLeaf && !item.IsObject)
            {
                // Elenco di valori semplici: si leggono per posizione.
                return Enumerable.Range(0, Math.Min(list.MaxItems, 3)).Select(index => new ValueSource(level, path + "/" + index, lookups.Count == 0 ? null : lookups));
            }

            if (lookups.Count >= MaxNesting || item.IsArray)
            {
                return [];
            }

            var instances = Instances(level, path, lookups);
            var found = new List<ValueSource>();
            var joins = lookups.Count == 0 ? Joins(level, item, path) : [];
            foreach (var where in joins)
            {
                found.AddRange(Inside(where));
            }

            // Se la riga ha lo stesso codice, gli elementi sono dati collegati e non attributi con un nome fisso.
            if (CodeOf(item, instances) is { } code && !joins.Exists(where => where[0].Path == code.Path && LastName(where[0].Other!.Path) == LastName(code.Path)))
            {
                foreach (var value in code.Values)
                {
                    found.AddRange(Inside([new Condition(code.Path, value)]));
                }
            }
            else if (joins.Count == 0)
            {
                // Senza un codice che distingua gli elementi vale solo se sono tutti uguali: lo dice la valutazione.
                found.AddRange(Inside([]));
            }

            return found;

            IEnumerable<ValueSource> Inside(IReadOnlyList<Condition> where) =>
                Walk(level, item, "", [.. lookups, new Lookup(path, where)]).Where(source => !where.Any(condition => condition.Path == source.Path && source.Lookups!.Count == lookups.Count + 1));
        }

        /// <summary>Contenuto dell'elenco in ogni punto in cui compare negli esempi.</summary>
        private List<IReadOnlyList<JsonElement>> Instances(int level, string path, IReadOnlyList<Lookup> lookups)
        {
            var pointer = JsonPointer.Parse(path);
            var parents = samples.SelectMany(rowsOfFile => rowsOfFile.Select(row => row[level])).Distinct(ElementComparer.Instance);
            foreach (var lookup in lookups)
            {
                var list = JsonPointer.Parse(lookup.List);
                parents = parents.SelectMany(parent => DocumentExtractor.Items(list.Find(parent)));
            }

            return [.. parents.Take(2000).Select(parent => DocumentExtractor.Items(pointer.Find(parent))).Where(items => items.Count > 0)];
        }

        /// <summary>La proprietà che distingue gli elementi, per esempio "attributeCode", con i codici presenti negli esempi.</summary>
        private static (string Path, IReadOnlyList<string> Values)? CodeOf(Shape item, List<IReadOnlyList<JsonElement>> instances)
        {
            if (instances.Count == 0 || !item.IsObject)
            {
                return null;
            }

            foreach (var (name, _) in item.Properties.Where(property => property.Node is { IsLeaf: true, IsObject: false, IsArray: false }).OrderBy(property => Array.FindIndex(CodeNames, part => property.Name.Contains(part, StringComparison.OrdinalIgnoreCase)) is var rank && rank < 0 ? int.MaxValue : 0))
            {
                if (!IsCodeName(name))
                {
                    return null;
                }

                var pointer = JsonPointer.Parse("/" + JsonPointer.Escape(name));
                var codes = new List<string>();
                var valid = true;
                foreach (var items in instances)
                {
                    var values = items.Select(element => Simple(pointer.Find(element))).ToList();
                    valid = values.TrueForAll(value => value is not null) && values.Distinct(StringComparer.Ordinal).Count() == values.Count;
                    if (!valid)
                    {
                        break;
                    }

                    codes.AddRange(values!);
                }

                var distinct = codes.Distinct(StringComparer.Ordinal).ToList();
                if (valid && distinct.Count is > 0 and <= MaxCodes)
                {
                    return ("/" + JsonPointer.Escape(name), distinct);
                }
            }

            return null;
        }

        /// <summary>Condizioni che collegano l'elenco alla riga tramite un codice in comune.</summary>
        private List<IReadOnlyList<Condition>> Joins(int level, Shape item, string path)
        {
            var list = JsonPointer.Parse(path);
            var rowsWithItems = samples.SelectMany(rowsOfFile => rowsOfFile).Select(row => (Row: row, Items: DocumentExtractor.Items(list.Find(row[level])))).Where(pair => pair.Items.Count > 0).Take(1000).ToList();
            if (rowsWithItems.Count == 0)
            {
                return [];
            }

            var found = new List<(IReadOnlyList<Condition> Where, int Score)>();
            foreach (var (inner, innerNode) in Leaves(item, ""))
            {
                var innerPath = JsonPointer.Parse(inner);
                for (var outerLevel = level + 1; outerLevel < levels.Count; outerLevel++)
                {
                    foreach (var (outer, _) in Leaves(levels[outerLevel], ""))
                    {
                        if (Match(rowsWithItems, innerPath, JsonPointer.Parse(outer), outerLevel, LastName(inner) == LastName(outer)) is not { } match)
                        {
                            continue;
                        }

                        var condition = new Condition(inner, Other: new ValueRef(outerLevel, outer), IgnoreCase: match.IgnoreCase);
                        var score = (LastName(inner) == LastName(outer) ? 10 : 0) + Math.Min(match.Distinct, 5) + (match.Unique ? 3 : 0);
                        found.Add((match.Unique ? [condition] : [condition, .. ExtraCondition(rowsWithItems, item, condition)], score));
                    }
                }
            }

            return [.. found.OrderByDescending(pair => pair.Score).Take(1).Select(pair => pair.Where)];
        }

        private static (int Distinct, bool Unique, bool IgnoreCase)? Match(List<(JsonElement[] Row, IReadOnlyList<JsonElement> Items)> pairs, JsonPointer inner, JsonPointer outer, int outerLevel, bool sameName)
        {
            foreach (var comparer in new[] { StringComparer.Ordinal, StringComparer.OrdinalIgnoreCase })
            {
                var values = new HashSet<string>(comparer);
                var valid = true;
                var unique = true;
                foreach (var (row, items) in pairs)
                {
                    if (Simple(outer.Find(row[outerLevel])) is not string wanted)
                    {
                        continue;
                    }

                    var matches = items.Count(element => Simple(inner.Find(element)) is string value && comparer.Equals(value, wanted));
                    if (matches == 0 || wanted is "true" or "false")
                    {
                        valid = false;
                        break;
                    }

                    unique &= matches == 1;
                    values.Add(wanted);
                }

                // Con un solo valore la coincidenza può essere casuale: serve almeno lo stesso nome.
                if (valid && values.Count > 0 && (values.Count > 1 || sameName))
                {
                    return (values.Count, unique, ReferenceEquals(comparer, StringComparer.OrdinalIgnoreCase));
                }
            }

            return null;
        }

        /// <summary>Se il codice compare più volte, cerca un valore fisso che ne lasci uno solo, per esempio "attivo" uguale a "true".</summary>
        private static IEnumerable<Condition> ExtraCondition(List<(JsonElement[] Row, IReadOnlyList<JsonElement> Items)> pairs, Shape item, Condition join)
        {
            var inner = JsonPointer.Parse(join.Path);
            var outer = JsonPointer.Parse(join.Other!.Path);
            var comparer = join.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            foreach (var (path, _) in Leaves(item, "").Where(leaf => leaf.Path != join.Path))
            {
                var pointer = JsonPointer.Parse(path);
                var values = pairs.SelectMany(pair => pair.Items).Select(element => Simple(pointer.Find(element))).OfType<string>().Distinct(StringComparer.Ordinal).Take(6).ToList();
                if (values.Count is < 2 or > 5)
                {
                    continue;
                }

                foreach (var value in values)
                {
                    if (pairs.TrueForAll(pair => Simple(outer.Find(pair.Row[join.Other.Level])) is not string wanted
                        || pair.Items.Count(element => Simple(inner.Find(element)) is string code && comparer.Equals(code, wanted) && Simple(pointer.Find(element)) == value) == 1))
                    {
                        return [new Condition(path, value)];
                    }
                }
            }

            return [];
        }

        private static IEnumerable<(string Path, Shape Node)> Leaves(Shape node, string path) => node.Properties.SelectMany(property =>
        {
            var place = path + "/" + JsonPointer.Escape(property.Name);
            return property.Node.IsArray ? []
                : property.Node.IsObject ? Leaves(property.Node, place)
                : property.Node.IsLeaf ? [(place, property.Node)]
                : Enumerable.Empty<(string, Shape)>();
        });

        private static string LastName(string path) => path[(path.LastIndexOf('/') + 1)..].ToUpperInvariant();

        private static string? Simple(JsonElement? element) =>
            element is { ValueKind: JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False } value && DocumentExtractor.TextOf(value)?.Trim() is { Length: > 0 } text ? text : null;

        private static HashSet<Shape> Chain(Shape root, IReadOnlyList<RowLevel> rows)
        {
            var chain = new HashSet<Shape>(ReferenceEqualityComparer.Instance);
            var current = root;
            foreach (var row in rows)
            {
                var next = current.Find(JsonPointer.Parse(row.List));
                if (next is null)
                {
                    break;
                }

                chain.Add(next);
                current = next.Element;
            }

            return chain;
        }
    }

    /// <summary>Lo stesso punto dello stesso documento: serve a non ripetere la testata per ogni riga.</summary>
    private sealed class ElementComparer : IEqualityComparer<JsonElement>
    {
        public static readonly ElementComparer Instance = new();

        public bool Equals(JsonElement x, JsonElement y) => x.Equals(y);

        public int GetHashCode(JsonElement element) => element.GetHashCode();
    }
}

public sealed class UnreadableDocumentException(int index, string message) : Exception(message)
{
    /// <summary>Posizione del file tra quelli ricevuti.</summary>
    public int Index { get; } = index;
}
