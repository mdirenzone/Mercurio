using System.Text.Json.Serialization;

namespace Dem.Json;

/// <summary>
/// Istruzioni per ricostruire un JSON dalle righe piatte di un CSV. L'albero dei nodi ha la stessa forma
/// del documento da produrre; ogni valore dice da dove si prende e cosa fare se manca.
/// </summary>
/// <param name="Csv">Formato del CSV da leggere.</param>
/// <param name="Columns">
/// Colonne previste, in ordine. Obbligatorie se il CSV non ha intestazione; altrimenti, se indicate,
/// l'intestazione deve coincidere, così un tracciato cambiato si nota subito.
/// </param>
/// <param name="KeyColumn">Colonna con la chiave del documento, uguale su tutte le righe: serve a non inviarlo due volte.</param>
public sealed record JsonOutputProfile(string Name, CsvFormat Csv, OutputNode Root, IReadOnlyList<string>? Columns = null, string? KeyColumn = null);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ObjectNode), "object")]
[JsonDerivedType(typeof(RepeatNode), "repeat")]
[JsonDerivedType(typeof(ListNode), "list")]
[JsonDerivedType(typeof(ValueNode), "value")]
public abstract record OutputNode;

public enum WhenEmpty
{
    /// <summary>Il documento viene fermato. È la scelta predefinita: un dato mancante non deve passare inosservato.</summary>
    Error,

    /// <summary>La proprietà non viene scritta.</summary>
    Omit,

    /// <summary>Non viene scritto l'oggetto che la contiene, per esempio un attributo codice/valore senza valore.</summary>
    OmitObject,

    Null,

    /// <summary>Testo vuoto, oppure elenco vuoto.</summary>
    Empty
}

public enum OutputType
{
    Text,
    Number,
    Boolean,

    /// <summary>Data scritta come testo.</summary>
    Date
}

public sealed record ObjectNode(IReadOnlyList<OutputProperty> Properties) : OutputNode;

public sealed record OutputProperty(string Name, OutputNode Value);

/// <summary>Elenco con un elemento per ogni gruppo di righe, nell'ordine in cui i gruppi compaiono nel CSV.</summary>
/// <param name="GroupBy">Colonne che identificano un elemento. Senza colonne, ogni riga è un elemento.</param>
/// <param name="SkipEmptyKey">Se vero, le righe senza chiave non generano elementi; altrimenti sono un errore.</param>
public sealed record RepeatNode(
    IReadOnlyList<string> GroupBy,
    OutputNode Item,
    WhenEmpty Empty = WhenEmpty.Error,
    bool SkipEmptyKey = false) : OutputNode;

/// <summary>Elenco con elementi stabiliti dal profilo, per esempio gli attributi codice/valore.</summary>
public sealed record ListNode(IReadOnlyList<OutputNode> Items, WhenEmpty Empty = WhenEmpty.Error) : OutputNode;

/// <summary>Valore semplice. Va indicata una sola origine tra le prime cinque.</summary>
/// <param name="Column">Colonna del CSV. In un gruppo di più righe il valore deve essere lo stesso in tutte.</param>
/// <param name="Sum">Colonna numerica da sommare sulle righe del gruppo.</param>
/// <param name="Constant">Valore fisso: numeri con il punto decimale, date come vanno scritte nel documento.</param>
/// <param name="Counter">Posizione dell'elemento nell'elenco che lo contiene, a partire da 1.</param>
/// <param name="Reference">Valore conservato da un documento ricevuto in precedenza.</param>
/// <param name="InputDateFormats">Formati della data nel CSV; se mancano vale quello indicato nel formato del CSV.</param>
public sealed record ValueNode(
    string? Column = null,
    string? Sum = null,
    string? Constant = null,
    bool Counter = false,
    ReferenceNode? Reference = null,
    OutputType Type = OutputType.Text,
    WhenEmpty Empty = WhenEmpty.Error,
    IReadOnlyDictionary<string, string>? ValueMap = null,
    IReadOnlyList<string>? InputDateFormats = null,
    string? OutputDateFormat = null) : OutputNode;

/// <param name="Keys">Colonne del CSV che identificano il riferimento, nello stesso ordine usato per conservarlo.</param>
public sealed record ReferenceNode(string Name, IReadOnlyList<string> Keys);
