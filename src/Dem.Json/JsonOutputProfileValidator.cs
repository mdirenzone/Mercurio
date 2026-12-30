namespace Dem.Json;

/// <summary>Controlla un profilo in uscita prima dell'uso.</summary>
public static class JsonOutputProfileValidator
{
    public static IReadOnlyList<string> Validate(JsonOutputProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            errors.Add("Il nome del profilo è obbligatorio.");
        }

        JsonProfileValidator.CheckFormat(profile.Csv, true, errors);
        if (!profile.Csv.Header && profile.Columns is not { Count: > 0 })
        {
            errors.Add("Senza intestazione nel CSV vanno indicate le colonne, in ordine.");
        }

        if (profile.Columns is not null && profile.Columns.Distinct(StringComparer.Ordinal).Count() != profile.Columns.Count)
        {
            errors.Add("Una colonna è indicata più volte.");
        }

        if (profile.Root is ValueNode)
        {
            errors.Add("Il documento deve essere un oggetto o un elenco.");
        }

        if (profile.KeyColumn is not null)
        {
            CheckColumns([profile.KeyColumn], "Chiave del documento", profile.Columns, errors);
        }

        Check(profile.Root, "", false, profile.Columns, errors);
        return errors;
    }

    /// <summary>Colonne che il profilo legge, usate per controllare l'intestazione del CSV.</summary>
    internal static IEnumerable<string> ColumnsOf(OutputNode node) => node switch
    {
        ObjectNode item => item.Properties.SelectMany(property => ColumnsOf(property.Value)),
        RepeatNode repeat => repeat.GroupBy.Concat(ColumnsOf(repeat.Item)),
        ListNode list => list.Items.SelectMany(ColumnsOf),
        ValueNode value => new[] { value.Column, value.Sum }.OfType<string>().Concat(value.Reference?.Keys ?? []),
        _ => []
    };

    private static void Check(OutputNode node, string location, bool insideRepeat, IReadOnlyList<string>? columns, List<string> errors)
    {
        var place = location.Length == 0 ? "Documento" : location;
        switch (node)
        {
            case ObjectNode item:
                foreach (var group in item.Properties.GroupBy(property => property.Name, StringComparer.Ordinal).Where(group => group.Count() > 1))
                {
                    errors.Add(place + ": la proprietà \"" + group.Key + "\" è presente più volte.");
                }

                foreach (var property in item.Properties)
                {
                    Check(property.Value, location + "/" + JsonPointer.Escape(property.Name), insideRepeat, columns, errors);
                }

                break;
            case RepeatNode repeat:
                CheckColumns(repeat.GroupBy, place, columns, errors);
                if (CanVanish(repeat.Item))
                {
                    errors.Add(place + ": un elemento dell'elenco non può sparire quando un dato è vuoto, perché la riga andrebbe persa. Per le righe senza dettaglio usare la chiave vuota (skipEmptyKey).");
                }

                Check(repeat.Item, location + "/*", true, columns, errors);
                break;
            case ListNode list:
                for (var i = 0; i < list.Items.Count; i++)
                {
                    Check(list.Items[i], location + "/" + i, insideRepeat, columns, errors);
                }

                break;
            case ValueNode value:
                CheckValue(value, place, insideRepeat, columns, errors);
                break;
        }
    }

    private static void CheckValue(ValueNode value, string place, bool insideRepeat, IReadOnlyList<string>? columns, List<string> errors)
    {
        var origins = new[] { value.Column is not null, value.Sum is not null, value.Constant is not null, value.Counter, value.Reference is not null }.Count(present => present);
        if (origins != 1)
        {
            errors.Add(place + ": va indicata una sola origine tra colonna, somma, valore fisso, contatore e riferimento.");
            return;
        }

        CheckColumns(ColumnsOf(value), place, columns, errors);
        if (value.Counter && !insideRepeat)
        {
            errors.Add(place + ": il contatore ha senso solo dentro un elenco ricavato dalle righe.");
        }

        if (value.Sum is not null && value.Type != OutputType.Number)
        {
            errors.Add(place + ": una somma deve essere di tipo numerico.");
        }

        if (value.Reference is not null && (string.IsNullOrWhiteSpace(value.Reference.Name) || value.Reference.Keys.Count == 0))
        {
            errors.Add(place + ": il riferimento deve avere un nome e almeno una colonna chiave.");
        }

        if (value.Constant is not null && value.ValueMap is null
            && (value.Constant.Length == 0
                || (value.Type == OutputType.Number && !ValueParser.TryInvariant(value.Constant, out _))
                || (value.Type == OutputType.Boolean && value.Constant is not ("true" or "false"))))
        {
            errors.Add(place + ": il valore fisso non è adatto al tipo.");
        }

        if (value.Type == OutputType.Date)
        {
            CheckDate(value, place, errors);
        }
    }

    private static void CheckDate(ValueNode value, string place, List<string> errors)
    {
        if (value.InputDateFormats is { Count: 0 })
        {
            errors.Add(place + ": manca il formato della data nel CSV.");
        }

        foreach (var format in value.InputDateFormats ?? [])
        {
            JsonProfileValidator.AddDateError(place + ": il formato della data nel CSV", format, DateFormats.ReadingError(format), errors);
        }

        var error = value.OutputDateFormat is null ? null : DateFormats.WritingError(value.OutputDateFormat);
        JsonProfileValidator.AddDateError(place + ": il formato della data da scrivere", value.OutputDateFormat, error, errors);
        if (error is null && value.Constant is not null && value.ValueMap is null && !JsonBuilder.IsWrittenDate(value.Constant, value))
        {
            errors.Add(place + ": il valore fisso non è una data nel formato da scrivere.");
        }
    }

    private static bool CanVanish(OutputNode item) => item switch
    {
        ValueNode value => value.Empty is WhenEmpty.Omit or WhenEmpty.OmitObject,
        RepeatNode repeat => repeat.Empty is WhenEmpty.Omit or WhenEmpty.OmitObject,
        ListNode list => list.Empty is WhenEmpty.Omit or WhenEmpty.OmitObject,
        ObjectNode node => node.Properties.Any(property => JsonBuilder.EmptyOf(property.Value) == WhenEmpty.OmitObject),
        _ => false
    };

    private static void CheckColumns(IEnumerable<string> used, string place, IReadOnlyList<string>? columns, List<string> errors)
    {
        if (columns is null)
        {
            return;
        }

        foreach (var column in used.Where(column => !columns.Contains(column, StringComparer.Ordinal)))
        {
            errors.Add(place + ": la colonna \"" + column + "\" non è tra quelle del profilo.");
        }
    }
}
