using System.Text.Json;
using Dem.Json;

namespace Dem.Anagrafiche.JsonProfiles;

/// <summary>Un file scelto dall'operatore. Il contenuto viaggia in base64: la codifica originale fa parte del controllo.</summary>
public sealed record AssistantFile(string? Name, byte[]? Content);

/// <param name="Rows">Righe scelte; nullo per farsi proporre le più probabili.</param>
/// <param name="Fields">Campi da abbinare; nullo se servono solo i dati disponibili.</param>
public sealed record AnalyzeDocuments(IReadOnlyList<AssistantFile>? Files, IReadOnlyList<RowLevel>? Rows, IReadOnlyList<AssistantField>? Fields);

/// <param name="Type">text, number oppure date.</param>
public sealed record AssistantField(string? Name, string? Type);

/// <param name="Error">Perché il file non è utilizzabile.</param>
public sealed record AssistantFileState(string Name, string? Error);

/// <param name="Analysis">Assente se almeno un file non è leggibile.</param>
public sealed record AnalyzeDocumentsResult(IReadOnlyList<AssistantFileState> Files, DocumentAnalysis? Analysis, IReadOnlyList<FieldProposal> Proposals);

public sealed record PreviewDocuments(JsonElement? Profile, IReadOnlyList<AssistantFile>? Files);

/// <param name="Problems">Motivi per cui il profilo non è utilizzabile: in quel caso i file non vengono convertiti.</param>
public sealed record PreviewDocumentsResult(IReadOnlyList<string> Problems, IReadOnlyList<string> Columns, IReadOnlyList<InboundPreviewFile> Files);

/// <param name="Csv">CSV dello stesso documento, facoltativo.</param>
/// <param name="Columns">Colonne, in ordine, se il CSV non ha intestazione.</param>
public sealed record AnalyzeMessage(AssistantFile? Message, AssistantFile? Csv, JsonElement? Format, IReadOnlyList<string>? Columns);

public sealed record AnalyzeMessageResult(string? MessageError, string? CsvError, JsonElement? Root, IReadOnlyList<NodeHint> Hints, IReadOnlyList<CsvColumnSample> Columns, int Rows);

/// <param name="Message">Messaggio di esempio con cui confrontare il risultato, facoltativo.</param>
/// <param name="References">Valori di prova per i dati conservati dai documenti ricevuti.</param>
public sealed record PreviewMessage(JsonElement? Profile, AssistantFile? Csv, AssistantFile? Message, int? ContractId, string? ContractSchema, IReadOnlyDictionary<string, string>? References);

public sealed record PreviewMessageResult(IReadOnlyList<string> Problems, OutboundPreviewResult? Preview);
