using System.Text.Encodings.Web;
using System.Text.Json;

namespace Dem.Json;

public sealed record JsonBuildResult(ConversionStatus Status, byte[]? Json, IReadOnlyList<ConversionError> Errors, int ErrorCount, string? Key = null);

/// <summary>
/// Ricostruisce il JSON da un CSV. Come in entrata vale "tutto o niente"; se c'è un contratto,
/// il documento viene consegnato solo se lo rispetta.
/// </summary>
public sealed class CsvToJsonConverter
{
    private static readonly JsonSerializerOptions Output = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly JsonOutputProfile _profile;
    private readonly JsonContract? _contract;
    private readonly int _maxBytes;

    /// <exception cref="InvalidProfileException">Il profilo contiene errori.</exception>
    public CsvToJsonConverter(JsonOutputProfile profile, JsonContract? contract = null, int maxBytes = JsonToCsvConverter.DefaultMaxBytes)
    {
        var errors = JsonOutputProfileValidator.Validate(profile);
        if (errors.Count > 0)
        {
            throw new InvalidProfileException(errors);
        }

        _profile = profile;
        _contract = contract;
        _maxBytes = maxBytes;
    }

    public JsonBuildResult Convert(ReadOnlyMemory<byte> csv, IReferenceSource? references = null)
    {
        var errors = new ErrorList();
        var content = CsvReader.Read(csv, _profile.Csv, _profile.Columns, _maxBytes, errors);
        if (content is null || !HasColumns(content, errors))
        {
            return Rejected(errors);
        }

        var builder = new JsonBuilder(_profile, content, references ?? ReferenceSet.Empty, errors);
        var key = builder.ReadKey();
        var root = builder.Build();
        if (errors.Count > 0)
        {
            return Rejected(errors, key);
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(root, Output);
        foreach (var violation in _contract?.Validate(json) ?? [])
        {
            errors.Add(violation);
        }

        return errors.Count > 0 ? Rejected(errors, key) : new JsonBuildResult(ConversionStatus.Converted, json, [], 0, key);
    }

    private bool HasColumns(CsvContent content, ErrorList errors)
    {
        foreach (var column in JsonOutputProfileValidator.ColumnsOf(_profile.Root).Concat(_profile.KeyColumn is null ? [] : [_profile.KeyColumn]).Distinct(StringComparer.Ordinal).Except(content.Columns, StringComparer.Ordinal))
        {
            errors.Add(new ConversionError("La colonna manca nel file.", Field: column));
        }

        return errors.Count == 0;
    }

    private static JsonBuildResult Rejected(ErrorList errors, string? key = null) =>
        new(ConversionStatus.Rejected, null, [.. errors.Items.OrderBy(error => error.Row ?? 0)], errors.Count, key);
}
