import type { CatalogLookups, SchemaDetail, SchemaField } from "@/lib/catalog-types";
import type { Condition, CsvFormat, FieldRule, FieldType, OutputNode, RowLevel, SampleFile, SourceCandidate, ValueSource } from "@/lib/json-types";

export const CSV_FORMAT_ID = 1;
export const MAX_SAMPLE_BYTES = 5 * 1024 * 1024;

export const defaultCsv: CsvFormat = {
  separator: ";",
  header: true,
  quoting: "never",
  encoding: "utf8",
  newLine: "crLf",
  decimalSeparator: ",",
  dateFormat: "dd/MM/yyyy",
  trailingSeparator: false,
};

export const separatorNames: Record<string, string> = { ";": "Punto e virgola ;", ",": "Virgola ,", "|": "Barra verticale |", "\t": "Tabulazione", ".": "Punto ." };
export const quotingNames: Record<CsvFormat["quoting"], string> = { never: "Mai", whenNeeded: "Solo se servono", always: "Sempre" };
export const encodingNames: Record<CsvFormat["encoding"], string> = { utf8: "UTF-8", utf8Bom: "UTF-8 con BOM", windows1252: "Windows-1252" };
export const newLineNames: Record<CsvFormat["newLine"], string> = { crLf: "Windows (CR LF)", lf: "Unix (LF)" };
export const typeNames: Record<FieldType, string> = { text: "Testo", number: "Numero", date: "Data" };

/** Toglie i valori assenti: il server rifiuta le proprietà che non conosce, ma non quelle mancanti. */
export function compact<T>(value: T): T {
  if (Array.isArray(value)) return value.map(compact) as T;
  if (value && typeof value === "object") {
    return Object.fromEntries(Object.entries(value).filter(([, item]) => item !== null && item !== undefined).map(([key, item]) => [key, compact(item)])) as T;
  }
  return value;
}

export async function readSample(file: File): Promise<SampleFile> {
  const bytes = new Uint8Array(await file.arrayBuffer());
  let binary = "";
  for (let start = 0; start < bytes.length; start += 32768) binary += String.fromCharCode(...bytes.subarray(start, start + 32768));
  return { name: file.name, content: btoa(binary), size: bytes.length };
}

export function sampleText(sample: SampleFile, encoding: CsvFormat["encoding"] = "utf8"): string {
  const bytes = Uint8Array.from(atob(sample.content), (character) => character.charCodeAt(0));
  return new TextDecoder(encoding === "windows1252" ? "windows-1252" : "utf-8").decode(bytes);
}

export function download(name: string, base64: string, type = "text/csv") {
  const bytes = Uint8Array.from(atob(base64), (character) => character.charCodeAt(0));
  const url = URL.createObjectURL(new Blob([bytes], { type }));
  const link = document.createElement("a");
  link.href = url;
  link.download = name;
  link.click();
  URL.revokeObjectURL(url);
}

const segments = (path: string) => (path === "" ? [] : path.slice(1).split("/").map((part) => part.replaceAll("~1", "/").replaceAll("~0", "~")));
const last = (path: string) => segments(path).at(-1) ?? "";

export function levelName(level: number, rows: RowLevel[]): string {
  if (level === 0) return "Testata";
  return last(rows[level - 1]?.list ?? "") || "Elemento";
}

function describeCondition(condition: Condition): string {
  if (condition.constant != null) return `"${condition.constant}"`;
  const other = last(condition.other?.path ?? "");
  return other === last(condition.path) ? `con lo stesso ${other}` : `dove ${last(condition.path)} è ${other}`;
}

/** Percorso leggibile, per esempio: Testata › skuCatalog con lo stesso skuCode › product › color. */
export function describeSource(source: ValueSource, rows: RowLevel[]): string {
  const parts = [levelName(source.level, rows)];
  for (const lookup of source.lookups ?? []) {
    parts.push([...segments(lookup.list)].join(" › ") + (lookup.where.length > 0 ? ` ${lookup.where.map(describeCondition).join(" e ")}` : ""));
  }
  parts.push(...segments(source.path).map((part) => (/^\d+$/.test(part) ? `elemento ${Number(part) + 1}` : part)));
  return parts.filter(Boolean).join(" › ");
}

export function sourceKey(source: ValueSource): string {
  return JSON.stringify([source.level, source.path, (source.lookups ?? []).map((lookup) => [lookup.list, lookup.where.map((item) => [item.path, item.constant ?? null, item.other?.level ?? null, item.other?.path ?? null])])]);
}

export function rowsKey(rows: RowLevel[]): string {
  return JSON.stringify(rows.map((row) => row.list));
}

export function findCandidate(source: ValueSource | undefined, candidates: SourceCandidate[]): SourceCandidate | undefined {
  if (!source) return undefined;
  const key = sourceKey(source);
  return candidates.find((candidate) => sourceKey(candidate.source) === key);
}

/** Adatta la regola al dato scelto: i formati si impostano da soli solo quando gli esempi non lasciano dubbi. */
export function withSource(rule: FieldRule, candidate: SourceCandidate): FieldRule {
  const next: FieldRule = { ...rule, sources: [candidate.source], inputDateFormats: null, inputDecimalSeparator: null, inputThousandSeparator: null, valueMap: null };
  if (rule.type === "date" && candidate.dates.formats.length > 0 && !candidate.dates.ambiguous) next.inputDateFormats = [candidate.dates.formats[0]];
  if (rule.type === "number" && candidate.kind !== "number" && candidate.numbers.formats.length > 0 && !candidate.numbers.ambiguous) {
    next.inputDecimalSeparator = candidate.numbers.formats[0].decimalSeparator;
    next.inputThousandSeparator = candidate.numbers.formats[0].thousandSeparator;
  }
  return next;
}

export type SchemaRules = { rules: FieldRule[]; csv: CsvFormat; linkable: boolean; notes: string[]; skipped: Set<string> };

/** Nome della colonna nel file: per lo schema è il "Nome sorgente". */
export const columnName = (field: SchemaField) => (field.sourceName?.trim() || field.name?.trim() || "").toString();

function decimalsOf(field: SchemaField): number | null {
  const factor = field.factor;
  if (factor && factor > 0 && factor < 1) {
    const places = Math.round(-Math.log10(factor));
    if (Math.abs(10 ** -places - factor) < 1e-12) return places;
  }
  // "Decimali" nello schema vale per l'invio e in ricezione è quasi sempre 0: non può vietare i decimali.
  return field.decimals && field.decimals > 0 ? field.decimals : null;
}

/** Ricava dallo schema ciò che l'operatore non deve reimpostare: nomi, tipi, obbligatorietà, lunghezze e formati. */
export function rulesFromSchema(schema: SchemaDetail, lookups: CatalogLookups): SchemaRules {
  const fields = [...(schema.fieldRows ?? [])].sort((left, right) => left.position - right.position);
  const separator = lookups.separators.find((item) => item.id === schema.separatorId)?.label;
  const linkable = schema.docFormatId === CSV_FORMAT_ID;
  const decimalSeparators = new Set(fields.filter((field) => field.typeId === 1 && field.decimalSeparatorId).map((field) => lookups.fieldSeparators.find((item) => item.id === field.decimalSeparatorId)?.label));
  const notes: string[] = [];
  if (!linkable) notes.push(`Lo schema è in formato "${schema.docFormat ?? "non indicato"}": se ne usano i campi, ma per il JSON serve uno schema CSV. Si può creare all'ultimo passo.`);
  if (decimalSeparators.size > 1) notes.push("I campi numerici dello schema usano separatori dei decimali diversi: nel CSV ce n'è uno solo.");
  if (linkable && fields.some((field) => field.factor && field.factor !== 1)) notes.push("Alcuni campi dello schema hanno un fattore. Nel CSV i numeri sono già scritti con i decimali: nello schema il fattore va tolto, altrimenti il valore verrebbe moltiplicato.");
  const decimal = [...decimalSeparators][0];
  return {
    rules: fields.map((field) => {
      const type: FieldType = field.typeId === 1 ? "number" : field.typeId === 3 ? "date" : "text";
      return {
        name: columnName(field),
        type,
        required: field.required,
        default: field.fixedValue || null,
        maxLength: type === "date" ? null : field.length || null,
        decimals: type === "number" ? decimalsOf(field) : null,
        outputDateFormat: type === "date" ? (lookups.dateFormats.find((item) => item.id === field.dateFormatId)?.pattern ?? null) : null,
      };
    }),
    csv: {
      ...defaultCsv,
      separator: linkable && separator ? separator : defaultCsv.separator,
      header: linkable ? schema.hasHeader : defaultCsv.header,
      trailingSeparator: linkable && schema.csvTerminator,
      decimalSeparator: decimal === "." || decimal === "," ? decimal : defaultCsv.decimalSeparator,
    },
    linkable,
    notes,
    skipped: new Set(fields.filter((field) => field.skip).map(columnName)),
  };
}

export const same = (left: string, right: string) => left.trim().toUpperCase() === right.trim().toUpperCase();

/** Differenze tra le colonne del profilo e quelle dello schema: vanno viste prima che spostino i valori. */
export function schemaDifferences(rules: FieldRule[], csv: CsvFormat, schema: SchemaRules): string[] {
  const found: string[] = [];
  const names = rules.map((rule) => rule.name);
  const wanted = schema.rules.map((rule) => rule.name);
  for (const name of wanted.filter((item) => !names.some((other) => same(item, other)))) found.push(`${name}: è nello schema, ma non nel profilo.`);
  for (const name of names.filter((item) => !wanted.some((other) => same(item, other)))) found.push(`${name}: è nel profilo, ma non nello schema.`);
  if (found.length === 0 && names.some((name, index) => !same(name, wanted[index]))) found.push("Le colonne sono le stesse, ma in un ordine diverso.");
  for (const rule of rules) {
    const other = schema.rules.find((item) => same(item.name, rule.name));
    if (!other) continue;
    if ((rule.type ?? "text") !== other.type) found.push(`${rule.name}: il profilo lo tratta come ${typeNames[rule.type ?? "text"].toLowerCase()}, lo schema come ${typeNames[other.type ?? "text"].toLowerCase()}.`);
    if (other.required && !rule.required) found.push(`${rule.name}: è obbligatorio nello schema, ma non nel profilo.`);
    if (other.maxLength && (!rule.maxLength || rule.maxLength > other.maxLength)) found.push(`${rule.name}: lo schema accetta al massimo ${other.maxLength} caratteri${rule.maxLength ? `, il profilo ${rule.maxLength}` : ", il profilo non li controlla"}.`);
    if (other.outputDateFormat && (rule.outputDateFormat ?? csv.dateFormat) !== other.outputDateFormat) found.push(`${rule.name}: la data è ${other.outputDateFormat} nello schema e ${rule.outputDateFormat ?? csv.dateFormat} nel profilo.`);
  }
  if (schema.linkable) {
    if (csv.separator !== schema.csv.separator) found.push("Il separatore è diverso.");
    if (csv.header !== schema.csv.header) found.push(schema.csv.header ? "Lo schema prevede l'intestazione, il profilo no." : "Il profilo scrive l'intestazione, lo schema non la prevede.");
    if (csv.trailingSeparator !== schema.csv.trailingSeparator) found.push(schema.csv.trailingSeparator ? "Lo schema prevede il separatore a fine riga, il profilo no." : "Il profilo scrive il separatore a fine riga, lo schema non lo prevede.");
  }
  return found;
}

/** Prende dallo schema colonne e vincoli, conservando gli abbinamenti già fatti. */
export function alignRule(schemaRule: FieldRule, current: FieldRule | undefined): FieldRule {
  if (!current) return schemaRule;
  const sameType = (current.type ?? "text") === schemaRule.type;
  return {
    ...current,
    name: schemaRule.name,
    type: schemaRule.type,
    // Il profilo può essere più severo dello schema, mai meno.
    required: schemaRule.required || current.required,
    maxLength: schemaRule.maxLength,
    decimals: schemaRule.decimals ?? (sameType ? current.decimals : null),
    outputDateFormat: schemaRule.outputDateFormat,
    ...(sameType ? {} : { inputDateFormats: null, inputDecimalSeparator: null, inputThousandSeparator: null, valueMap: null }),
  };
}

/** Corpo per creare in Mercurio lo schema CSV che corrisponde al profilo. */
export function schemaFromRules(description: string, rules: FieldRule[], csv: CsvFormat, lookups: CatalogLookups, origin: SchemaDetail | null): { body?: object; error?: string } {
  const separator = lookups.separators.find((item) => item.label === csv.separator);
  if (!separator) return { error: `Il separatore "${separatorNames[csv.separator] ?? csv.separator}" non è tra quelli di Mercurio.` };
  const decimal = lookups.fieldSeparators.find((item) => item.label === csv.decimalSeparator)?.id ?? null;
  const fields: object[] = [];
  for (const [index, rule] of rules.entries()) {
    if (rule.name.length > 50) return { error: `${rule.name}: il nome supera i 50 caratteri ammessi dagli schemi.` };
    const pattern = rule.outputDateFormat ?? csv.dateFormat;
    const date = rule.type === "date" ? lookups.dateFormats.find((item) => item.pattern === pattern) : undefined;
    if (rule.type === "date" && !date) return { error: `${rule.name}: il formato data ${pattern} non è tra quelli di Mercurio.` };
    const from = origin?.fieldRows?.find((field) => same(columnName(field), rule.name));
    fields.push({
      id: null,
      position: index + 1,
      sourceName: rule.name,
      name: from?.name?.trim() || rule.name,
      typeId: rule.type === "number" ? 1 : rule.type === "date" ? 3 : 2,
      posStart: null,
      length: rule.maxLength ?? null,
      required: rule.required ?? false,
      skip: from?.skip ?? false,
      trim: rule.type !== "date",
      isKey: from?.isKey ?? false,
      isRecordTypeIdentifier: false,
      align: null,
      minusPosition: null,
      thousandSeparatorId: null,
      decimalSeparatorId: rule.type === "number" ? decimal : null,
      decimals: rule.type === "number" ? (rule.decimals ?? 0) : null,
      factor: null,
      dateFormatId: date?.id ?? null,
      fixedValue: null,
      filler: null,
      note: from?.note ?? null,
    });
  }
  return {
    body: {
      description: description.slice(0, 255),
      docFormatId: CSV_FORMAT_ID,
      csvTerminator: csv.trailingSeparator,
      separatorId: separator.id,
      hasHeader: csv.header,
      recordTypeIdentifier: null,
      excelTemplateId: null,
      note: "Creato dalla procedura JSON",
      active: true,
      disableUsingFlows: false,
      fields,
      headerFields: [],
    },
  };
}

/** Nome proposto per una colonna nuova, ricavato dal dato scelto. */
export function columnFromSource(source: ValueSource): string {
  const code = (source.lookups ?? []).flatMap((lookup) => lookup.where).filter((condition) => condition.constant != null).at(-1)?.constant;
  const name = code ?? segments(source.path).filter((part) => !/^\d+$/.test(part)).at(-1) ?? "VALORE";
  return name.normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/([a-z0-9])([A-Z])/g, "$1_$2").replace(/[^A-Za-z0-9]+/g, "_").replace(/^_+|_+$/g, "").toUpperCase().slice(0, 50) || "VALORE";
}

export function detectSeparator(text: string): string {
  const line = text.split(/\r?\n/, 1)[0] ?? "";
  const counts = [";", "\t", "|", ","].map((separator) => ({ separator, count: line.split(separator).length - 1 }));
  const best = counts.reduce((left, right) => (right.count > left.count ? right : left));
  return best.count > 0 ? best.separator : ";";
}

/** Colonne lette da un profilo in uscita. */
export function columnsOf(node: OutputNode): string[] {
  const found = (function walk(item: OutputNode): (string | null | undefined)[] {
    if (item.kind === "object") return item.properties.flatMap((property) => walk(property.value));
    if (item.kind === "repeat") return [...item.groupBy, ...walk(item.item)];
    if (item.kind === "list") return item.items.flatMap(walk);
    return [item.column, item.sum, ...(item.reference?.keys ?? [])];
  })(node);
  return [...new Set(found.filter((name): name is string => Boolean(name)))];
}

/** Vero se un nome prodotto dal profilo rientra nella maschera del flusso, per esempio bolla_*.csv. */
export function matchesMask(fileName: string, mask: string): boolean {
  const pattern = mask.trim().replace("[key]", "*").replace(/[.+^${}()|[\]\\]/g, "\\$&").replaceAll("*", ".*").replaceAll("?", ".");
  return new RegExp(`^${pattern}$`, "i").test(fileName.replace("[key]", "ABC1"));
}
