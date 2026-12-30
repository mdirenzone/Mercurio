namespace Dem.Json;

/// <summary>
/// Istruzioni per trasformare i JSON di un tipo di documento in righe piatte.
/// Tutto ciò che distingue un cliente da un altro sta qui: il motore non contiene eccezioni.
/// I percorsi sono JSON Pointer (RFC 6901), per esempio <c>/item/skuDetails</c>; vuoto indica l'elemento stesso.
/// </summary>
/// <param name="Rows">
/// Elenchi che generano le righe, dal più esterno al più interno. Ogni percorso è relativo al livello precedente.
/// Senza elenchi il documento produce una sola riga.
/// </param>
/// <param name="Recognition">Condizioni che il documento deve soddisfare per essere trattato con questo profilo.</param>
/// <param name="References">Dati da conservare perché serviranno nei documenti di risposta.</param>
/// <param name="Key">Chiave del documento, letta dal livello 0: serve a riconoscere i doppioni e a dare un nome al file.</param>
/// <param name="FileName">Nome del CSV, per esempio <c>bolla_[key].csv</c>.</param>
public sealed record JsonProfile(
    string Name,
    IReadOnlyList<RowLevel> Rows,
    IReadOnlyList<FieldRule> Fields,
    CsvFormat Csv,
    IReadOnlyList<Condition>? Recognition = null,
    IReadOnlyList<ReferenceRule>? References = null,
    ValueSource? Key = null,
    string? FileName = null);

/// <param name="AllowEmpty">
/// Se è falso, un elenco assente o vuoto ferma il documento: altrimenti l'elemento sparirebbe senza avviso.
/// </param>
public sealed record RowLevel(string List, bool AllowEmpty = false);

public enum FieldType
{
    Text,
    Number,
    Date
}

/// <param name="Sources">Sorgenti in ordine di preferenza: vale la prima che contiene un valore.</param>
/// <param name="Default">
/// Valore usato quando nessuna sorgente è valorizzata. Senza sorgenti equivale a un valore fisso.
/// Numeri con il punto decimale e date nella forma aaaa-MM-gg.
/// </param>
/// <param name="Decimals">Decimali da scrivere. Un valore più preciso è un errore: il motore non arrotonda.</param>
/// <param name="ValueMap">Traduzione dei valori, per esempio true in S. Un valore non previsto è un errore.</param>
public sealed record FieldRule(
    string Name,
    IReadOnlyList<ValueSource>? Sources = null,
    FieldType Type = FieldType.Text,
    bool Required = false,
    string? Default = null,
    int? MaxLength = null,
    int? Decimals = null,
    string? InputDecimalSeparator = null,
    string? InputThousandSeparator = null,
    IReadOnlyList<string>? InputDateFormats = null,
    string? OutputDateFormat = null,
    IReadOnlyDictionary<string, string>? ValueMap = null);

/// <summary>Punto del documento da cui leggere un valore.</summary>
/// <param name="Level">Da dove parte il percorso: 0 è il documento, 1 il primo elenco di righe, e così via.</param>
/// <param name="Path">Percorso del valore, relativo al livello oppure all'elemento trovato dall'ultima ricerca.</param>
/// <param name="Lookups">
/// Ricerche in altri elenchi, applicate in sequenza. Coprono attributi codice/valore, collegamenti tra elenchi
/// e scelte condizionate; concatenate, raggiungono anche un attributo dentro un elemento collegato.
/// </param>
public sealed record ValueSource(int Level, string Path, IReadOnlyList<Lookup>? Lookups = null);

/// <param name="List">Elenco in cui cercare, relativo al livello della sorgente o all'elemento della ricerca precedente.</param>
public sealed record Lookup(string List, IReadOnlyList<Condition> Where);

/// <summary>Confronto con un valore costante oppure con un altro punto del documento: uno solo dei due.</summary>
public sealed record Condition(string Path, string? Constant = null, ValueRef? Other = null, bool IgnoreCase = false);

public sealed record ValueRef(int Level, string Path);

public enum CsvQuoting
{
    /// <summary>Mai virgolette: un testo con il separatore o le virgolette è un errore.</summary>
    Never,
    WhenNeeded,
    Always
}

public enum CsvEncoding
{
    Utf8,
    Utf8Bom,
    Windows1252
}

public enum CsvNewLine
{
    CrLf,
    Lf
}

/// <summary>
/// Formato esatto del CSV atteso da chi lo leggerà. È esplicito perché lo schema del destinatario
/// può stare in un catalogo che il convertitore non vede.
/// </summary>
/// <param name="TrailingSeparator">Aggiunge il separatore anche dopo l'ultima colonna.</param>
/// <param name="UnsafeTextReplacement">
/// Testo che sostituisce i caratteri non scrivibili (separatore senza virgolette, a capo, caratteri di controllo).
/// Se manca, quei caratteri sono un errore.
/// </param>
public sealed record CsvFormat(
    string Separator = ";",
    bool Header = true,
    CsvQuoting Quoting = CsvQuoting.Never,
    CsvEncoding Encoding = CsvEncoding.Utf8,
    CsvNewLine NewLine = CsvNewLine.CrLf,
    string DecimalSeparator = ",",
    string DateFormat = "yyyy-MM-dd",
    bool TrailingSeparator = false,
    string? UnsafeTextReplacement = null);
