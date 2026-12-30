using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dem.Json;

/// <summary>
/// Controlla un documento con uno schema OpenAPI 3.0. Copre le regole di uso comune; se lo schema ne contiene
/// una sconosciuta il contratto non si carica, perché un controllo parziale darebbe una falsa sicurezza.
/// </summary>
public sealed class JsonContract
{
    // Descrizioni e indicazioni che non impongono nulla al documento.
    private static readonly HashSet<string> Annotations = new(StringComparer.Ordinal)
    {
        "title", "description", "example", "examples", "default", "deprecated", "readOnly", "writeOnly", "discriminator", "externalDocs", "xml"
    };

    private static readonly HashSet<string> Rules = new(StringComparer.Ordinal)
    {
        "$ref", "type", "nullable", "enum", "required", "properties", "additionalProperties", "items", "allOf", "oneOf", "anyOf", "not", "format", "pattern",
        "minLength", "maxLength", "minItems", "maxItems", "minimum", "maximum", "exclusiveMinimum", "exclusiveMaximum"
    };

    // I formati della seconda riga descrivono la rappresentazione e non aggiungono vincoli controllabili sul testo.
    private static readonly HashSet<string> Formats = new(StringComparer.Ordinal)
    {
        "date", "date-time", "email", "uuid", "uri", "int32", "int64",
        "float", "double", "password", "byte", "binary"
    };

    private readonly JsonElement _document;
    private readonly JsonElement _schema;

    private JsonContract(JsonElement document, JsonElement schema)
    {
        _document = document;
        _schema = schema;
    }

    /// <param name="document">Documento OpenAPI in formato JSON.</param>
    /// <param name="schemaPath">Percorso dello schema da usare, per esempio <c>/components/schemas/Ordine</c>.</param>
    /// <exception cref="InvalidContractException">Lo schema manca o contiene regole non gestite.</exception>
    public static JsonContract Load(ReadOnlyMemory<byte> document, string schemaPath)
    {
        using var parsed = JsonDocumentReader.Read(document, JsonToCsvConverter.DefaultMaxBytes, out var error);
        if (parsed is null)
        {
            throw new InvalidContractException(error!);
        }

        var root = parsed.RootElement.Clone();
        if (!JsonPointer.TryParse(schemaPath, out var pointer) || pointer.Find(root) is not { ValueKind: JsonValueKind.Object } schema)
        {
            throw new InvalidContractException("Lo schema " + schemaPath + " non esiste nel contratto.");
        }

        var contract = new JsonContract(root, schema);
        contract.CheckSchema(schema, schemaPath, new HashSet<string>(StringComparer.Ordinal) { "#" + schemaPath });
        return contract;
    }

    /// <summary>Titolo, versione e schemi disponibili, per scegliere quello da usare.</summary>
    /// <exception cref="InvalidContractException">Il documento non è un contratto OpenAPI in formato JSON.</exception>
    public static ContractDescription Describe(ReadOnlyMemory<byte> document)
    {
        using var parsed = JsonDocumentReader.Read(document, JsonToCsvConverter.DefaultMaxBytes, out var error);
        if (parsed is null)
        {
            throw new InvalidContractException(error!);
        }

        const string schemasPath = "/components/schemas";
        if (JsonPointer.Parse(schemasPath).Find(parsed.RootElement) is not { ValueKind: JsonValueKind.Object } schemas)
        {
            throw new InvalidContractException("Il file non è un contratto OpenAPI: non contiene schemi.");
        }

        return new ContractDescription(
            Text("/info/title"),
            Text("/info/version"),
            [.. schemas.EnumerateObject().Select(schema => new ContractSchema(schema.Name, schemasPath + "/" + JsonPointer.Escape(schema.Name)))]);

        string? Text(string path) =>
            JsonPointer.Parse(path).Find(parsed.RootElement) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
    }

    public IReadOnlyList<ConversionError> Validate(ReadOnlyMemory<byte> json)
    {
        using var document = JsonDocumentReader.Read(json, JsonToCsvConverter.DefaultMaxBytes, out var error);
        if (document is null)
        {
            return [new ConversionError(error!)];
        }

        var report = new Report();
        Check(document.RootElement, _schema, "", report);
        if (report.Errors.Count == 0)
        {
            FindUnknown(document.RootElement, "", report);
        }

        return report.Errors;
    }

    // La ricorsione finisce sempre: i richiami senza fine sono esclusi al caricamento e il documento ha una profondità limitata.
    private void Check(JsonElement value, JsonElement schema, string location, Report report)
    {
        // In OpenAPI 3.0 le regole accanto a un $ref non valgono.
        if (schema.TryGetProperty("$ref", out var reference))
        {
            Check(value, Resolve(reference.GetString()!), location, report);
            return;
        }

        if (value.ValueKind == JsonValueKind.Null && schema.TryGetProperty("nullable", out var nullable) && nullable.ValueKind == JsonValueKind.True)
        {
            return;
        }

        if (schema.TryGetProperty("type", out var type) && !HasType(value, type.GetString()!))
        {
            report.Add("Il contratto prevede " + TypeName(type.GetString()!) + ".", location);
            return;
        }

        if (schema.TryGetProperty("enum", out var allowed) && !allowed.EnumerateArray().Any(item => JsonElement.DeepEquals(item, value)))
        {
            report.Add("Il valore " + DocumentExtractor.Show(value.ToString()) + " non è ammesso dal contratto (" + string.Join(", ", allowed.EnumerateArray().Select(item => item.ToString())) + ").", location);
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                CheckObject(value, schema, location, report);
                break;
            case JsonValueKind.Array:
                CheckArray(value, schema, location, report);
                break;
            case JsonValueKind.String:
                CheckText(value.GetString()!, schema, location, report);
                break;
            case JsonValueKind.Number:
                CheckNumber(value, schema, location, report);
                break;
        }

        CheckCombinations(value, schema, location, report);
    }

    private void CheckObject(JsonElement value, JsonElement schema, string location, Report report)
    {
        if (schema.TryGetProperty("required", out var required))
        {
            foreach (var name in required.EnumerateArray().Select(item => item.GetString()!).Where(name => !value.TryGetProperty(name, out _)))
            {
                report.Add("Manca un dato obbligatorio per il contratto.", location + "/" + JsonPointer.Escape(name));
            }
        }

        var described = schema.TryGetProperty("properties", out var properties);
        if (described)
        {
            report.Described.Add(location);
            foreach (var property in properties.EnumerateObject())
            {
                if (value.TryGetProperty(property.Name, out var child))
                {
                    var place = location + "/" + JsonPointer.Escape(property.Name);
                    report.Known.Add(place);
                    Check(child, property.Value, place, report);
                }
            }
        }

        if (!schema.TryGetProperty("additionalProperties", out var additional))
        {
            return;
        }

        foreach (var property in value.EnumerateObject().Where(property => !described || !properties.TryGetProperty(property.Name, out _)))
        {
            var place = location + "/" + JsonPointer.Escape(property.Name);
            if (additional.ValueKind == JsonValueKind.False)
            {
                report.Add("La proprietà non è ammessa dal contratto.", place);
                continue;
            }

            report.Known.Add(place);
            if (additional.ValueKind == JsonValueKind.Object)
            {
                Check(property.Value, additional, place, report);
            }
        }
    }

    private void CheckArray(JsonElement value, JsonElement schema, string location, Report report)
    {
        var count = value.GetArrayLength();
        if (schema.TryGetProperty("minItems", out var min) && count < min.GetInt32())
        {
            report.Add("L'elenco ha " + count + " elementi: il minimo è " + min.GetInt32() + ".", location);
        }

        if (schema.TryGetProperty("maxItems", out var max) && count > max.GetInt32())
        {
            report.Add("L'elenco ha " + count + " elementi: il massimo è " + max.GetInt32() + ".", location);
        }

        if (schema.TryGetProperty("items", out var items))
        {
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                Check(item, items, location + "/" + index++, report);
            }
        }
    }

    private static void CheckText(string text, JsonElement schema, string location, Report report)
    {
        // Lo standard conta i caratteri Unicode, non le posizioni in memoria.
        var length = text.EnumerateRunes().Count();
        if (schema.TryGetProperty("minLength", out var min) && length < min.GetInt32())
        {
            report.Add("Il testo ha " + length + " caratteri: il minimo è " + min.GetInt32() + ".", location);
        }

        if (schema.TryGetProperty("maxLength", out var max) && length > max.GetInt32())
        {
            report.Add("Il testo ha " + length + " caratteri: il massimo è " + max.GetInt32() + ".", location);
        }

        if (schema.TryGetProperty("pattern", out var pattern) && !Regex.IsMatch(text, pattern.GetString()!, RegexOptions.ECMAScript, TimeSpan.FromSeconds(1)))
        {
            report.Add("Il testo " + DocumentExtractor.Show(text) + " non rispetta la forma prevista dal contratto.", location);
        }

        var valid = !schema.TryGetProperty("format", out var format) || format.GetString() switch
        {
            "date" => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            "date-time" => ValueParser.TryDate(text, ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"], out _) && (text.EndsWith('Z') || text.LastIndexOfAny(['+', '-']) > 10),
            "email" => text.Split('@') is [{ Length: > 0 }, { Length: > 0 }] && !text.Any(char.IsWhiteSpace),
            "uuid" => Guid.TryParseExact(text, "D", out _),
            "uri" => Uri.TryCreate(text, UriKind.Absolute, out _),
            _ => true
        };
        if (!valid)
        {
            report.Add("Il valore " + DocumentExtractor.Show(text) + " non ha la forma prevista dal contratto (" + format.GetString() + ").", location);
        }
    }

    private static void CheckNumber(JsonElement value, JsonElement schema, string location, Report report)
    {
        // decimal copre i documenti prodotti qui; oltre, il confronto non sarebbe esatto.
        if (!value.TryGetDecimal(out var number))
        {
            report.Add("Il numero è troppo grande per essere controllato.", location);
            return;
        }

        if (schema.TryGetProperty("format", out var format)
            && ((format.GetString() == "int32" && number is < int.MinValue or > int.MaxValue) || (format.GetString() == "int64" && number is < long.MinValue or > long.MaxValue)))
        {
            report.Add("Il numero " + number.ToString(CultureInfo.InvariantCulture) + " è troppo grande per il contratto (" + format.GetString() + ").", location);
        }

        CheckLimit("minimum", "exclusiveMinimum", (actual, limit) => actual.CompareTo(limit), "minimo");
        CheckLimit("maximum", "exclusiveMaximum", (actual, limit) => limit.CompareTo(actual), "massimo");

        void CheckLimit(string limitName, string exclusiveName, Func<decimal, decimal, int> compare, string label)
        {
            if (!schema.TryGetProperty(limitName, out var limit))
            {
                return;
            }

            var exclusive = schema.TryGetProperty(exclusiveName, out var flag) && flag.ValueKind == JsonValueKind.True;
            var order = compare(number, limit.GetDecimal());
            if (order < 0 || (order == 0 && exclusive))
            {
                report.Add("Il numero " + number.ToString(CultureInfo.InvariantCulture) + " è fuori dai limiti: il " + label + " è " + limit.GetRawText() + (exclusive ? " escluso." : "."), location);
            }
        }
    }

    private void CheckCombinations(JsonElement value, JsonElement schema, string location, Report report)
    {
        if (schema.TryGetProperty("allOf", out var all))
        {
            foreach (var part in all.EnumerateArray())
            {
                Check(value, part, location, report);
            }
        }

        CheckAlternatives("oneOf", true);
        CheckAlternatives("anyOf", false);
        if (schema.TryGetProperty("not", out var excluded) && Try(value, excluded, location).Errors.Count == 0)
        {
            report.Add("I dati corrispondono a una combinazione esclusa dal contratto.", location);
        }

        void CheckAlternatives(string keyword, bool onlyOne)
        {
            if (!schema.TryGetProperty(keyword, out var alternatives))
            {
                return;
            }

            var attempts = alternatives.EnumerateArray().Select(alternative => Try(value, alternative, location)).ToList();
            var valid = attempts.Where(attempt => attempt.Errors.Count == 0).ToList();
            if (valid.Count == 0)
            {
                // Gli errori della forma più vicina dicono cosa correggere meglio di un generico "nessuna corrisponde".
                report.Merge(attempts.MinBy(attempt => attempt.Errors.Count)!);
                return;
            }

            if (onlyOne && valid.Count > 1)
            {
                report.Add("I dati corrispondono a più forme alternative del contratto: deve essere una sola.", location);
                return;
            }

            foreach (var attempt in valid)
            {
                report.Merge(attempt);
            }
        }
    }

    private Report Try(JsonElement value, JsonElement schema, string location)
    {
        var attempt = new Report();
        Check(value, schema, location, attempt);
        return attempt;
    }

    /// <summary>
    /// Segnala le proprietà che il contratto non descrive. Chi riceve di solito le ignora: un nome sbagliato
    /// su un dato facoltativo passerebbe quindi inosservato.
    /// </summary>
    private static void FindUnknown(JsonElement value, string location, Report report)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                FindUnknown(item, location + "/" + index++, report);
            }
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                var place = location + "/" + JsonPointer.Escape(property.Name);
                if (report.Described.Contains(location) && !report.Known.Contains(place))
                {
                    report.Add("La proprietà non è prevista dal contratto.", place);
                }
                else
                {
                    FindUnknown(property.Value, place, report);
                }
            }
        }
    }

    private void CheckSchema(JsonElement schema, string place, HashSet<string> visited)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidContractException("Schema non valido in " + place + ".");
        }

        CheckLoops(schema, place, []);

        if (schema.TryGetProperty("$ref", out var reference))
        {
            var target = reference.GetString() ?? "";
            if (visited.Add(target))
            {
                CheckSchema(Resolve(target), target, visited);
            }

            return;
        }

        foreach (var rule in schema.EnumerateObject())
        {
            if (Annotations.Contains(rule.Name) || rule.Name.StartsWith("x-", StringComparison.Ordinal))
            {
                continue;
            }

            if (!Rules.Contains(rule.Name))
            {
                throw new InvalidContractException("Il contratto usa la regola \"" + rule.Name + "\", non ancora gestita (" + place + ").");
            }

            var here = place + "/" + rule.Name;
            if (!WellFormed(rule.Name, rule.Value))
            {
                throw new InvalidContractException("La regola \"" + rule.Name + "\" non è scritta correttamente (" + place + ").");
            }

            switch (rule.Name)
            {
                case "type" when rule.Value.ValueKind != JsonValueKind.String || TypeName(rule.Value.GetString()!) is null:
                case "exclusiveMinimum" or "exclusiveMaximum" when rule.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False):
                    // Forme di OpenAPI 3.1: lette come 3.0 darebbero un controllo sbagliato.
                    throw new InvalidContractException("Il contratto usa una forma non gestita per \"" + rule.Name + "\" (" + place + ").");
                case "format" when !Formats.Contains(rule.Value.GetString()!):
                    throw new InvalidContractException("Il contratto usa il formato \"" + rule.Value.GetString() + "\", non ancora gestito (" + place + ").");
                case "pattern" when !ValidPattern(rule.Value.GetString()!):
                    throw new InvalidContractException("Il contratto contiene un'espressione non valida (" + place + ").");
                case "properties":
                    foreach (var property in rule.Value.EnumerateObject())
                    {
                        CheckSchema(property.Value, here + "/" + property.Name, visited);
                    }

                    break;
                case "allOf" or "oneOf" or "anyOf":
                    foreach (var part in rule.Value.EnumerateArray())
                    {
                        CheckSchema(part, here, visited);
                    }

                    break;
                case "items" or "not":
                case "additionalProperties" when rule.Value.ValueKind == JsonValueKind.Object:
                    CheckSchema(rule.Value, here, visited);
                    break;
            }
        }
    }

    /// <summary>Uno schema può contenere sé stesso in una proprietà, ma non coincidere con sé stesso: il controllo non finirebbe.</summary>
    private void CheckLoops(JsonElement schema, string place, IReadOnlyList<string> followed)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (schema.TryGetProperty("$ref", out var reference))
        {
            var target = reference.ToString();
            if (followed.Contains(target))
            {
                throw new InvalidContractException("Lo schema richiama sé stesso senza fine (" + place + ").");
            }

            CheckLoops(Resolve(target), place, [.. followed, target]);
            return;
        }

        foreach (var keyword in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (schema.TryGetProperty(keyword, out var parts) && parts.ValueKind == JsonValueKind.Array)
            {
                foreach (var part in parts.EnumerateArray())
                {
                    CheckLoops(part, place, followed);
                }
            }
        }

        if (schema.TryGetProperty("not", out var excluded))
        {
            CheckLoops(excluded, place, followed);
        }
    }

    private static bool WellFormed(string rule, JsonElement value) => rule switch
    {
        "minLength" or "maxLength" or "minItems" or "maxItems" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) && count >= 0,
        "minimum" or "maximum" => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out _),
        "required" => value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String),
        "enum" => value.ValueKind == JsonValueKind.Array,
        "allOf" or "oneOf" or "anyOf" => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0,
        "properties" => value.ValueKind == JsonValueKind.Object,
        "nullable" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "additionalProperties" => value.ValueKind is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Object,
        "pattern" or "format" => value.ValueKind == JsonValueKind.String,
        _ => true
    };

    private JsonElement Resolve(string reference) =>
        reference.StartsWith('#') && JsonPointer.TryParse(reference[1..], out var pointer) && pointer.Find(_document) is JsonElement target
            ? target
            : throw new InvalidContractException("Il riferimento " + reference + " non esiste nel contratto.");

    private static bool HasType(JsonElement value, string type) => type switch
    {
        "object" => value.ValueKind == JsonValueKind.Object,
        "array" => value.ValueKind == JsonValueKind.Array,
        "string" => value.ValueKind == JsonValueKind.String,
        "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) && decimal.Truncate(number) == number,
        _ => value.ValueKind == JsonValueKind.Number
    };

    private static bool ValidPattern(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.ECMAScript);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static string? TypeName(string type) => type switch
    {
        "object" => "un oggetto",
        "array" => "un elenco",
        "string" => "un testo",
        "boolean" => "vero o falso",
        "integer" => "un numero intero",
        "number" => "un numero",
        _ => null
    };

    private sealed class Report
    {
        public List<ConversionError> Errors { get; } = [];

        /// <summary>Proprietà del documento previste da almeno una parte valida dello schema.</summary>
        public HashSet<string> Known { get; } = new(StringComparer.Ordinal);

        /// <summary>Oggetti di cui lo schema elenca le proprietà: solo lì una sconosciuta è un'anomalia.</summary>
        public HashSet<string> Described { get; } = new(StringComparer.Ordinal);

        public void Add(string message, string location) =>
            Errors.Add(new ConversionError(message, Location: location.Length == 0 ? "/" : location));

        public void Merge(Report other)
        {
            Errors.AddRange(other.Errors);
            Known.UnionWith(other.Known);
            Described.UnionWith(other.Described);
        }
    }
}

public sealed record ContractDescription(string? Title, string? Version, IReadOnlyList<ContractSchema> Schemas);

public sealed record ContractSchema(string Name, string Path);

public sealed class InvalidContractException(string message) : Exception(message);
