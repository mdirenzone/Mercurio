namespace Dem.Json;

public enum ConversionStatus
{
    Converted,

    /// <summary>Il documento è leggibile ma appartiene a un altro profilo: non è un errore.</summary>
    NotRecognized,

    /// <summary>Almeno un valore non è valido. Nessuna riga viene consegnata.</summary>
    Rejected
}

/// <param name="Row">Numero della riga prodotta, a partire da 1. Nullo se l'errore riguarda l'intero documento.</param>
/// <param name="Location">Punto del JSON in cui si trova l'elemento, per esempio <c>/item/skuDetails/0</c>.</param>
public sealed record ConversionError(string Message, int? Row = null, string? Field = null, string? Location = null)
{
    public override string ToString()
    {
        var place = Row is int row ? "Riga " + row : "Documento";
        return Field is null ? place + ": " + Message : place + ", " + Field + ": " + Message;
    }
}

/// <param name="ErrorCount">Errori trovati in tutto: può superare quelli elencati in <paramref name="Errors"/>.</param>
public sealed record ConversionResult(
    ConversionStatus Status,
    byte[]? Csv,
    ExtractedTable? Table,
    IReadOnlyList<ConversionError> Errors,
    int ErrorCount)
{
    /// <summary>Dati da conservare per i documenti di risposta. Vuoto se la conversione non è riuscita.</summary>
    public IReadOnlyList<ReferenceValue> References { get; init; } = [];

    /// <summary>Presente anche su un documento scartato, se è stato possibile leggerla: aiuta a ritrovarlo.</summary>
    public string? Key { get; init; }

    public string? FileName { get; init; }
}

/// <summary>Righe estratte, non ancora formattate: ogni valore è string, decimal, DateTime oppure nullo.</summary>
public sealed record ExtractedTable(IReadOnlyList<FieldRule> Fields, IReadOnlyList<ExtractedRow> Rows);

public sealed record ExtractedRow(string Location, IReadOnlyList<object?> Values);

/// <summary>Raccoglie gli errori senza riempire la memoria se un file ne contiene migliaia.</summary>
internal sealed class ErrorList
{
    public const int Limit = 200;

    private readonly List<ConversionError> _items = [];

    public int Count { get; private set; }

    public IReadOnlyList<ConversionError> Items => _items;

    public void Add(ConversionError error)
    {
        Count++;
        if (_items.Count < Limit)
        {
            _items.Add(error);
        }
    }
}
