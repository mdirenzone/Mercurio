namespace Dem.Json;

/// <param name="Rows">Righe come saranno scritte nel CSV. Una cella non scrivibile resta vuota e ha il suo errore.</param>
public sealed record InboundPreviewFile(
    string Status,
    string? Key,
    string? FileName,
    int RowCount,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    IReadOnlyList<ConversionError> Errors,
    int ErrorCount,
    byte[]? Csv);

/// <summary>Converte i file di esempio con il motore vero: ciò che si vede qui è ciò che succederà in produzione.</summary>
public static class InboundPreview
{
    private const int MaxRows = 200;

    /// <exception cref="InvalidProfileException">Il profilo contiene errori.</exception>
    public static IReadOnlyList<InboundPreviewFile> Run(JsonProfile profile, IReadOnlyList<ReadOnlyMemory<byte>> files)
    {
        var converter = new JsonToCsvConverter(profile);
        return [.. files.Select(file =>
        {
            var result = converter.Convert(file);
            var rows = result.Table?.Rows ?? [];
            return new InboundPreviewFile(
                result.Status switch { ConversionStatus.Converted => "converted", ConversionStatus.NotRecognized => "notRecognized", _ => "rejected" },
                result.Key,
                result.FileName,
                rows.Count,
                [.. rows.Take(MaxRows).Select(row => (IReadOnlyList<string>)[.. row.Values.Select((value, index) => CsvWriter.TextOf(value, profile.Fields[index], profile.Csv) ?? "")])],
                result.Errors,
                result.ErrorCount,
                result.Csv);
        })];
    }
}
