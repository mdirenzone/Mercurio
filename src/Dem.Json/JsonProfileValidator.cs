namespace Dem.Json;

/// <summary>Controlla un profilo prima dell'uso, senza bisogno di un documento.</summary>
public static class JsonProfileValidator
{
    public static IReadOnlyList<string> Validate(JsonProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            errors.Add("Il nome del profilo è obbligatorio.");
        }

        for (var i = 0; i < profile.Rows.Count; i++)
        {
            CheckPath(profile.Rows[i].List, "Elenco di righe " + (i + 1), errors);
        }

        foreach (var condition in profile.Recognition ?? [])
        {
            // Il riconoscimento avviene prima di creare le righe: esiste solo il documento.
            CheckCondition(condition, 0, "Riconoscimento", errors);
        }

        if (profile.Fields.Count == 0)
        {
            errors.Add("Il profilo non contiene campi.");
        }

        foreach (var group in profile.Fields.GroupBy(field => field.Name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
        {
            errors.Add("Il campo " + group.Key + " è presente più volte.");
        }

        foreach (var field in profile.Fields)
        {
            CheckField(field, profile.Rows.Count, errors);
        }

        foreach (var reference in profile.References ?? [])
        {
            CheckReference(reference, profile, errors);
        }

        if (profile.Key is not null)
        {
            CheckSource(profile.Key, 0, "Chiave del documento", errors);
        }

        if (profile.FileName is not null)
        {
            var problem = FileNames.PatternError(profile.FileName);
            if (problem is not null)
            {
                errors.Add("Il nome del file " + problem + ".");
            }

            if (profile.Key is null)
            {
                errors.Add("Il nome del file richiede la chiave del documento.");
            }
        }

        CheckCsv(profile, errors);
        return errors;
    }

    private static void CheckField(FieldRule field, int levels, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(field.Name))
        {
            errors.Add("Un campo non ha nome.");
            return;
        }

        var sources = field.Sources ?? [];
        if (field.Required && sources.Count == 0 && field.Default is null)
        {
            errors.Add(field.Name + ": è obbligatorio, ma non ha né una sorgente né un valore fisso.");
        }

        foreach (var source in sources)
        {
            CheckSource(source, levels, field.Name, errors);
        }

        if (field.MaxLength is < 1)
        {
            errors.Add(field.Name + ": la lunghezza massima deve essere almeno 1.");
        }

        if (field.Decimals is < 0 or > 28)
        {
            errors.Add(field.Name + ": i decimali devono essere tra 0 e 28.");
        }

        if (field.Type == FieldType.Number && !string.IsNullOrEmpty(field.InputThousandSeparator)
            && field.InputThousandSeparator == (string.IsNullOrEmpty(field.InputDecimalSeparator) ? "." : field.InputDecimalSeparator))
        {
            errors.Add(field.Name + ": il separatore delle migliaia e quello dei decimali devono essere diversi.");
        }

        if (field.Type == FieldType.Date && sources.Count > 0)
        {
            if (field.InputDateFormats is not { Count: > 0 })
            {
                errors.Add(field.Name + ": manca il formato della data nel documento.");
            }
            else
            {
                foreach (var format in field.InputDateFormats)
                {
                    AddDateError(field.Name + ": il formato della data nel documento", format, DateFormats.ReadingError(format), errors);
                }
            }
        }

        if (field.OutputDateFormat is not null)
        {
            AddDateError(field.Name + ": il formato della data da scrivere", field.OutputDateFormat, DateFormats.WritingError(field.OutputDateFormat), errors);
        }

        try
        {
            _ = CompiledProfile.ParseDefault(field);
        }
        catch (FormatException)
        {
            errors.Add(field.Name + ": il valore predefinito non è adatto al tipo del campo.");
        }
    }

    private static void CheckSource(ValueSource source, int levels, string owner, List<string> errors)
    {
        CheckLevel(source.Level, levels, owner, errors);
        CheckPath(source.Path, owner, errors);
        foreach (var lookup in source.Lookups ?? [])
        {
            CheckPath(lookup.List, owner, errors);
            foreach (var condition in lookup.Where)
            {
                CheckCondition(condition, levels, owner, errors);
            }
        }
    }

    private static void CheckCondition(Condition condition, int levels, string owner, List<string> errors)
    {
        CheckPath(condition.Path, owner, errors);
        if (condition.Constant is null == condition.Other is null)
        {
            errors.Add(owner + ": una condizione deve indicare un valore costante oppure un altro dato, non entrambi.");
        }

        if (condition.Constant is not null && string.IsNullOrWhiteSpace(condition.Constant))
        {
            errors.Add(owner + ": il valore da confrontare è vuoto.");
        }

        if (condition.Other is not null)
        {
            CheckLevel(condition.Other.Level, levels, owner, errors);
            CheckPath(condition.Other.Path, owner, errors);
        }
    }

    private static void CheckLevel(int level, int levels, string owner, List<string> errors)
    {
        if (level < 0 || level > levels)
        {
            errors.Add(owner + ": il livello " + level + " non esiste (ammessi da 0 a " + levels + ").");
        }
    }

    private static void CheckPath(string? path, string owner, List<string> errors)
    {
        if (!JsonPointer.TryParse(path, out _))
        {
            errors.Add(owner + ": il percorso \"" + path + "\" non è valido.");
        }
    }

    private static void CheckReference(ReferenceRule reference, JsonProfile profile, List<string> errors)
    {
        var owner = "Riferimento " + reference.Name;
        if (string.IsNullOrWhiteSpace(reference.Name) || reference.Keys.Count == 0)
        {
            errors.Add(owner + ": servono un nome e almeno un campo chiave.");
        }

        foreach (var key in reference.Keys.Where(key => !profile.Fields.Any(field => field.Name == key)))
        {
            errors.Add(owner + ": il campo chiave " + key + " non esiste.");
        }

        CheckSource(reference.Value, profile.Rows.Count, owner, errors);
    }

    private static void CheckCsv(JsonProfile profile, List<string> errors)
    {
        var csv = profile.Csv;
        CheckFormat(csv, false, errors);
        if (csv.Header && !string.IsNullOrEmpty(csv.Separator))
        {
            foreach (var field in profile.Fields.Where(field => field.Name is not null && CsvWriter.HasUnsafeText(field.Name, csv)))
            {
                errors.Add(field.Name + ": il nome contiene un carattere non ammesso nell'intestazione del CSV.");
            }
        }
    }

    /// <param name="reading">Vero se il CSV va letto: la data deve allora essere completa.</param>
    internal static void CheckFormat(CsvFormat csv, bool reading, List<string> errors)
    {
        // Con più caratteri, un testo che finisce con l'inizio del separatore non si distinguerebbe più.
        if (csv.Separator is not { Length: 1 } || char.IsLetterOrDigit(csv.Separator[0]) || csv.Separator[0] is '"' or '\r' or '\n' or ' ' or '\0')
        {
            errors.Add("CSV: il separatore manca o non è valido: serve un solo carattere, non una lettera, una cifra o uno spazio.");
            return;
        }

        if (csv.DecimalSeparator is not ("." or ","))
        {
            errors.Add("CSV: il separatore dei decimali deve essere il punto o la virgola.");
        }
        else if (csv.Quoting == CsvQuoting.Never && csv.DecimalSeparator == csv.Separator)
        {
            errors.Add("CSV: senza virgolette, il separatore di colonna e quello dei decimali devono essere diversi.");
        }

        AddDateError("CSV: il formato della data", csv.DateFormat, reading ? DateFormats.ReadingError(csv.DateFormat) : DateFormats.WritingError(csv.DateFormat), errors);

        if (csv.UnsafeTextReplacement is not null && CsvWriter.HasUnsafeText(csv.UnsafeTextReplacement, csv))
        {
            errors.Add("CSV: il testo sostitutivo contiene a sua volta un carattere non ammesso.");
        }
    }

    internal static void AddDateError(string owner, string? format, string? error, List<string> errors)
    {
        if (error is not null)
        {
            errors.Add(owner + " \"" + format + "\" " + error + ".");
        }
    }
}
