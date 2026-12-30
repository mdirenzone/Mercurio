"use client";

import Link from "next/link";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { FieldDialog } from "@/components/json/field-dialog";
import { Card, CsvFormatForm, errorText, Notes, StateBadge, Steps } from "@/components/json/shared";
import { ApiError, apiGet, apiSend } from "@/lib/api";
import type { CatalogLookups, SchemaDetail } from "@/lib/catalog-types";
import {
  alignRule,
  columnFromSource,
  compact,
  defaultCsv,
  describeSource,
  download,
  findCandidate,
  MAX_SAMPLE_BYTES,
  readSample,
  rowsKey,
  rulesFromSchema,
  same,
  schemaDifferences,
  schemaFromRules,
  sourceKey,
  typeNames,
  withSource,
  type SchemaRules,
} from "@/lib/json-profile";
import type { AnalyzeResult, Condition, CsvFormat, DocumentAnalysis, DraftResult, FieldRule, InboundProfile, PreviewResult, ProfileContent, ProfileDetail, ReferenceRule, RowLevel, SampleFile, ValueSource } from "@/lib/json-types";

type SchemaListItem = { id: number; description: string | null; docFormat: string | null; fields: number };
type OutputListItem = { id: number; description: string | null; fields: number };
type OutputDetail = { id: number; description: string | null; fieldRows: { position: number; name: string | null; fixedValue: string | null }[] | null };

/** Una colonna del CSV con lo stato della scelta. */
type Column = { rule: FieldRule; confirmed: boolean; reason: string | null; suggested: number[]; skipped: boolean };

const steps = ["File di esempio", "Colonne", "Righe e chiave", "Abbinamenti", "Verifica"];

const reasons: Record<string, string> = {
  known: "già usato in un altro profilo",
  name: "stesso nome",
  similar: "nome simile",
  shared: "proposto per più colonne: controlla",
};

const hasOrigin = (rule: FieldRule) => Boolean(rule.sources?.length) || rule.default != null;
const messageOf = (error: unknown) => (error instanceof ApiError || error instanceof Error ? error.message : "L'operazione non è riuscita.");
const newColumn = (rule: FieldRule, skipped = false): Column => ({ rule, confirmed: skipped || rule.default != null, reason: null, suggested: [], skipped });

/** Facoltativa e senza alcun dato somigliante nel file: si può lasciare vuota senza guardarla una per una. */
const nothingFound = (column: Column) => !column.confirmed && !hasOrigin(column.rule) && !column.rule.required && column.suggested.length === 0;

/** Una data o un numero scritti come testo non bastano: serve anche sapere come leggerli. */
function incomplete(rule: FieldRule): string | null {
  if (!rule.sources?.length) return rule.required && rule.default == null ? "Obbligatorio, manca" : null;
  if (rule.type === "date" && !rule.inputDateFormats?.length) return "Manca il formato della data";
  return null;
}

export function InboundWizard({ detail, content, initialSchema, lookups }: { detail: ProfileDetail | null; content: ProfileContent<InboundProfile> | null; initialSchema: SchemaDetail | null; lookups: CatalogLookups }) {
  const start = content?.profile;
  // Aprendo la procedura da uno schema, le colonne sono già quelle.
  const [proposed] = useState(() => (!detail && initialSchema ? rulesFromSchema(initialSchema, lookups) : null));
  // Una bozza può contenere colonne non ancora decise: quelle vuote vanno riviste. Una versione attiva è già stata confermata.
  const settled = content?.version.state !== "B";
  const [saved, setSaved] = useState(detail);
  const [draftRevision, setDraftRevision] = useState<number | null>(content?.version.state === "B" ? content.version.revision : null);
  const [step, setStep] = useState(0);
  const [name, setName] = useState(detail?.name ?? (proposed ? (initialSchema?.description ?? "") : ""));
  const [note, setNote] = useState(detail?.note ?? "");
  const [files, setFiles] = useState<SampleFile[]>([]);
  const [fileErrors, setFileErrors] = useState<Record<string, string>>({});
  const [analysis, setAnalysis] = useState<DocumentAnalysis | null>(null);
  const [schemaId, setSchemaId] = useState<number | null>(detail ? detail.schemaId : proposed?.linkable ? (initialSchema?.id ?? null) : null);
  const [schema, setSchema] = useState<SchemaDetail | null>(initialSchema);
  const [origin, setOrigin] = useState<"schema" | "output" | "file">("schema");
  const [schemas, setSchemas] = useState<SchemaListItem[]>([]);
  const [outputs, setOutputs] = useState<OutputListItem[]>([]);
  const [sourceNotes, setSourceNotes] = useState<string[]>(proposed?.notes ?? []);
  const [columns, setColumns] = useState<Column[]>(() => proposed ? proposed.rules.map((rule) => newColumn(rule, proposed.skipped.has(rule.name))) : (start?.fields ?? []).map((rule) => ({ rule, confirmed: settled || hasOrigin(rule), reason: null, suggested: [], skipped: false })));
  const [csv, setCsv] = useState<CsvFormat>(start?.csv ?? proposed?.csv ?? defaultCsv);
  const [rows, setRows] = useState<RowLevel[] | null>(start?.rows ?? null);
  const [key, setKey] = useState<ValueSource | null>(start?.key ?? null);
  const [fileName, setFileName] = useState(start?.fileName ?? "documento_[key].csv");
  const [recognition, setRecognition] = useState<Condition[]>(start?.recognition ?? []);
  const [references, setReferences] = useState<ReferenceRule[]>(start?.references ?? []);
  const [editing, setEditing] = useState<number | null>(null);
  const [filter, setFilter] = useState<"all" | "todo">("all");
  const [preview, setPreview] = useState<PreviewResult | null>(null);
  const [shownFile, setShownFile] = useState(0);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ tone: "ok" | "error"; text: string } | null>(null);
  const [dirty, setDirty] = useState(false);
  const [activated, setActivated] = useState(false);
  const picker = useRef<HTMLInputElement>(null);

  const schemaRules = useMemo<SchemaRules | null>(() => (schema ? rulesFromSchema(schema, lookups) : null), [schema, lookups]);
  const linked = schemaId !== null && schemaRules?.linkable === true;
  const differences = useMemo(() => (linked && schemaRules ? schemaDifferences(columns.map((column) => column.rule), csv, schemaRules) : []), [linked, schemaRules, columns, csv]);
  const candidates = useMemo(() => analysis?.candidates ?? [], [analysis]);
  const chosenRows = useMemo(() => rows ?? [], [rows]);
  const todo = columns.filter((column) => !column.confirmed || incomplete(column.rule));
  const unused = useMemo(() => {
    const used = new Set(columns.flatMap((column) => (column.rule.sources ?? []).map(sourceKey)));
    if (key) used.add(sourceKey(key));
    references.forEach((reference) => used.add(sourceKey(reference.value)));
    return candidates.filter((candidate) => candidate.filled > 0 && !candidate.conflict && !used.has(sourceKey(candidate.source)));
  }, [candidates, columns, key, references]);

  const profile = useMemo<InboundProfile>(
    () =>
      compact({
        name: name.trim() || "Profilo",
        rows: chosenRows,
        // Una proposta non confermata non viene salvata: riaprendo la bozza sembrerebbe una scelta fatta.
        fields: columns.map(({ rule, confirmed }) => (confirmed ? rule : { ...rule, sources: null, default: null, inputDateFormats: null, inputDecimalSeparator: null, inputThousandSeparator: null, valueMap: null })),
        csv,
        recognition: recognition.length > 0 ? recognition : null,
        references: references.length > 0 ? references : null,
        key,
        fileName: key ? fileName.trim() || null : null,
      }),
    [name, chosenRows, columns, csv, recognition, references, key, fileName],
  );

  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  const change = useCallback(<T,>(setter: (value: T) => void) => (value: T) => {
    setter(value);
    setDirty(true);
    setPreview(null);
  }, []);

  const run = useCallback(async (action: () => Promise<void>) => {
    setBusy(true);
    setMessage(null);
    try {
      await action();
    } catch (error) {
      setMessage({ tone: "error", text: messageOf(error) });
    } finally {
      setBusy(false);
    }
  }, []);

  useEffect(() => {
    void apiGet<SchemaListItem[]>("/api/schemas").then(setSchemas, () => setSchemas([]));
    void apiGet<OutputListItem[]>("/api/outputs").then(setOutputs, () => setOutputs([]));
  }, []);

  const loadSchema = useCallback(
    async (id: number, replace: boolean) => {
      const found = await apiGet<SchemaDetail>(`/api/schemas/${id}`);
      const next = rulesFromSchema(found, lookups);
      setSchema(found);
      if (!replace) return;
      setSourceNotes(next.notes);
      setSchemaId(next.linkable ? id : null);
      setColumns((current) => next.rules.map((rule) => {
        const existing = current.find((column) => column.rule.name.toUpperCase() === rule.name.toUpperCase());
        return existing ? { ...existing, rule: alignRule(rule, existing.rule), skipped: next.skipped.has(rule.name) } : newColumn(rule, next.skipped.has(rule.name));
      }));
      setCsv((current) => ({ ...current, separator: next.csv.separator, header: next.csv.header, trailingSeparator: next.csv.trailingSeparator, decimalSeparator: next.csv.decimalSeparator }));
      setName((current) => current || (found.description ?? ""));
      setDirty(true);
      setPreview(null);
    },
    [lookups],
  );

  async function analyze(next: SampleFile[], wantedRows: RowLevel[] | null, wantedColumns: Column[]) {
    const result = await apiSend<AnalyzeResult>("/api/json-profiles/assistant/documents", {
      method: "POST",
      body: JSON.stringify({ files: next.map(({ name: file, content: data }) => ({ name: file, content: data })), rows: wantedRows, fields: wantedColumns.map(({ rule }) => ({ name: rule.name, type: rule.type ?? "text" })) }),
    });
    setFileErrors(Object.fromEntries(result.files.flatMap((file) => (file.error ? [[file.name, file.error]] : []))));
    setAnalysis(result.analysis);
    const found = result.analysis;
    if (!found) return null;
    if (wantedRows) {
      setColumns(wantedColumns.map((column, index) => {
        const proposal = result.proposals[index];
        if (!proposal) return column;
        const suggested = [...(proposal.chosen === null ? [] : [proposal.chosen]), ...proposal.others];
        if (column.confirmed || hasOrigin(column.rule)) return { ...column, suggested };
        return proposal.chosen === null
          ? { ...column, suggested, reason: null }
          : { ...column, rule: withSource(column.rule, found.candidates[proposal.chosen]), suggested, reason: proposal.reason === "known" ? `${reasons.known}: ${proposal.detail}` : reasons[proposal.reason ?? ""] };
      }));
    }
    return found;
  }

  async function addFiles(list: FileList | null) {
    if (!list || list.length === 0) return;
    await run(async () => {
      const added = await Promise.all([...list].map(readSample));
      const next = [...files.filter((file) => !added.some((item) => item.name === file.name)), ...added];
      if (next.reduce((total, file) => total + file.size, 0) > MAX_SAMPLE_BYTES) throw new Error("I file di esempio superano in tutto i 5 MB: bastano pochi documenti piccoli.");
      setFiles(next);
      setPreview(null);
      await analyze(next, rows, columns);
    });
    if (picker.current) picker.current.value = "";
  }

  function removeFile(file: SampleFile) {
    const next = files.filter((item) => item !== file);
    setFiles(next);
    setPreview(null);
    if (next.length === 0) {
      setAnalysis(null);
      setFileErrors({});
      return;
    }
    void run(async () => void (await analyze(next, rows, columns)));
  }

  function chooseRows(next: RowLevel[]) {
    if (rows && rowsKey(rows) === rowsKey(next)) return;
    const placed = columns.filter((column) => column.rule.sources?.length);
    if (placed.length > 0 && rows && !window.confirm("Cambiando le righe, gli abbinamenti già fatti vanno ripetuti. Continuare?")) return;
    // I percorsi dipendono dal livello: con altre righe indicherebbero dati diversi.
    const cleared = columns.map((column) => (column.rule.sources?.length ? { ...column, confirmed: false, reason: null, rule: { ...column.rule, sources: null, inputDateFormats: null, inputDecimalSeparator: null, inputThousandSeparator: null, valueMap: null } } : column));
    setRows(next);
    setReferences([]);
    setDirty(true);
    setPreview(null);
    void run(async () => void (await analyze(files, next, cleared)));
  }

  function openMatching() {
    setStep(3);
    if (origin === "file" && columns.length === 0 && analysis) {
      const names = new Set<string>();
      setColumns(
        candidates
          .filter((candidate) => !candidate.conflict)
          .slice(0, 80)
          .map((candidate) => {
            const base = columnFromSource(candidate.source);
            let unique = base;
            for (let index = 2; names.has(unique); index++) unique = `${base.slice(0, 46)}_${index}`;
            names.add(unique);
            // "1.050,50" è un numero scritto come testo; "150" o "000123" possono essere codici e restano testo.
            const written = candidate.kind === "text" && candidate.numbers.formats.length > 0 && candidate.samples.some((sample) => /[.,]\d+$/.test(sample));
            const type = candidate.kind === "number" || written ? "number" : candidate.dates.formats.length > 0 && !/^\d+$/.test(candidate.samples[0] ?? "") ? "date" : "text";
            return { rule: withSource({ name: unique, type }, candidate), confirmed: false, reason: "dal file", suggested: [], skipped: false };
          }),
      );
      setDirty(true);
    }
  }

  function goTo(index: number) {
    setMessage(null);
    if (index === 3) {
      openMatching();
      return;
    }
    setStep(index);
    if (index === 4) void check();
  }

  async function check() {
    if (files.length === 0) return;
    await run(async () => {
      setPreview(await apiSend<PreviewResult>("/api/json-profiles/assistant/documents/preview", { method: "POST", body: JSON.stringify({ profile, files: files.map(({ name: file, content: data }) => ({ name: file, content: data })) }) }));
      setShownFile(0);
    });
  }

  async function persist(linkedSchema: number | null = schemaId): Promise<{ detail: ProfileDetail; draft: DraftResult }> {
    if (!name.trim()) throw new Error("Scrivi il nome del profilo.");
    let id = saved?.id;
    let result: DraftResult;
    if (id === undefined) {
      result = await apiSend<DraftResult>("/api/json-profiles", { method: "POST", body: JSON.stringify({ name: name.trim(), direction: 1, schemaId: linkedSchema, note: note.trim() || null, profile }) });
      id = result.id;
    } else {
      if (saved && (saved.name !== name.trim() || saved.schemaId !== linkedSchema || (saved.note ?? "") !== note.trim())) {
        await apiSend(`/api/json-profiles/${id}`, { method: "PUT", body: JSON.stringify({ name: name.trim(), schemaId: linkedSchema, note: note.trim() || null, revision: saved.revision }) });
        // Se il salvataggio della bozza fallisse, la testata avrebbe già una revisione nuova.
        setSaved(await apiGet<ProfileDetail>(`/api/json-profiles/${id}`));
      }
      result = await apiSend<DraftResult>(`/api/json-profiles/${id}/draft`, { method: "PUT", body: JSON.stringify({ profile, contractId: null, contractSchema: null, note: null, revision: draftRevision }) });
    }
    setDraftRevision(result.revision);
    const fresh = await apiGet<ProfileDetail>(`/api/json-profiles/${id}`);
    setSaved(fresh);
    setDirty(false);
    setActivated(false);
    window.history.replaceState(null, "", `/configurazione/json/profilo?id=${id}`);
    return { detail: fresh, draft: result };
  }

  const saveDraft = () =>
    run(async () => {
      const { draft } = await persist();
      const open = columns.filter((column) => !column.confirmed).length;
      setMessage({ tone: "ok", text: `Bozza salvata (versione ${draft.version}).${open > 0 ? ` ${open} colonne non sono confermate: le proposte non vengono salvate.` : ""}` });
    });

  const createSchema = () =>
    run(async () => {
      const { body, error } = schemaFromRules(name.trim() || "Schema da JSON", columns.map((column) => column.rule), csv, lookups, schema);
      if (error) throw new Error(error);
      if (!window.confirm(`Creare in Mercurio lo schema CSV «${name.trim() || "Schema da JSON"}» con ${columns.length} colonne?`)) return;
      const created = await apiSend<{ id: number }>("/api/schemas", { method: "POST", body: JSON.stringify(body) });
      setSchemaId(created.id);
      setSourceNotes([]);
      await loadSchema(created.id, false);
      await persist(created.id);
      setMessage({ tone: "ok", text: `Schema ${created.id} creato e collegato al profilo.` });
    });

  const activate = () =>
    run(async () => {
      if (!window.confirm(`Attivare il profilo «${name.trim()}»? ${saved?.versions.some((version) => version.state === "A") ? "La versione attiva verrà archiviata e resterà consultabile." : "Da quel momento è pronto per l'uso."}`)) return;
      const { detail: fresh, draft } = await persist();
      await apiSend(`/api/json-profiles/${fresh.id}/draft/activate`, { method: "POST", body: JSON.stringify({ revision: draft.revision }) });
      setSaved(await apiGet<ProfileDetail>(`/api/json-profiles/${fresh.id}`));
      setDraftRevision(null);
      setActivated(true);
      setMessage({ tone: "ok", text: `Versione ${draft.version} attiva.` });
    });

  const readable = files.length > 0 && Object.keys(fileErrors).length === 0 && analysis !== null;
  const reach = [true, readable || detail !== null, columns.length > 0 || (origin === "file" && readable), rows !== null && (columns.length > 0 || origin === "file"), rows !== null && columns.length > 0];
  const converted = preview?.files.filter((file) => file.status === "converted").length ?? 0;
  const rejected = preview?.files.filter((file) => file.status === "rejected").length ?? 0;
  const blockers = [
    ...(files.length === 0 ? ["Carica almeno un file di esempio: il profilo si attiva solo dopo averlo provato."] : []),
    ...(todo.length > 0 ? [`${todo.length} colonne sono da completare o confermare.`] : []),
    ...(!key ? ["Manca la chiave del documento (passo 3)."] : []),
    ...(preview?.problems ?? []),
    ...(rejected > 0 ? [`${rejected} file di esempio vengono scartati.`] : []),
    ...(preview && preview.problems.length === 0 && converted === 0 && rejected === 0 ? ["Nessun file di esempio corrisponde alle condizioni di riconoscimento."] : []),
  ];
  const file = preview?.files[shownFile];

  return (
    <section className="sheet json-sheet">
      <header className="sheet-head">
        <div>
          <h1>{saved ? saved.name : "Nuovo profilo JSON"}</h1>
          <p>In ricezione: dal file JSON del cliente al CSV letto dai servizi DEM.{saved ? ` Profilo ${saved.id}${draftRevision !== null ? ", bozza" : ""}.` : ""}</p>
        </div>
        <div className="excel-toolbar">
          <Link className="button button-quiet" href="/configurazione/json" onClick={(event) => { if (dirty && !window.confirm("Ci sono modifiche non salvate. Uscire comunque?")) event.preventDefault(); }}>
            Elenco profili
          </Link>
          <button type="button" className="button" disabled={busy || columns.length === 0 || rows === null || !name.trim()} onClick={() => void saveDraft()}>
            Salva bozza
          </button>
        </div>
      </header>
      <Steps steps={steps} current={step} enabled={(index) => reach[index]} onSelect={goTo} />
      {message ? (
        <p className={message.tone === "error" ? "status status-error" : "status"} role={message.tone === "error" ? "alert" : "status"}>
          {message.text}
        </p>
      ) : null}
      <div className="json-body" aria-busy={busy}>
        {step === 0 ? (
          <>
            <Card kicker="Passo 1" title="Carica uno o più file ricevuti dal cliente" hint="Più file diversi tra loro aiutano: un solo esempio può non contenere tutti i casi. I file servono solo per la configurazione e non vengono conservati.">
              <input ref={picker} type="file" accept=".json,application/json" multiple aria-label="File JSON di esempio" onChange={(event) => void addFiles(event.target.files)} />
              {files.length > 0 ? (
                <ul className="json-files">
                  {files.map((item) => (
                    <li key={item.name}>
                      <strong>{item.name}</strong>
                      {fileErrors[item.name] ? <StateBadge tone="missing">{fileErrors[item.name]}</StateBadge> : <StateBadge tone="ok">Leggibile</StateBadge>}
                      <button type="button" className="button button-quiet" onClick={() => removeFile(item)}>
                        Togli
                      </button>
                    </li>
                  ))}
                </ul>
              ) : null}
              {detail && files.length === 0 ? <p className="mapping-hint">Il profilo esiste già: si può proseguire anche senza file, ma per cambiare un abbinamento o attivarlo serve un esempio.</p> : null}
            </Card>
            <div className="json-next">
              <button type="button" className="button" disabled={!reach[1] || busy} onClick={() => goTo(1)}>
                Avanti
              </button>
            </div>
          </>
        ) : null}

        {step === 1 ? (
          <>
            <Card kicker="Passo 2" title="Quali colonne deve avere il CSV">
              <div className="json-fields">
                <label>
                  Nome del profilo
                  <input value={name} maxLength={255} onChange={(event) => change(setName)(event.target.value)} />
                </label>
                <label>
                  Note
                  <input value={note} maxLength={1000} onChange={(event) => change(setNote)(event.target.value)} />
                </label>
              </div>
              <div className="json-choice" role="radiogroup" aria-label="Da dove prendere le colonne">
                {(
                  [
                    ["schema", "Da uno schema esistente (consigliato)"],
                    ["output", "Da un output esistente"],
                    ["file", "Dai dati del file"],
                  ] as const
                ).map(([value, label]) => (
                  <label key={value}>
                    <input type="radio" name="fields-origin" checked={origin === value} onChange={() => setOrigin(value)} />
                    {label}
                  </label>
                ))}
              </div>
              {origin === "schema" ? (
                <label>
                  Schema
                  <select
                    value={schema?.id ?? ""}
                    onChange={(event) => {
                      const id = Number(event.target.value);
                      if (!id || (columns.length > 0 && !window.confirm("Le colonne verranno sostituite da quelle dello schema. Restano gli abbinamenti delle colonne con lo stesso nome."))) return;
                      void run(() => loadSchema(id, true));
                    }}
                  >
                    <option value="">Scegli</option>
                    {schemas.map((item) => (
                      <option key={item.id} value={item.id}>
                        {item.description?.trim() || `Schema ${item.id}`} ({item.docFormat}, {item.fields} campi)
                      </option>
                    ))}
                  </select>
                </label>
              ) : null}
              {origin === "output" ? (
                <label>
                  Output
                  <select
                    defaultValue=""
                    onChange={(event) => {
                      const id = Number(event.target.value);
                      if (!id) return;
                      void run(async () => {
                        const output = await apiGet<OutputDetail>(`/api/outputs/${id}`);
                        const names = (output.fieldRows ?? []).slice().sort((left, right) => left.position - right.position).filter((item) => item.name?.trim());
                        setColumns(names.map((item) => newColumn({ name: item.name!.trim(), type: "text", default: item.fixedValue || null })));
                        setSchema(null);
                        change(setSchemaId)(null);
                        setSourceNotes(["Un output contiene solo i nomi: tipo, lunghezza e obbligatorietà vanno indicati negli abbinamenti."]);
                        setName((current) => current || (output.description ?? ""));
                      });
                    }}
                  >
                    <option value="">Scegli</option>
                    {outputs.map((item) => (
                      <option key={item.id} value={item.id}>
                        {item.description?.trim() || `Output ${item.id}`} ({item.fields} colonne)
                      </option>
                    ))}
                  </select>
                </label>
              ) : null}
              {origin === "file" ? (
                <p className="mapping-hint">
                  Le colonne nascono dai dati trovati nel file: al passo 4 si rinominano e si eliminano quelle inutili.
                  {columns.length > 0 ? (
                    <button type="button" className="button button-quiet" onClick={() => { if (window.confirm("Togliere le colonne attuali e ripartire dai dati del file?")) { change(setColumns)([]); setSchema(null); setSchemaId(null); } }}>
                      Riparti dai dati del file
                    </button>
                  ) : null}
                </p>
              ) : null}
              <Notes items={sourceNotes} />
              {columns.length > 0 ? <p className="mapping-hint">{columns.length} colonne: {columns.slice(0, 8).map((column) => column.rule.name).join(", ")}{columns.length > 8 ? "…" : ""}</p> : null}
              {differences.length > 0 ? (
                <>
                  <Notes title={`Differenze con lo schema ${schemaId}`} items={differences} />
                  <button type="button" className="button button-quiet" onClick={() => void run(() => loadSchema(schemaId!, true))}>
                    Allinea il profilo allo schema
                  </button>
                </>
              ) : null}
            </Card>
            <Card title="Formato del CSV" hint="Deve essere identico a quello impostato nella console online: i servizi DEM leggono quello.">
              <CsvFormatForm csv={csv} locked={linked} onChange={change(setCsv)} />
            </Card>
            <div className="json-next">
              <button type="button" className="button" disabled={!reach[2] || busy} onClick={() => goTo(2)}>
                Avanti
              </button>
            </div>
          </>
        ) : null}

        {step === 2 ? (
          <RowsStep
            analysis={analysis}
            rows={rows}
            onRows={chooseRows}
            onAllowEmpty={(allow) => rows && change(setRows)(rows.map((row) => ({ ...row, allowEmpty: allow })))}
            keySource={key}
            onKey={change(setKey)}
            fileName={fileName}
            onFileName={change(setFileName)}
            recognition={recognition}
            onRecognition={change(setRecognition)}
            next={() => goTo(3)}
            busy={busy}
          />
        ) : null}

        {step === 3 ? (
          <>
            <Card
              kicker="Passo 4"
              title="Da dove arriva ogni colonna"
              hint={`${columns.length - todo.length} colonne su ${columns.length} sono a posto. Le proposte vanno confermate guardando i valori: il nome da solo può ingannare.`}
              actions={
                <>
                  <button type="button" className="button button-quiet" aria-pressed={filter === "todo"} onClick={() => setFilter(filter === "all" ? "todo" : "all")}>
                    {filter === "all" ? `Solo da completare (${todo.length})` : "Mostra tutte"}
                  </button>
                  <button
                    type="button"
                    className="button button-quiet"
                    disabled={!columns.some(nothingFound)}
                    onClick={() => change(setColumns)(columns.map((column) => (nothingFound(column) ? { ...column, confirmed: true } : column)))}
                  >
                    Lascia vuote quelle senza proposte
                  </button>
                  {origin === "file" || !linked ? (
                    <button type="button" className="button button-quiet" onClick={() => { change(setColumns)([...columns, newColumn({ name: `COLONNA_${columns.length + 1}`, type: "text" })]); setEditing(columns.length); }}>
                      Aggiungi colonna
                    </button>
                  ) : null}
                </>
              }
            >
              <div className="mapping-scroll json-tall">
                <table className="mapping-table json-mapping">
                  <thead>
                    <tr>
                      <th>Colonna</th>
                      <th>Valore trovato</th>
                      <th>Dove si trova</th>
                      <th>Stato</th>
                      <th></th>
                    </tr>
                  </thead>
                  <tbody>
                    {columns.map((column, index) => {
                      if (filter === "todo" && column.confirmed && !incomplete(column.rule)) return null;
                      const { rule } = column;
                      const candidate = findCandidate(rule.sources?.[0], candidates);
                      const gap = incomplete(rule);
                      return (
                        <tr key={`${rule.name}-${index}`}>
                          <td>
                            <strong>{rule.name}</strong>
                            <small>
                              {typeNames[rule.type ?? "text"]}
                              {rule.maxLength ? `, max ${rule.maxLength}` : ""}
                              {rule.required ? ", obbligatorio" : ""}
                            </small>
                          </td>
                          <td className="json-sample">{candidate ? candidate.samples.slice(0, 2).join(" · ") : rule.sources?.length ? "—" : (rule.default ?? "—")}</td>
                          <td className="json-place">
                            {rule.sources?.length ? describeSource(rule.sources[0], chosenRows) : rule.default != null ? "Valore fisso" : column.skipped ? "Vuota: lo schema la salta" : "Vuota"}
                            {(rule.sources?.length ?? 0) > 1 ? <small>con {rule.sources!.length - 1} di riserva</small> : null}
                            {!column.confirmed && column.reason ? <small>{column.reason}</small> : null}
                          </td>
                          <td>
                            {gap ? <StateBadge tone="missing">{gap}</StateBadge> : column.confirmed ? <StateBadge tone="ok">Confermata</StateBadge> : hasOrigin(rule) ? <StateBadge tone="todo">Da confermare</StateBadge> : <StateBadge tone="todo">{column.suggested.length > 0 ? "Da scegliere" : "Senza proposte"}</StateBadge>}
                          </td>
                          <td className="json-pick-actions">
                            {!column.confirmed && !gap ? (
                              <button type="button" className="button button-quiet" aria-label={hasOrigin(rule) ? `Conferma ${rule.name}` : `Lascia vuota ${rule.name}`} onClick={() => change(setColumns)(columns.map((item, position) => (position === index ? { ...item, confirmed: true } : item)))}>
                                {hasOrigin(rule) ? "Conferma" : "Lascia vuota"}
                              </button>
                            ) : null}
                            <button type="button" className="button button-quiet" aria-label={`Modifica ${rule.name}`} onClick={() => setEditing(index)}>
                              {hasOrigin(rule) || column.confirmed ? "Modifica" : "Scegli"}
                            </button>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </Card>
            <ReferencesCard references={references} columns={columns.map((column) => column.rule)} candidates={candidates} rows={chosenRows} onChange={change(setReferences)} />
            <div className="json-next">
              <button type="button" className="button" disabled={busy || columns.length === 0} onClick={() => goTo(4)}>
                Avanti
              </button>
            </div>
          </>
        ) : null}

        {step === 4 ? (
          <>
            <Card
              kicker="Passo 5"
              title="Risultato con i file di esempio"
              hint="È lo stesso motore che lavorerà in produzione."
              actions={
                file?.csv ? (
                  <button type="button" className="button button-quiet" onClick={() => download(file.fileName ?? "campione.csv", file.csv!)}>
                    Scarica il CSV campione
                  </button>
                ) : null
              }
            >
              {files.length > 0 && preview ? (
                <div className="json-choice" role="group" aria-label="File">
                  {preview.files.map((item, index) => (
                    <button key={files[index]?.name ?? index} type="button" className="button button-quiet" aria-pressed={index === shownFile} onClick={() => setShownFile(index)}>
                      {files[index]?.name}: {item.status === "converted" ? `${item.rowCount} righe` : item.status === "rejected" ? "scartato" : "non riconosciuto"}
                    </button>
                  ))}
                </div>
              ) : null}
              {file ? (
                <>
                  {file.status === "converted" ? <p className="mapping-hint">File: <strong>{file.fileName ?? "senza nome"}</strong>, chiave {file.key ?? "assente"}.</p> : null}
                  {file.status === "notRecognized" ? <Notes items={["Il file non rispetta le condizioni di riconoscimento: con questo profilo verrebbe ignorato."]} /> : null}
                  <Notes tone="error" title={file.errorCount > file.errors.length ? `${file.errorCount} errori, ecco i primi ${file.errors.length}` : file.errorCount > 0 ? "Il documento verrebbe scartato" : undefined} items={file.errors.map(errorText)} />
                  {file.rows.length > 0 && preview ? (
                    <div className="mapping-scroll">
                      <table className="mapping-table json-real-names">
                        <thead>
                          <tr>
                            {preview.columns.map((column) => (
                              <th key={column}>{column}</th>
                            ))}
                          </tr>
                        </thead>
                        <tbody>
                          {file.rows.map((row, index) => (
                            <tr key={index}>
                              {row.map((cell, position) => (
                                <td key={position}>{cell}</td>
                              ))}
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  ) : null}
                </>
              ) : null}
            </Card>
            {unused.length > 0 && files.length > 0 ? (
              <details className="mapping-card">
                <summary>Dati presenti nel file ma non usati ({unused.length})</summary>
                <ul className="json-unused">
                  {unused.slice(0, 200).map((candidate) => (
                    <li key={sourceKey(candidate.source)}>
                      {describeSource(candidate.source, chosenRows)} <span className="json-sample">{candidate.samples.slice(0, 2).join(" · ")}</span>
                    </li>
                  ))}
                </ul>
              </details>
            ) : null}
            {schemaId === null ? (
              <Card title="Schema CSV" hint="Il profilo non è collegato a uno schema. Crearlo in Mercurio serve a usarlo nei flussi e a ricavare il riepilogo per la console online.">
                <button type="button" className="button button-quiet" disabled={busy || todo.length > 0 || preview?.problems.length !== 0} onClick={() => void createSchema()}>
                  Crea lo schema CSV in Mercurio
                </button>
              </Card>
            ) : null}
            <Notes title="Differenze con lo schema collegato" items={differences} />
            {!activated ? <Notes title="Prima di attivare" items={blockers} /> : null}
            <div className="json-next">
              <button type="button" className="button" disabled={busy || activated || blockers.length > 0 || preview === null} onClick={() => void activate()}>
                Attiva il profilo
              </button>
              {saved ? (
                <Link className="button button-quiet" href={`/configurazione/json/riepilogo?id=${saved.id}`}>
                  Da riportare nella console online
                </Link>
              ) : null}
            </div>
          </>
        ) : null}
      </div>

      {editing !== null && columns[editing] ? (
        <FieldDialog
          key={editing}
          rule={columns[editing].rule}
          suggested={columns[editing].suggested.map((index) => candidates[index]).filter(Boolean)}
          candidates={candidates}
          rows={chosenRows}
          locked={linked || schema !== null}
          mustHave={schemaRules?.rules.some((rule) => rule.required && same(rule.name, columns[editing].rule.name)) ?? false}
          onSave={(rule) => {
            change(setColumns)(columns.map((column, index) => (index === editing ? { ...column, rule, confirmed: true, reason: null } : column)));
            setEditing(null);
          }}
          onRemove={linked || schema !== null ? undefined : () => { change(setColumns)(columns.filter((_, index) => index !== editing)); setEditing(null); }}
          onClose={() => setEditing(null)}
        />
      ) : null}
    </section>
  );
}

function RowsStep({
  analysis,
  rows,
  onRows,
  onAllowEmpty,
  keySource,
  onKey,
  fileName,
  onFileName,
  recognition,
  onRecognition,
  next,
  busy,
}: {
  analysis: DocumentAnalysis | null;
  rows: RowLevel[] | null;
  onRows: (rows: RowLevel[]) => void;
  onAllowEmpty: (allow: boolean) => void;
  keySource: ValueSource | null;
  onKey: (source: ValueSource | null) => void;
  fileName: string;
  onFileName: (name: string) => void;
  recognition: Condition[];
  onRecognition: (conditions: Condition[]) => void;
  next: () => void;
  busy: boolean;
}) {
  const [more, setMore] = useState(false);
  const keys = (analysis?.keys ?? []).filter((candidate) => !candidate.conflict && candidate.filled === candidate.rows);
  const plain = keys.filter((candidate) => !candidate.source.lookups?.length);
  const structures = analysis?.structures ?? [];
  const main = structures.filter((item) => item.kind === "list" || item.kind === "document" || item.suggested);
  const chosenKey = findCandidate(keySource ?? undefined, keys);
  const repeated = chosenKey !== undefined && chosenKey.rows > 1 && chosenKey.distinct < chosenKey.rows;
  return (
    <>
      <Card kicker="Passo 3" title="Crea una riga del CSV per ogni…" hint="Ogni voce indica quante righe nascono dai file caricati.">
        {analysis ? (
          <div className="json-rows" role="radiogroup" aria-label="Righe del CSV">
            {(more ? structures : main).map((item) => (
              <label key={rowsKey(item.rows)}>
                <input type="radio" name="rows" disabled={busy} checked={rows !== null && rowsKey(rows) === rowsKey(item.rows)} onChange={() => onRows(item.rows)} />
                <span>
                  {item.kind === "document" ? "documento: una sola riga per file" : item.path.length > 0 ? item.path.join(" › ") : "elemento dell'elenco principale"}
                  <small>
                    {item.counts.join(", ")} {item.counts.length === 1 && item.counts[0] === 1 ? "riga" : "righe"}
                    {item.suggested ? " · più probabile" : ""}
                    {item.kind === "single" ? " · qui è un elemento singolo, in altri file potrebbero essere di più" : ""}
                    {item.kind === "attributes" ? " · sembra un elenco di attributi" : ""}
                  </small>
                </span>
              </label>
            ))}
            {structures.length > main.length ? (
              <button type="button" className="button button-quiet" onClick={() => setMore(!more)}>
                {more ? "Mostra solo le più comuni" : `Mostra altre ${structures.length - main.length} possibilità`}
              </button>
            ) : null}
          </div>
        ) : (
          <p className="mapping-hint">Senza un file di esempio le righe non si possono cambiare. Ora: {rows?.map((row) => row.list || "elenco principale").join(" › ") || "una riga per documento"}.</p>
        )}
        {rows && rows.length > 0 ? (
          <label className="json-inline">
            <input type="checkbox" checked={rows.some((row) => row.allowEmpty)} onChange={(event) => onAllowEmpty(event.target.checked)} />
            Accetta anche elementi senza righe{analysis && analysis.emptyLists > 0 ? ` (nei file ce ne sono ${analysis.emptyLists})` : ""}
          </label>
        ) : null}
        {analysis && analysis.emptyLists > 0 && rows && !rows.some((row) => row.allowEmpty) ? <Notes items={["Nei file di esempio ci sono elenchi vuoti: con questa scelta quei documenti vengono fermati."]} /> : null}
      </Card>
      <Card title="Chiave del documento" hint="Riconosce un documento ricevuto due volte e dà un nome diverso a ogni file. Deve essere sempre presente e cambiare da un documento all'altro.">
        <div className="json-fields">
          <label>
            Dato da usare
            <select value={keySource ? sourceKey(keySource) : ""} onChange={(event) => onKey(keys.find((candidate) => sourceKey(candidate.source) === event.target.value)?.source ?? null)}>
              <option value="">Scegli</option>
              {keySource && !chosenKey ? <option value={sourceKey(keySource)}>{describeSource(keySource, [])}</option> : null}
              {keys.map((candidate) => (
                <option key={sourceKey(candidate.source)} value={sourceKey(candidate.source)}>
                  {describeSource(candidate.source, [])}: {candidate.samples.slice(0, 2).join(", ")}
                </option>
              ))}
            </select>
          </label>
          <label>
            Nome del file CSV
            <input value={fileName} onChange={(event) => onFileName(event.target.value)} />
          </label>
        </div>
        <p className="mapping-hint">[key] viene sostituito dalla chiave. Il nome deve rientrare nella maschera del flusso, per esempio bolla_*.csv.</p>
        {repeated ? <Notes items={["La chiave è uguale in più file di esempio: il secondo verrebbe scambiato per un doppione."]} /> : null}
      </Card>
      <Card title="Quali file usano questo profilo" hint="Facoltativo. Serve se dallo stesso collegamento arrivano documenti di tipo diverso.">
        {recognition.map((condition, index) => (
          <div key={index} className="json-map-row">
            <select
              aria-label="Dato da controllare"
              value={condition.path}
              onChange={(event) => {
                const found = plain.find((candidate) => candidate.source.path === event.target.value);
                onRecognition(recognition.map((item, position) => (position === index ? { path: event.target.value, constant: found?.samples[0] ?? "" } : item)));
              }}
            >
              {plain.some((candidate) => candidate.source.path === condition.path) ? null : <option value={condition.path}>{condition.path || "Scegli"}</option>}
              {plain.map((candidate) => (
                <option key={candidate.source.path} value={candidate.source.path}>
                  {describeSource(candidate.source, [])}
                </option>
              ))}
            </select>
            <span>è</span>
            <input aria-label="Valore atteso" value={condition.constant ?? ""} onChange={(event) => onRecognition(recognition.map((item, position) => (position === index ? { ...item, constant: event.target.value } : item)))} />
            <button type="button" className="button button-quiet" onClick={() => onRecognition(recognition.filter((_, position) => position !== index))}>
              Togli
            </button>
          </div>
        ))}
        <button type="button" className="button button-quiet" disabled={plain.length === 0} onClick={() => onRecognition([...recognition, { path: plain[0].source.path, constant: plain[0].samples[0] ?? "" }])}>
          Aggiungi una condizione
        </button>
      </Card>
      <div className="json-next">
        <button type="button" className="button" disabled={rows === null || busy} onClick={next}>
          Avanti
        </button>
      </div>
    </>
  );
}

function ReferencesCard({ references, columns, candidates, rows, onChange }: { references: ReferenceRule[]; columns: FieldRule[]; candidates: { source: ValueSource; samples: string[]; conflict: string | null }[]; rows: RowLevel[]; onChange: (references: ReferenceRule[]) => void }) {
  const usable = candidates.filter((candidate) => !candidate.conflict);
  const set = (index: number, patch: Partial<ReferenceRule>) => onChange(references.map((item, position) => (position === index ? { ...item, ...patch } : item)));
  return (
    <details className="mapping-card" open={references.length > 0}>
      <summary>Dati da conservare per i messaggi di risposta ({references.length})</summary>
      <p className="mapping-hint">Facoltativo. Per esempio l&apos;identificativo assegnato dal cliente, da rimandare quando si risponde. Si ritrova tramite una o più colonne del CSV.</p>
      {references.map((reference, index) => (
        <div key={index} className="json-reference">
          <label>
            Nome
            <input value={reference.name} onChange={(event) => set(index, { name: event.target.value })} />
          </label>
          <label>
            Dato da conservare
            <select value={sourceKey(reference.value)} onChange={(event) => { const found = usable.find((candidate) => sourceKey(candidate.source) === event.target.value); if (found) set(index, { value: found.source }); }}>
              {usable.some((candidate) => sourceKey(candidate.source) === sourceKey(reference.value)) ? null : <option value={sourceKey(reference.value)}>{describeSource(reference.value, rows)}</option>}
              {usable.map((candidate) => (
                <option key={sourceKey(candidate.source)} value={sourceKey(candidate.source)}>
                  {describeSource(candidate.source, rows)}: {candidate.samples[0]}
                </option>
              ))}
            </select>
          </label>
          <label>
            Colonne che lo identificano
            <select multiple size={4} value={reference.keys} onChange={(event) => set(index, { keys: [...event.target.selectedOptions].map((option) => option.value) })}>
              {columns.map((column) => (
                <option key={column.name} value={column.name}>
                  {column.name}
                </option>
              ))}
            </select>
          </label>
          <button type="button" className="button button-quiet" onClick={() => onChange(references.filter((_, position) => position !== index))}>
            Togli
          </button>
        </div>
      ))}
      <button type="button" className="button button-quiet" disabled={usable.length === 0} onClick={() => onChange([...references, { name: "", keys: [], value: usable[0].source }])}>
        Aggiungi un dato
      </button>
    </details>
  );
}

