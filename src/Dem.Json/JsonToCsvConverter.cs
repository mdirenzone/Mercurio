namespace Dem.Json;

/// <summary>
/// Converte i documenti di un profilo. Si può riusare e condividere: ogni conversione è indipendente.
/// Vale la regola "tutto o niente": con un solo errore non viene prodotto alcun CSV.
/// </summary>
public sealed class JsonToCsvConverter
{
    public const int DefaultMaxBytes = 20 * 1024 * 1024;

    private readonly JsonProfile _profile;
    private readonly CompiledProfile _compiled;
    private readonly int _maxBytes;

    /// <exception cref="InvalidProfileException">Il profilo contiene errori.</exception>
    public JsonToCsvConverter(JsonProfile profile, int maxBytes = DefaultMaxBytes)
    {
        var errors = JsonProfileValidator.Validate(profile);
        if (errors.Count > 0)
        {
            throw new InvalidProfileException(errors);
        }

        _profile = profile;
        _compiled = new CompiledProfile(profile);
        _maxBytes = maxBytes;
    }

    public ConversionResult Convert(ReadOnlyMemory<byte> content)
    {
        using var document = JsonDocumentReader.Read(content, _maxBytes, out var unreadable);
        if (document is null)
        {
            return new ConversionResult(ConversionStatus.Rejected, null, null, [new ConversionError(unreadable!)], 1);
        }

        var errors = new ErrorList();
        var extractor = new DocumentExtractor(_compiled, errors);
        if (!extractor.Recognizes(document.RootElement))
        {
            return new ConversionResult(ConversionStatus.NotRecognized, null, null, [], 0);
        }

        var key = extractor.ReadKey(document.RootElement);
        string? fileName = null;
        if (key is not null && _profile.FileName is not null)
        {
            fileName = FileNames.Build(_profile.FileName, key, out var tooLong);
            if (tooLong is not null)
            {
                errors.Add(new ConversionError(tooLong, Field: "chiave documento"));
            }
        }

        var table = new ExtractedTable(_profile.Fields, extractor.Extract(document.RootElement));
        var csv = CsvWriter.Write(table, _profile.Csv, errors);
        return errors.Count == 0
            ? new ConversionResult(ConversionStatus.Converted, csv, table, [], 0) { References = extractor.References, Key = key, FileName = fileName }
            : new ConversionResult(ConversionStatus.Rejected, null, table, [.. errors.Items.OrderBy(error => error.Row ?? 0)], errors.Count) { Key = key };
    }
}

public sealed class InvalidProfileException(IReadOnlyList<string> errors)
    : Exception("Il profilo non è valido: " + string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
