using System.Globalization;

namespace Dem.Json;

/// <summary>Profilo già controllato, con i percorsi pronti all'uso.</summary>
internal sealed class CompiledProfile
{
    public CompiledProfile(JsonProfile profile)
    {
        Rows = [.. profile.Rows.Select(row => new CompiledRow(JsonPointer.Parse(row.List), row.List, row.AllowEmpty))];
        Fields = [.. profile.Fields.Select(field => new CompiledField(field, [.. (field.Sources ?? []).Select(Compile)], ParseDefault(field)))];
        Recognition = [.. (profile.Recognition ?? []).Select(Compile)];
        References = [.. (profile.References ?? []).Select(reference => new CompiledReference(
            reference.Name,
            [.. reference.Keys.Select(key => profile.Fields.ToList().FindIndex(field => field.Name == key))],
            Compile(reference.Value)))];
        Csv = profile.Csv;
        Key = profile.Key is null ? null : Compile(profile.Key);
    }

    public IReadOnlyList<CompiledRow> Rows { get; }

    public IReadOnlyList<CompiledField> Fields { get; }

    public IReadOnlyList<CompiledCondition> Recognition { get; }

    public IReadOnlyList<CompiledReference> References { get; }

    public CsvFormat Csv { get; }

    public CompiledSource? Key { get; }

    public static object? ParseDefault(FieldRule field)
    {
        if (field.Default is null)
        {
            return null;
        }

        return field.Type switch
        {
            FieldType.Number when ValueParser.TryInvariant(field.Default, out var number) => number,
            FieldType.Date when DateTime.TryParseExact(field.Default, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) => date,
            FieldType.Text => field.Default,
            _ => throw new FormatException("Valore predefinito non valido: " + field.Default)
        };
    }

    internal static CompiledSource Compile(ValueSource source) =>
        new(source.Level, JsonPointer.Parse(source.Path), [.. (source.Lookups ?? []).Select(lookup => new CompiledLookup(JsonPointer.Parse(lookup.List), [.. lookup.Where.Select(Compile)]))]);

    private static CompiledCondition Compile(Condition condition) =>
        new(
            JsonPointer.Parse(condition.Path),
            condition.Constant?.Trim(),
            condition.Other is null ? null : new CompiledRef(condition.Other.Level, JsonPointer.Parse(condition.Other.Path)),
            condition.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
}

internal sealed record CompiledRow(JsonPointer List, string Name, bool AllowEmpty);

internal sealed record CompiledField(FieldRule Rule, IReadOnlyList<CompiledSource> Sources, object? Default);

/// <param name="Keys">Posizioni dei campi chiave.</param>
internal sealed record CompiledReference(string Name, IReadOnlyList<int> Keys, CompiledSource Value);

internal sealed record CompiledSource(int Level, JsonPointer Path, IReadOnlyList<CompiledLookup> Lookups);

// Classe e non record: fa da chiave dell'indice, che deve distinguere le singole ricerche.
internal sealed class CompiledLookup(JsonPointer list, IReadOnlyList<CompiledCondition> where)
{
    public JsonPointer List { get; } = list;

    public IReadOnlyList<CompiledCondition> Where { get; } = where;
}

internal sealed record CompiledCondition(JsonPointer Path, string? Constant, CompiledRef? Other, StringComparer Comparer);

internal sealed record CompiledRef(int Level, JsonPointer Path);
