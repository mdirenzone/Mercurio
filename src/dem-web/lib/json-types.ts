/** Profili JSON: stessi nomi del server (Dem.Json e Dem.Anagrafiche/JsonProfiles). */

export type FieldType = "text" | "number" | "date";

export type Condition = { path: string; constant?: string | null; other?: { level: number; path: string } | null; ignoreCase?: boolean };
export type Lookup = { list: string; where: Condition[] };
export type ValueSource = { level: number; path: string; lookups?: Lookup[] | null };
export type RowLevel = { list: string; allowEmpty?: boolean };
export type ReferenceRule = { name: string; keys: string[]; value: ValueSource };

export type FieldRule = {
  name: string;
  sources?: ValueSource[] | null;
  type?: FieldType;
  required?: boolean;
  default?: string | null;
  maxLength?: number | null;
  decimals?: number | null;
  inputDecimalSeparator?: string | null;
  inputThousandSeparator?: string | null;
  inputDateFormats?: string[] | null;
  outputDateFormat?: string | null;
  valueMap?: Record<string, string> | null;
};

export type CsvFormat = {
  separator: string;
  header: boolean;
  quoting: "never" | "whenNeeded" | "always";
  encoding: "utf8" | "utf8Bom" | "windows1252";
  newLine: "crLf" | "lf";
  decimalSeparator: string;
  dateFormat: string;
  trailingSeparator: boolean;
  unsafeTextReplacement?: string | null;
};

export type InboundProfile = {
  name: string;
  rows: RowLevel[];
  fields: FieldRule[];
  csv: CsvFormat;
  recognition?: Condition[] | null;
  references?: ReferenceRule[] | null;
  key?: ValueSource | null;
  fileName?: string | null;
};

export type WhenEmpty = "error" | "omit" | "omitObject" | "null" | "empty";
export type OutputType = "text" | "number" | "boolean" | "date";

export type OutputNode =
  | { kind: "object"; properties: { name: string; value: OutputNode }[] }
  | { kind: "repeat"; groupBy: string[]; item: OutputNode; empty?: WhenEmpty; skipEmptyKey?: boolean }
  | { kind: "list"; items: OutputNode[]; empty?: WhenEmpty }
  | ({ kind: "value" } & OutputValue);

export type OutputValue = {
  column?: string | null;
  sum?: string | null;
  constant?: string | null;
  counter?: boolean;
  reference?: { name: string; keys: string[] } | null;
  type?: OutputType;
  empty?: WhenEmpty;
  valueMap?: Record<string, string> | null;
  inputDateFormats?: string[] | null;
  outputDateFormat?: string | null;
};

export type OutboundProfile = { name: string; csv: CsvFormat; root: OutputNode; columns?: string[] | null; keyColumn?: string | null };

export type ProfileSummary = {
  id: number;
  name: string;
  direction: 1 | 2;
  schemaId: number | null;
  schema: string | null;
  enabled: boolean;
  activeVersion: number | null;
  draftVersion: number | null;
  lastUpdate: string | null;
};

export type ProfileVersion = {
  number: number;
  state: "B" | "A" | "S";
  contractId: number | null;
  contractSchema: string | null;
  note: string | null;
  revision: number;
  createdAt: string | null;
  createdBy: string | null;
  updatedAt: string | null;
  updatedBy: string | null;
  activatedAt: string | null;
  activatedBy: string | null;
};

export type ProfileDetail = {
  id: number;
  name: string;
  direction: 1 | 2;
  schemaId: number | null;
  schema: string | null;
  note: string | null;
  enabled: boolean;
  revision: number;
  versions: ProfileVersion[];
};

export type ProfileContent<T> = { version: ProfileVersion; profile: T; problems: string[]; warnings: string[] };
export type DraftResult = { id: number; version: number; revision: number; problems: string[]; warnings: string[] };
export type FlowUse = { flowId: number; flow: string | null; active: boolean; flowData: string | null; folder: string | null; fileMask: string | null; append: boolean };
export type ContractSummary = { id: number; name: string; version: string | null; createdAt: string | null; createdBy: string | null };

export type SampleFile = { name: string; content: string; size: number };

export type NumberFormat = { decimalSeparator: string; thousandSeparator: string | null };
export type Guess<T> = { formats: T[]; ambiguous: boolean };

export type SourceCandidate = {
  source: ValueSource;
  samples: string[];
  distinct: number;
  filled: number;
  rows: number;
  kind: "text" | "number" | "boolean" | "mixed";
  dates: Guess<string>;
  numbers: Guess<NumberFormat>;
  conflict: string | null;
};

export type RowStructure = { rows: RowLevel[]; path: string[]; counts: number[]; kind: "list" | "single" | "attributes" | "document"; suggested: boolean };
export type DocumentAnalysis = { structures: RowStructure[]; rows: RowLevel[]; emptyLists: number; candidates: SourceCandidate[]; keys: SourceCandidate[] };
export type FieldProposal = { field: string; chosen: number | null; reason: "known" | "name" | "similar" | "shared" | null; detail: string | null; others: number[] };
export type AnalyzeResult = { files: { name: string; error: string | null }[]; analysis: DocumentAnalysis | null; proposals: FieldProposal[] };

export type ConversionError = { message: string; row: number | null; field: string | null; location: string | null };
export type PreviewFile = {
  status: "converted" | "notRecognized" | "rejected";
  key: string | null;
  fileName: string | null;
  rowCount: number;
  rows: string[][];
  errors: ConversionError[];
  errorCount: number;
  csv: string | null;
};
export type PreviewResult = { problems: string[]; columns: string[]; files: PreviewFile[] };

export type NodeHint = { place: string; sample: string | null; reason: string | null; columns: string[] };
export type MessageAnalysis = { messageError: string | null; csvError: string | null; root: OutputNode | null; hints: NodeHint[]; columns: { name: string; samples: string[] }[]; rows: number };
export type MessagePreview = {
  problems: string[];
  preview: { status: "converted" | "rejected"; json: string | null; key: string | null; errors: ConversionError[]; errorCount: number; differences: string[]; unusedColumns: string[] } | null;
};
