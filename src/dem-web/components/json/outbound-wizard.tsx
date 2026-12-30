"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState } from "react";
import { Card, CsvFormatForm, Dialog, errorText, Notes, StateBadge, Steps } from "@/components/json/shared";
import { ApiError, apiGet, apiSend, consoleHeaders } from "@/lib/api";
import { authStorage } from "@/lib/auth";
import type { CatalogLookups, SchemaDetail } from "@/lib/catalog-types";
import { columnsOf, compact, defaultCsv, detectSeparator, readSample, rulesFromSchema, sampleText } from "@/lib/json-profile";
import type { ContractSummary, CsvFormat, DraftResult, MessageAnalysis, MessagePreview, NodeHint, OutboundProfile, OutputNode, OutputType, OutputValue, ProfileContent, ProfileDetail, SampleFile, WhenEmpty } from "@/lib/json-types";

/** Nodo dell'albero mentre lo si modifica. */
type TreeNode = {
  id: number;
  name: string;
  kind: "object" | "repeat" | "list" | "value";
  value: OutputValue;
  groupBy: string[];
  skipEmptyKey: boolean;
  empty: WhenEmpty;
  children: TreeNode[];
  confirmed: boolean;
  sample: string | null;
  reason: string | null;
  others: string[];
};

type Origin = "column" | "sum" | "constant" | "counter" | "reference";

const steps = ["File di esempio", "Messaggio", "Verifica"];
const originNames: Record<Origin, string> = { column: "Colonna", sum: "Somma della colonna", constant: "Valore fisso", counter: "Numero progressivo", reference: "Dato di un documento ricevuto" };
const emptyNames: Record<WhenEmpty, string> = { error: "Ferma il documento", omit: "Non scriverlo", omitObject: "Togli l'elemento che lo contiene", null: "Scrivi null", empty: "Scrivi vuoto" };
const typeNames: Record<OutputType, string> = { text: "Testo", number: "Numero", boolean: "Vero/falso", date: "Data" };
const reasonNames: Record<string, string> = { column: "stessi valori nel CSV", sum: "la somma coincide", constant: "uguale ovunque: è davvero fisso?", counter: "conta gli elementi", group: "stessi valori nel CSV", rows: "un elemento per riga", attributes: "elenco di attributi" };

const messageOf = (error: unknown) => (error instanceof ApiError || error instanceof Error ? error.message : "L'operazione non è riuscita.");
const originOf = (value: OutputValue): Origin | null => (value.column ? "column" : value.sum ? "sum" : value.constant != null ? "constant" : value.counter ? "counter" : value.reference ? "reference" : null);

let nextId = 1;

function fromOutput(node: OutputNode, name: string, place: string, hints: Map<string, NodeHint> | null, confirmed: boolean): TreeNode {
  const hint = hints?.get(place);
  const base = { id: nextId++, name, value: {}, groupBy: [], skipEmptyKey: false, empty: "error" as WhenEmpty, children: [], sample: hint?.sample ?? null, reason: hint?.reason ?? null, others: hint?.columns ?? [] };
  const child = (item: OutputNode, label: string, part: string) => fromOutput(item, label, `${place}/${part}`, hints, confirmed);
  switch (node.kind) {
    case "object":
      return { ...base, kind: "object", confirmed: true, children: node.properties.map((property) => child(property.value, property.name, property.name.replaceAll("~", "~0").replaceAll("/", "~1"))) };
    case "repeat":
      return { ...base, kind: "repeat", confirmed, groupBy: node.groupBy, skipEmptyKey: node.skipEmptyKey ?? false, empty: node.empty ?? "error", children: [child(node.item, "ogni elemento", "*")] };
    case "list":
      return { ...base, kind: "list", confirmed, empty: node.empty ?? "error", children: node.items.map((item, index) => child(item, `elemento ${index + 1}`, String(index))) };
    default: {
      const { kind: _kind, ...value } = node;
      void _kind;
      return { ...base, kind: "value", confirmed: confirmed && originOf(value) !== null, value, empty: value.empty ?? "error" };
    }
  }
}

/** Un valore non confermato si salva senza origine: la bozza resta incompleta e non si può attivare per sbaglio. */
function toOutput(node: TreeNode, draft: boolean): OutputNode {
  switch (node.kind) {
    case "object":
      return { kind: "object", properties: node.children.map((child) => ({ name: child.name, value: toOutput(child, draft) })) };
    case "repeat":
      return { kind: "repeat", groupBy: node.groupBy, item: toOutput(node.children[0], draft), empty: node.empty, skipEmptyKey: node.skipEmptyKey };
    case "list":
      return { kind: "list", items: node.children.map((child) => toOutput(child, draft)), empty: node.empty };
    default:
      return draft && !node.confirmed ? { kind: "value", type: node.value.type, empty: node.empty } : { kind: "value", ...node.value, empty: node.empty };
  }
}

const mapTree = (node: TreeNode, change: (node: TreeNode) => TreeNode | null): TreeNode | null => {
  const next = change(node);
  return next && { ...next, children: next.children.map((child) => mapTree(child, change)).filter((child): child is TreeNode => child !== null) };
};
const flatten = (node: TreeNode, depth = 0): { node: TreeNode; depth: number }[] => [{ node, depth }, ...node.children.flatMap((child) => flatten(child, depth + 1))];

/** Aggiunge a un albero esistente i valori del nuovo esempio, senza toccare ciò che è già confermato. */
function mergeTree(current: TreeNode, fresh: TreeNode): TreeNode {
  if (current.kind !== fresh.kind) return current;
  const merged = { ...current, sample: fresh.sample, others: fresh.others, reason: current.confirmed ? null : fresh.reason };
  if (current.kind === "value") return current.confirmed || originOf(current.value) ? merged : { ...merged, value: fresh.value, empty: fresh.empty };
  if (current.kind === "repeat") return { ...merged, children: [mergeTree(current.children[0], fresh.children[0])] };
  return { ...merged, children: current.children.map((child, index) => { const other = current.kind === "list" ? fresh.children[index] : fresh.children.find((item) => item.name === child.name); return other ? mergeTree(child, other) : child; }) };
}

export function OutboundWizard({ detail, content, initialSchema, lookups }: { detail: ProfileDetail | null; content: ProfileContent<OutboundProfile> | null; initialSchema: SchemaDetail | null; lookups: CatalogLookups }) {
  const start = content?.profile;
  const [proposed] = useState(() => (initialSchema ? rulesFromSchema(initialSchema, lookups) : null));
  const [saved, setSaved] = useState(detail);
  const [draftRevision, setDraftRevision] = useState<number | null>(content?.version.state === "B" ? content.version.revision : null);
  const [step, setStep] = useState(0);
  const [name, setName] = useState(detail?.name ?? initialSchema?.description ?? "");
  const [note, setNote] = useState(detail?.note ?? "");
  const [schemaId, setSchemaId] = useState<number | null>(detail ? detail.schemaId : proposed?.linkable ? (initialSchema?.id ?? null) : null);
  const [message, setMessage] = useState<SampleFile | null>(null);
  const [data, setData] = useState<SampleFile | null>(null);
  const [csv, setCsv] = useState<CsvFormat>(start?.csv ?? proposed?.csv ?? defaultCsv);
  const [columnText, setColumnText] = useState((start?.columns ?? proposed?.rules.map((rule) => rule.name) ?? []).join("\n"));
  const [strict, setStrict] = useState(start ? Boolean(start.columns) : true);
  const [keyColumn, setKeyColumn] = useState(start?.keyColumn ?? "");
  const [tree, setTree] = useState<TreeNode | null>(() => {
    if (!start) return null;
    const root = fromOutput(start.root, "Messaggio", "", null, true);
    // In una bozza non si sa se gli elenchi erano già stati controllati: si riconfermano.
    return content?.version.state === "B" ? mapTree(root, (node) => (node.kind === "repeat" || node.kind === "list" ? { ...node, confirmed: false } : node)) : root;
  });
  const [sampleColumns, setSampleColumns] = useState<{ name: string; samples: string[] }[]>([]);
  const [contracts, setContracts] = useState<ContractSummary[]>([]);
  const [contractId, setContractId] = useState<number | null>(content?.version.contractId ?? null);
  const [contractSchema, setContractSchema] = useState(content?.version.contractSchema ?? "");
  const [contractSchemas, setContractSchemas] = useState<{ name: string; path: string }[]>([]);
  const [testValues, setTestValues] = useState<Record<string, string>>({});
  const [preview, setPreview] = useState<MessagePreview | null>(null);
  const [editing, setEditing] = useState<number | null>(null);
  const [onlyOpen, setOnlyOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ tone: "ok" | "error"; text: string } | null>(null);
  const [dirty, setDirty] = useState(false);
  const [activated, setActivated] = useState(false);
  const swagger = useRef<HTMLInputElement>(null);

  const listed = columnText.split(/[\r\n;,\t]+/).map((item) => item.trim()).filter(Boolean);
  const nodes = useMemo(() => (tree ? flatten(tree) : []), [tree]);
  const columnNames = useMemo(() => {
    const found = sampleColumns.length > 0 ? sampleColumns.map((column) => column.name) : columnText.split(/[\r\n;,\t]+/).map((item) => item.trim()).filter(Boolean);
    return [...new Set([...found, ...(tree ? columnsOf(toOutput(tree, false)) : [])])];
  }, [sampleColumns, columnText, tree]);
  const open = nodes.filter(({ node }) => !node.confirmed);
  const referenceNames = [...new Set(nodes.map(({ node }) => node.value.reference?.name).filter((item): item is string => Boolean(item)))];

  useEffect(() => {
    void apiGet<ContractSummary[]>("/api/json-contracts").then(setContracts, () => setContracts([]));
  }, []);
  useEffect(() => {
    if (contractId === null) return;
    let live = true;
    void apiGet<{ schemas: { name: string; path: string }[] }>(`/api/json-contracts/${contractId}/schemas`).then((result) => { if (live) setContractSchemas(result.schemas); }, () => { if (live) setContractSchemas([]); });
    return () => { live = false; };
  }, [contractId]);
  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  const touch = () => {
    setDirty(true);
    setPreview(null);
  };
  const updateNode = (id: number, patch: Partial<TreeNode>) => {
    setTree((current) => current && mapTree(current, (node) => (node.id === id ? { ...node, ...patch } : node)));
    touch();
  };
  const removeNode = (id: number) => {
    setTree((current) => current && mapTree(current, (node) => (node.id === id ? null : node)));
    touch();
  };
  const profile = (draft: boolean): OutboundProfile =>
    compact({ name: name.trim() || "Profilo", csv, root: toOutput(tree!, draft), columns: listed.length > 0 && (strict || !csv.header) ? listed : null, keyColumn: keyColumn || null });

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setNotice(null);
    try {
      await action();
    } catch (error) {
      setNotice({ tone: "error", text: messageOf(error) });
    } finally {
      setBusy(false);
    }
  }

  const analyze = () =>
    run(async () => {
      if (!message) return;
      const result = await apiSend<MessageAnalysis>("/api/json-profiles/assistant/message", {
        method: "POST",
        body: JSON.stringify({ message: { name: message.name, content: message.content }, csv: data ? { name: data.name, content: data.content } : null, format: csv, columns: csv.header ? null : listed }),
      });
      if (result.messageError) throw new Error(`${message.name}: ${result.messageError}`);
      if (result.csvError) throw new Error(`${data?.name}: ${result.csvError}`);
      const fresh = fromOutput(result.root!, "Messaggio", "", new Map(result.hints.map((hint) => [hint.place, hint])), false);
      setTree((current) => (current ? mergeTree(current, fresh) : fresh));
      setSampleColumns(result.columns);
      if (csv.header && result.columns.length > 0) setColumnText(result.columns.map((column) => column.name).join("\n"));
      touch();
      setStep(1);
    });

  const check = () =>
    run(async () => {
      if (!tree || !data) return;
      setPreview(
        await apiSend<MessagePreview>("/api/json-profiles/assistant/message/preview", {
          method: "POST",
          body: JSON.stringify({ profile: profile(false), csv: { name: data.name, content: data.content }, message: message ? { name: message.name, content: message.content } : null, contractId, contractSchema: contractId === null ? null : contractSchema, references: testValues }),
        }),
      );
    });

  const uploadContract = (file: File) =>
    run(async () => {
      const token = authStorage.getToken();
      const response = await fetch(`/api/json-contracts?name=${encodeURIComponent(file.name.replace(/\.json$/i, ""))}`, { method: "POST", body: file, headers: { "Content-Type": "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}), ...consoleHeaders() } });
      if (!response.ok) {
        const problem = (await response.json().catch(() => null)) as { detail?: string; errors?: Record<string, string[]> } | null;
        throw new Error(Object.values(problem?.errors ?? {}).flat()[0] ?? problem?.detail ?? "Il contratto non è stato caricato.");
      }
      const { id } = (await response.json()) as { id: number };
      setContracts(await apiGet<ContractSummary[]>("/api/json-contracts"));
      setContractId(id);
      setContractSchema("");
      touch();
    });

  async function persist() {
    if (!name.trim()) throw new Error("Scrivi il nome del profilo.");
    if (contractId !== null && !contractSchema) throw new Error("Scegli quale messaggio dello swagger controllare.");
    const body = { profile: profile(true), contractId, contractSchema: contractId === null ? null : contractSchema };
    let id = saved?.id;
    let result: DraftResult;
    if (id === undefined) {
      result = await apiSend<DraftResult>("/api/json-profiles", { method: "POST", body: JSON.stringify({ ...body, name: name.trim(), direction: 2, schemaId, note: note.trim() || null }) });
      id = result.id;
    } else {
      if (saved && (saved.name !== name.trim() || (saved.note ?? "") !== note.trim() || saved.schemaId !== schemaId)) {
        await apiSend(`/api/json-profiles/${id}`, { method: "PUT", body: JSON.stringify({ name: name.trim(), schemaId, note: note.trim() || null, revision: saved.revision }) });
        setSaved(await apiGet<ProfileDetail>(`/api/json-profiles/${id}`));
      }
      result = await apiSend<DraftResult>(`/api/json-profiles/${id}/draft`, { method: "PUT", body: JSON.stringify({ ...body, note: null, revision: draftRevision }) });
    }
    setDraftRevision(result.revision);
    setSaved(await apiGet<ProfileDetail>(`/api/json-profiles/${id}`));
    setDirty(false);
    setActivated(false);
    window.history.replaceState(null, "", `/configurazione/json/profilo?id=${id}`);
    return { id, result };
  }

  const saveDraft = () =>
    run(async () => {
      const { result } = await persist();
      setNotice({ tone: "ok", text: `Bozza salvata (versione ${result.version}).${open.length > 0 ? ` ${open.length} punti non sono confermati e restano da completare.` : ""}` });
    });

  const activate = () =>
    run(async () => {
      const warning = contractId === null ? "\n\nNessuno swagger collegato: i messaggi saranno inviati senza controllarne la conformità." : "";
      if (!window.confirm(`Attivare il profilo «${name.trim()}»?${warning}`)) return;
      const { id, result } = await persist();
      await apiSend(`/api/json-profiles/${id}/draft/activate`, { method: "POST", body: JSON.stringify({ revision: result.revision }) });
      setSaved(await apiGet<ProfileDetail>(`/api/json-profiles/${id}`));
      setDraftRevision(null);
      setActivated(true);
      setNotice({ tone: "ok", text: `Versione ${result.version} attiva.` });
    });

  const blockers = [
    ...(!data ? ["Carica il CSV di esempio: il profilo si attiva solo dopo averlo provato."] : []),
    ...(open.length > 0 ? [`${open.length} punti del messaggio sono da confermare.`] : []),
    ...(!keyColumn ? ["Manca la colonna con la chiave del documento (passo 2)."] : []),
    ...(contractId !== null && !contractSchema ? ["Scegli quale messaggio dello swagger controllare."] : []),
    ...(preview?.problems ?? []),
    ...(preview?.preview?.status === "rejected" ? ["Il messaggio di esempio non viene accettato."] : []),
  ];
  const edited = nodes.find(({ node }) => node.id === editing)?.node;
  // Il documento e il modello degli elementi di un elenco non si possono togliere.
  const fixed = edited !== undefined && (edited.id === tree?.id || nodes.some(({ node }) => node.kind === "repeat" && node.children[0].id === edited.id));
  const result = preview?.preview;

  return (
    <section className="sheet json-sheet">
      <header className="sheet-head">
        <div>
          <h1>{saved ? saved.name : "Nuovo profilo JSON"}</h1>
          <p>In invio: dal CSV prodotto dai servizi DEM al messaggio JSON per il cliente.{saved ? ` Profilo ${saved.id}${draftRevision !== null ? ", bozza" : ""}.` : ""}</p>
        </div>
        <div className="excel-toolbar">
          <Link className="button button-quiet" href="/configurazione/json" onClick={(event) => { if (dirty && !window.confirm("Ci sono modifiche non salvate. Uscire comunque?")) event.preventDefault(); }}>
            Elenco profili
          </Link>
          <button type="button" className="button" disabled={busy || !tree || !name.trim()} onClick={() => void saveDraft()}>
            Salva bozza
          </button>
        </div>
      </header>
      <Steps steps={steps} current={step} enabled={(index) => index === 0 || tree !== null} onSelect={(index) => { setStep(index); setNotice(null); if (index === 2) void check(); }} />
      {notice ? (
        <p className={notice.tone === "error" ? "status status-error" : "status"} role={notice.tone === "error" ? "alert" : "status"}>
          {notice.text}
        </p>
      ) : null}
      <div className="json-body" aria-busy={busy}>
        {step === 0 ? (
          <>
            <Card kicker="Passo 1" title="Profilo">
              <div className="json-fields">
                <label>
                  Nome del profilo
                  <input value={name} maxLength={255} onChange={(event) => { setName(event.target.value); touch(); }} />
                </label>
                <label>
                  Note
                  <input value={note} maxLength={1000} onChange={(event) => { setNote(event.target.value); touch(); }} />
                </label>
              </div>
              {schemaId !== null ? (
                <p className="mapping-hint">
                  Collegato allo schema {schemaId}{saved?.schema ? ` (${saved.schema})` : ""}.{" "}
                  <button type="button" className="button button-quiet" onClick={() => { setSchemaId(null); touch(); }}>
                    Scollega
                  </button>
                </p>
              ) : null}
            </Card>
            <Card title="Messaggio che il cliente si aspetta" hint="Un esempio completo in JSON: diventa il modello da riempire.">
              <input type="file" accept=".json,application/json" aria-label="Messaggio di esempio" onChange={(event) => { const file = event.target.files?.[0]; if (file) void run(async () => setMessage(await readSample(file))); }} />
              {message ? <p className="mapping-hint">Caricato: {message.name}</p> : null}
            </Card>
            <Card title="CSV dello stesso documento" hint="Consigliato: confrontando i valori, le colonne si abbinano quasi da sole. Deve contenere gli stessi dati del messaggio.">
              <input
                type="file"
                accept=".csv,.txt,text/csv"
                aria-label="CSV di esempio"
                onChange={(event) => {
                  const file = event.target.files?.[0];
                  if (!file) return;
                  void run(async () => {
                    const sample = await readSample(file);
                    const text = sampleText(sample, csv.encoding);
                    setData(sample);
                    setCsv((current) => ({ ...current, separator: detectSeparator(text), quoting: text.includes('"') && current.quoting === "never" ? "whenNeeded" : current.quoting }));
                    touch();
                  });
                }}
              />
              {data ? <p className="mapping-hint">Caricato: {data.name}</p> : null}
              <CsvFormatForm csv={csv} locked={false} onChange={(next) => { setCsv(next); touch(); }} />
              {!csv.header ? (
                <label>
                  Nomi delle colonne, in ordine, uno per riga
                  <textarea rows={5} value={columnText} onChange={(event) => { setColumnText(event.target.value); touch(); }} />
                </label>
              ) : (
                <label className="json-inline">
                  <input type="checkbox" checked={strict} onChange={(event) => { setStrict(event.target.checked); touch(); }} />
                  Ferma il documento se le colonne del CSV cambiano rispetto all&apos;esempio
                </label>
              )}
            </Card>
            <Card title="Swagger del cliente" hint="Facoltativo ma consigliato: prima di ogni invio il messaggio viene controllato, e quelli non conformi si fermano.">
              <div className="json-fields">
                <label>
                  Contratto
                  <select value={contractId ?? ""} onChange={(event) => { setContractId(event.target.value ? Number(event.target.value) : null); setContractSchema(""); setContractSchemas([]); touch(); }}>
                    <option value="">Nessuno</option>
                    {contracts.map((item) => (
                      <option key={item.id} value={item.id}>
                        {item.name} {item.version ? `(${item.version})` : ""}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  Messaggio da rispettare
                  <select value={contractSchema} disabled={contractId === null} onChange={(event) => { setContractSchema(event.target.value); touch(); }}>
                    <option value="">Scegli</option>
                    {contractSchemas.map((item) => (
                      <option key={item.path} value={item.path}>
                        {item.name}
                      </option>
                    ))}
                  </select>
                </label>
              </div>
              <input ref={swagger} type="file" accept=".json,application/json" hidden onChange={(event) => { const file = event.target.files?.[0]; if (file) void uploadContract(file); event.target.value = ""; }} />
              <button type="button" className="button button-quiet" disabled={busy} onClick={() => swagger.current?.click()}>
                Carica uno swagger
              </button>
            </Card>
            <div className="json-next">
              <button type="button" className="button" disabled={busy || (!message && !tree)} onClick={() => (message ? void analyze() : setStep(1))}>
                {message ? "Analizza e prosegui" : "Avanti"}
              </button>
            </div>
          </>
        ) : null}

        {step === 1 && tree ? (
          <>
            <Card kicker="Passo 2" title="Da dove arriva ogni valore" hint={`${nodes.length - open.length} punti su ${nodes.length} sono a posto. Una coincidenza di valori può essere casuale: conferma solo ciò che ha senso.`}
              actions={
                <button type="button" className="button button-quiet" aria-pressed={onlyOpen} onClick={() => setOnlyOpen(!onlyOpen)}>
                  {onlyOpen ? "Mostra tutto" : `Solo da confermare (${open.length})`}
                </button>
              }
            >
              <label className="json-key">
                Colonna con la chiave del documento
                <select value={keyColumn} onChange={(event) => { setKeyColumn(event.target.value); touch(); }}>
                  <option value="">Scegli</option>
                  {columnNames.map((column) => (
                    <option key={column} value={column}>
                      {column}
                    </option>
                  ))}
                </select>
                <span className="mapping-hint">Deve essere uguale su tutte le righe e diversa per ogni documento: evita di inviarlo due volte.</span>
              </label>
              <div className="mapping-scroll json-tall">
                <table className="mapping-table json-mapping">
                  <thead>
                    <tr>
                      <th>Messaggio</th>
                      <th>Esempio</th>
                      <th>Origine</th>
                      <th>Stato</th>
                      <th></th>
                    </tr>
                  </thead>
                  <tbody>
                    {nodes.map(({ node, depth }) => (onlyOpen && node.confirmed ? null : <NodeRow key={node.id} node={node} depth={depth} columns={columnNames} onChange={(patch) => updateNode(node.id, patch)} onEdit={() => setEditing(node.id)} />))}
                  </tbody>
                </table>
              </div>
            </Card>
            <div className="json-next">
              <button type="button" className="button" disabled={busy} onClick={() => { setStep(2); void check(); }}>
                Avanti
              </button>
            </div>
          </>
        ) : null}

        {step === 2 && tree ? (
          <>
            {referenceNames.length > 0 ? (
              <Card title="Valori di prova" hint="Questi dati arrivano da un documento ricevuto in precedenza. Per la prova scrivi un valore qualsiasi.">
                <div className="json-fields">
                  {referenceNames.map((item) => (
                    <label key={item}>
                      {item}
                      <input value={testValues[item] ?? ""} onChange={(event) => setTestValues({ ...testValues, [item]: event.target.value })} />
                    </label>
                  ))}
                </div>
                <button type="button" className="button button-quiet" disabled={busy || !data} onClick={() => void check()}>
                  Ripeti la prova
                </button>
              </Card>
            ) : null}
            <Card kicker="Passo 3" title="Messaggio ottenuto dal CSV di esempio" hint="È lo stesso motore che lavorerà in produzione.">
              {result?.status === "converted" ? <Notes tone="ok" items={[contractId === null ? "Il messaggio è completo. Non è stato controllato con uno swagger." : "Il messaggio è completo e rispetta lo swagger."]} /> : null}
              <Notes tone="error" title={result && result.errorCount > 0 ? "Il messaggio non verrebbe inviato" : undefined} items={(result?.errors ?? []).map(errorText)} />
              <Notes title="Differenze rispetto all'esempio del cliente" items={result?.differences ?? []} />
              {result?.json ? <pre className="json-code" tabIndex={0}>{result.json}</pre> : null}
              {result && result.unusedColumns.length > 0 ? <p className="mapping-hint">Colonne del CSV non usate: {result.unusedColumns.join(", ")}.</p> : null}
            </Card>
            {contractId === null ? <Notes items={["Nessuno swagger collegato: i messaggi saranno inviati senza controllarne la conformità."]} /> : null}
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
      {edited ? <NodeDialog key={edited.id} node={edited} columns={columnNames} samples={sampleColumns} fixed={fixed} onSave={(patch) => { updateNode(edited.id, { ...patch, confirmed: true, reason: null }); setEditing(null); }} onRemove={() => { removeNode(edited.id); setEditing(null); }} onClose={() => setEditing(null)} /> : null}
    </section>
  );
}

function describeNode(node: TreeNode): string {
  if (node.kind === "object") return "";
  if (node.kind === "list") return node.children.length === 0 ? "Elenco vuoto" : `${node.children.length} ${node.children.length === 1 ? "elemento fisso" : "elementi fissi"}`;
  if (node.kind === "repeat") return node.groupBy.length === 0 ? "Un elemento per ogni riga" : `Un elemento per ogni ${node.groupBy.join(" + ")}`;
  const { value } = node;
  switch (originOf(value)) {
    case "column": return `Colonna ${value.column}${value.valueMap ? " (tradotta)" : ""}`;
    case "sum": return `Somma di ${value.sum}`;
    case "constant": return `Sempre "${value.constant}"`;
    case "counter": return "Numero progressivo";
    case "reference": return `Dato ricevuto: ${value.reference?.name}`;
    default: return "Da scegliere";
  }
}

function NodeRow({ node, depth, columns, onChange, onEdit }: { node: TreeNode; depth: number; columns: string[]; onChange: (patch: Partial<TreeNode>) => void; onEdit: () => void }) {
  const missing = node.kind === "value" && originOf(node.value) === null;
  const quick = node.kind === "value" && (missing || originOf(node.value) === "column");
  return (
    <tr className={node.kind === "object" ? "json-group" : undefined}>
      <td style={{ paddingInlineStart: `${0.7 + depth * 1.1}rem` }}>
        <strong>{node.name}</strong>
      </td>
      <td className="json-sample">{node.kind === "value" ? node.sample : node.sample && node.kind !== "object" ? `${node.sample} ${node.sample === "1" ? "elemento" : "elementi"}` : ""}</td>
      <td className="json-place">
        {quick ? (
          <select aria-label={`Colonna per ${node.name}`} value={node.value.column ?? ""} onChange={(event) => onChange({ value: { ...node.value, column: event.target.value || null, valueMap: null }, confirmed: Boolean(event.target.value), reason: null })}>
            <option value="">Scegli la colonna</option>
            {columns.map((column) => (
              <option key={column} value={column}>
                {column}
              </option>
            ))}
          </select>
        ) : (
          describeNode(node)
        )}
        {quick && node.value.valueMap ? <small>tradotto: {Object.entries(node.value.valueMap).map(([key, value]) => `${key} in ${value}`).join(", ")}</small> : null}
        {!node.confirmed && node.reason ? <small>{reasonNames[node.reason] ?? ""}</small> : null}
        {!node.confirmed && node.others.length > 0 ? <small>valori uguali anche in {node.others.join(", ")}</small> : null}
      </td>
      <td>{node.kind === "object" ? null : missing ? <StateBadge tone="missing">Da scegliere</StateBadge> : node.confirmed ? <StateBadge tone="ok">Confermato</StateBadge> : <StateBadge tone="todo">Da confermare</StateBadge>}</td>
      <td className="json-pick-actions">
        {!node.confirmed && !missing ? (
          <button type="button" className="button button-quiet" aria-label={`Conferma ${node.name}`} onClick={() => onChange({ confirmed: true, reason: null })}>
            Conferma
          </button>
        ) : null}
        <button type="button" className="button button-quiet" aria-label={`Modifica ${node.name}`} onClick={onEdit}>
          Modifica
        </button>
      </td>
    </tr>
  );
}

function NodeDialog({ node, columns, samples, fixed, onSave, onRemove, onClose }: { node: TreeNode; columns: string[]; samples: { name: string; samples: string[] }[]; fixed: boolean; onSave: (patch: Partial<TreeNode>) => void; onRemove: () => void; onClose: () => void }) {
  const [value, setValue] = useState<OutputValue>(node.value);
  const [origin, setOrigin] = useState<Origin>(originOf(node.value) ?? "column");
  const [empty, setEmpty] = useState<WhenEmpty>(node.empty);
  const [groupBy, setGroupBy] = useState(node.groupBy);
  const [skipEmptyKey, setSkipEmptyKey] = useState(node.skipEmptyKey);
  const [map, setMap] = useState<[string, string][]>(Object.entries(node.value.valueMap ?? {}));
  const [mapped, setMapped] = useState(node.value.valueMap != null);
  const type = value.type ?? "text";
  const problems: string[] = [];
  if (node.kind === "value") {
    if (origin === "column" && !value.column) problems.push("Scegli la colonna.");
    if (origin === "sum" && !value.sum) problems.push("Scegli la colonna da sommare.");
    if (origin === "constant" && !value.constant) problems.push("Scrivi il valore fisso.");
    if (origin === "reference" && (!value.reference?.name || value.reference.keys.length === 0)) problems.push("Indica il nome del dato e almeno una colonna che lo identifica.");
  }

  function save() {
    if (node.kind !== "value") {
      onSave({ empty, groupBy, skipEmptyKey });
      return;
    }
    const clean: OutputValue = { type, valueMap: mapped && (origin === "column" || origin === "reference") ? Object.fromEntries(map.filter(([key]) => key.trim())) : null, inputDateFormats: type === "date" ? value.inputDateFormats : null, outputDateFormat: type === "date" ? value.outputDateFormat : null };
    if (origin === "column") clean.column = value.column;
    if (origin === "sum") Object.assign(clean, { sum: value.sum, type: "number" });
    if (origin === "constant") clean.constant = value.constant;
    if (origin === "counter") Object.assign(clean, { counter: true });
    if (origin === "reference") clean.reference = value.reference;
    onSave({ value: clean, empty });
  }

  const pick = (label: string, selected: string, onPick: (column: string) => void) => (
    <label>
      {label}
      <select value={selected} onChange={(event) => onPick(event.target.value)}>
        <option value="">Scegli</option>
        {columns.map((column) => (
          <option key={column} value={column}>
            {column}
            {samples.find((item) => item.name === column)?.samples.length ? `: ${samples.find((item) => item.name === column)!.samples.slice(0, 3).join(", ")}` : ""}
          </option>
        ))}
      </select>
    </label>
  );

  return (
    <Dialog title={node.name} onClose={onClose}>
      {node.sample && node.kind === "value" ? <p className="mapping-hint">Nell&apos;esempio: {node.sample}</p> : null}
      {node.kind === "value" ? (
        <>
          <div className="json-fields">
            <label>
              Origine
              <select value={origin} onChange={(event) => setOrigin(event.target.value as Origin)}>
                {Object.entries(originNames).map(([key, label]) => (
                  <option key={key} value={key}>
                    {label}
                  </option>
                ))}
              </select>
            </label>
            <label>
              Si scrive come
              <select value={origin === "sum" ? "number" : type} disabled={origin === "sum"} onChange={(event) => setValue({ ...value, type: event.target.value as OutputType })}>
                {Object.entries(typeNames).map(([key, label]) => (
                  <option key={key} value={key}>
                    {label}
                  </option>
                ))}
              </select>
            </label>
          </div>
          {origin === "column" ? pick("Colonna", value.column ?? "", (column) => setValue({ ...value, column })) : null}
          {origin === "sum" ? pick("Colonna da sommare", value.sum ?? "", (sum) => setValue({ ...value, sum })) : null}
          {origin === "constant" ? (
            <label>
              Valore
              <input value={value.constant ?? ""} onChange={(event) => setValue({ ...value, constant: event.target.value })} />
            </label>
          ) : null}
          {origin === "reference" ? (
            <div className="json-fields">
              <label>
                Nome del dato conservato
                <input value={value.reference?.name ?? ""} onChange={(event) => setValue({ ...value, reference: { name: event.target.value, keys: value.reference?.keys ?? [] } })} />
              </label>
              <label>
                Colonne che lo identificano, nello stesso ordine del profilo in ricezione
                <select multiple size={5} value={value.reference?.keys ?? []} onChange={(event) => setValue({ ...value, reference: { name: value.reference?.name ?? "", keys: [...event.target.selectedOptions].map((option) => option.value) } })}>
                  {columns.map((column) => (
                    <option key={column} value={column}>
                      {column}
                    </option>
                  ))}
                </select>
              </label>
            </div>
          ) : null}
          {type === "date" ? (
            <div className="json-fields">
              <label>
                Data nel CSV
                <input placeholder="come nel formato del CSV" value={value.inputDateFormats?.[0] ?? ""} onChange={(event) => setValue({ ...value, inputDateFormats: event.target.value ? [event.target.value] : null })} />
              </label>
              <label>
                Data nel messaggio
                <input placeholder="yyyy-MM-dd" value={value.outputDateFormat ?? ""} onChange={(event) => setValue({ ...value, outputDateFormat: event.target.value || null })} />
              </label>
            </div>
          ) : null}
          {origin === "column" || origin === "reference" ? (
            <div className="json-map">
              <label className="json-inline">
                <input type="checkbox" checked={mapped} onChange={(event) => { setMapped(event.target.checked); if (event.target.checked && map.length === 0) setMap((samples.find((item) => item.name === value.column)?.samples ?? [""]).map((sample) => [sample, ""])); }} />
                Traduci i valori, per esempio S in true
              </label>
              {mapped ? (
                <>
                  {map.map(([key, text], index) => (
                    <div key={index} className="json-map-row">
                      <input aria-label="Valore nel CSV" value={key} onChange={(event) => setMap(map.map((item, position) => (position === index ? [event.target.value, item[1]] : item)))} />
                      <span aria-hidden="true">→</span>
                      <input aria-label={`Valore nel messaggio al posto di ${key}`} value={text} onChange={(event) => setMap(map.map((item, position) => (position === index ? [item[0], event.target.value] : item)))} />
                      <button type="button" className="button button-quiet" onClick={() => setMap(map.filter((_, position) => position !== index))}>
                        Togli
                      </button>
                    </div>
                  ))}
                  <button type="button" className="button button-quiet" onClick={() => setMap([...map, ["", ""]])}>
                    Aggiungi un valore
                  </button>
                </>
              ) : null}
            </div>
          ) : null}
        </>
      ) : null}
      {node.kind === "repeat" ? (
        <>
          <label>
            Crea un elemento per ogni valore diverso di
            <select multiple size={8} value={groupBy} onChange={(event) => setGroupBy([...event.target.selectedOptions].map((option) => option.value))}>
              {columns.map((column) => (
                <option key={column} value={column}>
                  {column}
                </option>
              ))}
            </select>
          </label>
          <p className="mapping-hint">{groupBy.length === 0 ? "Nessuna colonna scelta: ogni riga del CSV diventa un elemento." : `Scelte: ${groupBy.join(" + ")}`}</p>
          <label className="json-inline">
            <input type="checkbox" checked={skipEmptyKey} onChange={(event) => setSkipEmptyKey(event.target.checked)} />
            Le righe senza questi valori non creano elementi
          </label>
        </>
      ) : null}
      {node.kind !== "object" ? (
        <label>
          {node.kind === "value" ? "Se il valore è vuoto" : "Se l'elenco è vuoto"}
          <select value={empty} onChange={(event) => setEmpty(event.target.value as WhenEmpty)}>
            {Object.entries(emptyNames).map(([key, label]) => (
              <option key={key} value={key}>
                {label}
              </option>
            ))}
          </select>
        </label>
      ) : (
        <p className="mapping-hint">Contiene {node.children.length} dati: si impostano uno per uno.</p>
      )}
      <Notes items={problems} />
      <div className="dialog-actions">
        <button type="button" className="button" disabled={problems.length > 0} onClick={save}>
          Conferma
        </button>
        {!fixed ? (
          <button type="button" className="button button-quiet" onClick={() => { if (window.confirm(`Togliere «${node.name}» dal messaggio?`)) onRemove(); }}>
            Togli dal messaggio
          </button>
        ) : null}
      </div>
    </Dialog>
  );
}
