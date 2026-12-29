"use client";

import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from "react";
import { createPortal } from "react-dom";
import { ApiError, apiGet, apiSend } from "@/lib/api";
import { authStorage, isOperatorOnly } from "@/lib/auth";
import { catalogForm } from "@/lib/catalog-api";
import type { CatalogLookups } from "@/lib/catalog-types";
import { useResource } from "@/lib/use-resource";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { ActiveBadge, RegistryStatus, RowAction } from "@/components/anagrafiche/registry-table";
import { DeletePickTable } from "@/components/catalogo/schemas-screen";

const checkboxSize = { width: "1rem", height: "1rem", minHeight: "1rem", margin: 0, padding: 0 } as const;

type FlowList = {
  id: number;
  active: boolean;
  scheduled: boolean;
  isTest: boolean;
  delivery: string;
  plantCode: string | null;
  plantDescription: string | null;
  actorCode: string | null;
  actorDescription: string | null;
  docType: string | null;
  description: string | null;
  lastUpdate: string | null;
  flowType: string | null;
  companyCode: string | null;
  companyDescription: string | null;
  guid: string;
  spHostInfoMaster: string | null;
  nextRun: string | null;
  lastRun: string | null;
  currentRun: string | null;
  note: string | null;
  manualDelivery: boolean;
};

function when(value: string | null) {
  if (!value) return "";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString("it-IT");
}

function FlowDeliveryCell({ delivery }: { delivery: string }) {
  const code = delivery.trim().toUpperCase();
  const rx = code === "RX" || code.startsWith("RX");
  const tx = code === "TX" || code.startsWith("TX");
  const hint = rx ? "ingresso" : tx ? "uscita" : "";
  if (!hint) return delivery;
  return (
    <span style={{ display: "inline-flex", alignItems: "center", gap: "0.35rem" }}>
      {delivery}
      <span className="mark" role="img" aria-label={hint} title={hint} style={{ width: "1.2em", height: "1.2em" }}>
        <svg
          viewBox="0 0 16 16"
          aria-hidden="true"
          style={{
            width: "1em",
            height: "1em",
            fill: "none",
            stroke: "currentColor",
            strokeWidth: 1.5,
            strokeLinecap: "round",
            strokeLinejoin: "round",
          }}
        >
          {rx ? <path d="M13 8H5M7 5l-3 3 3 3" /> : <path d="M3 8h8M9 5l3 3-3 3" />}
        </svg>
      </span>
    </span>
  );
}

type FlowData = {
  id: number | null;
  description: string | null;
  schemaId: number | null;
  outputId: number | null;
  progressive: number | null;
  recordTypeId: number | null;
  multiHeader: boolean;
  transferTypeId: number | null;
  sourceName: string | null;
  sourcePath: string | null;
  sourceUsername: string | null;
  hasPassword: boolean;
  password: string | null;
  clearPassword: boolean;
  required: boolean;
  keyFile: string | null;
  fileUnique: boolean;
  fileAppend: number | null;
  trafficLight: string | null;
  removeNonCompliant: boolean;
  errorTypeId: number | null;
  checkHost: boolean;
  checkHostProcedure: string | null;
  hostProcedure: string | null;
  mailInfoProcedure: string | null;
  destination: string | null;
  mailTo: string | null;
  mailCcn: string | null;
  mailBcn: string | null;
  mailSubject: string | null;
  mailBody: string | null;
  note: string | null;
  lastFieldVariable: boolean;
  acceptEmptyFile: boolean;
  fileEncode: number | null;
  copyPasswordFromId?: number | null;
  extraction: boolean;
};

type FlowSchema = { id: number; description: string | null; docFormatId: number | null; excelTemplateId: number | null };

function excelSchema(schemas: FlowSchema[], schemaId: number | null) {
  const schema = schemas.find((item) => item.id === schemaId);
  return Boolean(schema && schema.docFormatId === 6 && schema.excelTemplateId != null && schema.excelTemplateId > 0);
}

type Schedule = {
  occurs: number;
  recursEvery: number;
  monday: boolean;
  tuesday: boolean;
  wednesday: boolean;
  thursday: boolean;
  friday: boolean;
  saturday: boolean;
  sunday: boolean;
  monthlyKind: string;
  dayNumber: number;
  monthNumber: number;
  theInterval: number;
  theDay: number;
  once: boolean;
  onceAt: string | null;
  startingAt: string | null;
  endingAt: string | null;
  subdayType: number | null;
  subdayInterval: number | null;
  startDate: string | null;
  endDate: string | null;
  noEndDate: boolean;
};

type Draft = {
  description: string;
  flowTypeId: number | null;
  companyId: number | null;
  plantId: number | null;
  actorId: number | null;
  docTypeId: number | null;
  deliveryTypeId: number | null;
  oracleConnectionString: string;
  clearOracleConnectionString: boolean;
  hasOracleConnectionString: boolean;
  spHostInfoMaster: string;
  note: string;
  scheduled: boolean;
  manualDelivery: boolean;
  notificationMail: boolean;
  notificationMailKo: boolean;
  mailTo: string;
  mailCcn: string;
  mailBcn: string;
  mailSubject: string;
  mailBody: string;
  active: boolean;
  isTest: boolean;
  testStep: number;
  lastUpdate: string | null;
  schedule: Schedule;
  flowData: FlowData[];
};

type MappingRow = {
  flowOutputId?: number | null;
  schemaFieldId?: number | null;
  position: number;
  positionOld: number | null;
  skip: boolean;
  state: string;
  outputName: string | null;
  fixedValue: string | null;
  type?: string | null;
  nameField?: string | null;
  sourceName?: string | null;
  required?: boolean;
  fieldSkip?: boolean;
  trim?: boolean;
  isKey?: boolean;
  isRecordTypeIdentifier?: boolean;
  align?: string | null;
  minusPosition?: string | null;
  factor?: number | null;
  filler?: string | null;
};

type MappingSchemaField = {
  id: number;
  position: number;
  sourceName: string | null;
  name: string | null;
  type: string | null;
  required: boolean;
  skip: boolean;
  isKey: boolean;
  isRecordTypeIdentifier: boolean;
  used: boolean;
};

type MappingFlowOutput = {
  id: number;
  schemaFieldId: number;
  position: number;
  outputName: string | null;
  fixedValue: string | null;
  type: string | null;
  nameField: string | null;
  required: boolean;
  fieldSkip: boolean;
  trim: boolean;
  isKey: boolean;
  isRecordTypeIdentifier: boolean;
  align: string | null;
  minusPosition: string | null;
  factor: number | null;
  filler: string | null;
};

type MappingView = {
  flowDataId: number;
  flowData: string | null;
  schemaId: number | null;
  schema: string | null;
  output: string | null;
  schemaFields: number;
  rows: MappingRow[];
  fields: MappingSchemaField[];
  flowOutputs: MappingFlowOutput[];
};

const emptySchedule = (): Schedule => ({
  occurs: 4,
  recursEvery: 1,
  monday: false,
  tuesday: false,
  wednesday: false,
  thursday: false,
  friday: false,
  saturday: false,
  sunday: false,
  monthlyKind: "day",
  dayNumber: 1,
  monthNumber: 1,
  theInterval: 1,
  theDay: 8,
  once: true,
  onceAt: null,
  startingAt: null,
  endingAt: null,
  subdayType: null,
  subdayInterval: 1,
  startDate: new Date().toISOString().slice(0, 10),
  endDate: null,
  noEndDate: true,
});

function channelFields(channel: number | null) {
  const known = channel === 1 || channel === 2 || channel === 3 || channel === 4 || channel === 5;
  const file = channel === 1 || channel === 2;
  const mail = channel === 3;
  const share = channel === 4;
  return { source: !known || file || mail, path: !known || file || share };
}

function missingGeneral(draft: Draft) {
  const missing: string[] = [];
  if (draft.deliveryTypeId !== 1 && draft.deliveryTypeId !== 2) missing.push("direzione");
  if (!(draft.description ?? "").trim()) missing.push("descrizione");
  if (draft.companyId == null) missing.push("azienda");
  if (draft.plantId == null) missing.push("stabilimento");
  if (draft.actorId == null) missing.push("attore");
  if (draft.flowTypeId == null) missing.push("tipo flusso");
  if (draft.docTypeId == null) missing.push("tipo documento");
  if (draft.notificationMail || draft.notificationMailKo) {
    if (!(draft.mailTo ?? "").trim()) missing.push("destinatario");
    if (!(draft.mailSubject ?? "").trim()) missing.push("oggetto");
    if (!(draft.mailBody ?? "").trim()) missing.push("corpo");
  }
  return missing;
}

function generalReady(draft: Draft) {
  return missingGeneral(draft).length === 0;
}

function scheduleIssue(draft: Draft) {
  if (!draft.scheduled) return null;
  const schedule = draft.schedule;
  if (!schedule.startDate) return "La data di inizio della pianificazione è obbligatoria.";
  if (!schedule.noEndDate && !schedule.endDate) return "La data di fine della pianificazione è obbligatoria.";
  if (schedule.once) {
    if (!schedule.onceAt) return "L'ora della pianificazione è obbligatoria.";
  } else if (!schedule.startingAt || !schedule.endingAt) {
    return "L'intervallo orario della pianificazione è obbligatorio.";
  } else if (schedule.subdayType !== 8 && schedule.subdayType !== 4 && schedule.subdayType !== 2) {
    return "L'unità dell'intervallo è obbligatoria.";
  } else if (!schedule.subdayInterval || schedule.subdayInterval < 1) {
    return "L'intervallo della pianificazione è obbligatorio.";
  }
  return null;
}

function emptyData(): FlowData {
  return {
    id: null,
    description: "",
    schemaId: null,
    outputId: null,
    progressive: 1,
    recordTypeId: null,
    multiHeader: false,
    transferTypeId: null,
    sourceName: "",
    sourcePath: "",
    sourceUsername: "",
    hasPassword: false,
    password: "",
    clearPassword: false,
    required: false,
    keyFile: "",
    fileUnique: false,
    fileAppend: null,
    trafficLight: "",
    removeNonCompliant: false,
    errorTypeId: null,
    checkHost: false,
    checkHostProcedure: "",
    hostProcedure: "",
    mailInfoProcedure: "",
    destination: "",
    mailTo: "",
    mailCcn: "",
    mailBcn: "",
    mailSubject: "",
    mailBody: "",
    note: "",
    lastFieldVariable: false,
    acceptEmptyFile: false,
    fileEncode: null,
    extraction: false,
  } as FlowData;
}

const steps = ["Dati generali", "Pianificazione", "Flow data", "Mapping", "Test", "Allegati"] as const;

const hostSteps = [
  { id: 140, label: "Elaborazione dati" },
  { id: 150, label: "Inserimento dati DEM" },
  { id: 155, label: "155" },
  { id: 160, label: "Inserimento dati HOST" },
  { id: 170, label: "Controllo dati HOST" },
  { id: 180, label: "Esecuzione procedura HOST" },
] as const;

type TestLogRow = { id: string; time: string; source: string; code: string; error: string };

export function FlowsScreen() {
  const list = useResource<FlowList[]>("/api/flows");
  const lookups = useResource<CatalogLookups>("/api/schemas/lookups");
  const schemas = useResource<FlowSchema[]>("/api/schemas");
  const operatorOnly = isOperatorOnly();
  const outputs = useResource<{ id: number; description: string | null }[]>("/api/outputs");
  const [title, setTitle] = useState("Flussi");
  const [draft, setDraft] = useState<Draft | null>(null);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [step, setStep] = useState(0);
  const [dataEditor, setDataEditor] = useState<{ index: number | null; row: FlowData } | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [mapping, setMapping] = useState<MappingView[]>([]);
  const [documents, setDocuments] = useState<{ guid: string; name: string | null; description: string | null; note: string | null; uploadedAt: string | null }[]>([]);
  const [hostStep, setHostStep] = useState<number>(140);
  const [testLog, setTestLog] = useState<TestLogRow[]>([]);
  const [testFile, setTestFile] = useState<File | null>(null);
  const testFileRef = useRef<HTMLInputElement>(null);
  const [cloneOf, setCloneOf] = useState<number | null>(null);
  const [allowRealExecution, setAllowRealExecution] = useState(false);
  const [query, setQuery] = useState("");
  const [selectedIds, setSelectedIds] = useState<number[]>([]);
  const [notice, setNotice] = useState<string | null>(null);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const options = lookups.state.status === "ready" ? lookups.state.items : null;
  const rx = draft?.deliveryTypeId === 1;
  const tx = draft?.deliveryTypeId === 2;
  const plants = draft?.companyId ? (options?.plants.filter((item) => item.companyId === draft.companyId) ?? []) : [];
  const actors = draft?.companyId ? (options?.actors.filter((item) => item.companyId === draft.companyId) ?? []) : [];

  useEffect(() => {
    dialogRef.current?.setAttribute("closedby", "none");
  });

  useEffect(() => {
    const controller = new AbortController();
    fetch("/api/options/status", { headers: { Accept: "application/json" }, signal: controller.signal })
      .then((response) => (response.ok ? (response.json() as Promise<{ allowRealExecution?: boolean }>) : null))
      .then((status) => setAllowRealExecution(status?.allowRealExecution === true))
      .catch(() => undefined);
    return () => controller.abort();
  }, []);

  function blankDraft(): Draft {
    return {
      description: "",
      flowTypeId: null,
      companyId: null,
      plantId: null,
      actorId: null,
      docTypeId: null,
      deliveryTypeId: null,
      oracleConnectionString: "",
      clearOracleConnectionString: false,
      hasOracleConnectionString: false,
      spHostInfoMaster: "",
      note: "",
      scheduled: false,
      manualDelivery: false,
      notificationMail: false,
      notificationMailKo: false,
      mailTo: "",
      mailCcn: "",
      mailBcn: "",
      mailSubject: "",
      mailBody: "",
      active: false,
      isTest: false,
      testStep: 0,
      lastUpdate: null,
      schedule: emptySchedule(),
      flowData: [],
    };
  }

  async function edit(id: number) {
    const detail = await apiGet<Draft & { id: number; flowData: FlowData[]; schedule: Schedule | null }>(`/api/flows/${id}`);
    setDraft({
      ...blankDraft(),
      ...detail,
      oracleConnectionString: "",
      schedule: detail.schedule ?? emptySchedule(),
      flowData: detail.flowData ?? [],
    });
    setEditingId(id);
    setStep(0);
    setDataEditor(null);
    setHostStep(140);
    setTestLog([]);
    setTestFile(null);
    setTitle("*Flussi");
    setMessage(null);
    dialogRef.current?.showModal();
    setMapping(await apiGet(`/api/flows/${id}/mapping`));
    setDocuments(await apiGet(`/api/flows/${id}/documents`));
  }

  async function save(next?: Draft) {
    const current = next ?? draft;
    if (!current || !generalReady(current)) return;
    const issue = scheduleIssue(current);
    if (issue) {
      setMessage(issue);
      setStep(1);
      return;
    }
    setPending(true);
    setMessage(null);
    try {
      const result = await apiSend<{ id: number }>(editingId ? `/api/flows/${editingId}` : "/api/flows", {
        method: editingId ? "PUT" : "POST",
        body: JSON.stringify({
          ...current,
          manualDelivery: current.deliveryTypeId === 1 ? false : current.manualDelivery,
          active: editingId ? current.active : false,
          expectedLastUpdate: editingId ? current.lastUpdate : null,
        }),
      });
      const detail = await apiGet<Draft & { flowData: FlowData[]; schedule: Schedule | null }>(`/api/flows/${result.id}`);
      setDraft({
        ...current,
        ...detail,
        oracleConnectionString: "",
        clearOracleConnectionString: false,
        schedule: detail.schedule ?? current.schedule,
        flowData: (detail.flowData ?? []).map((row) => ({ ...row, password: "", clearPassword: false })),
      });
      setEditingId(result.id);
      setTitle("*Flussi");
      list.reload();
      setMessage(editingId ? "Flusso salvato." : "Flusso creato disattivo.");
      setMapping(await apiGet(`/api/flows/${result.id}/mapping`));
    } catch (error) {
      setMessage(error instanceof ApiError ? error.message : "Salvataggio non riuscito.");
    } finally {
      setPending(false);
    }
  }

  function commitFlowData(flowData: FlowData[]) {
    if (!draft) return;
    const next = { ...draft, flowData };
    setDraft(next);
    if (editingId !== null) void save(next);
  }

  const rows = list.state.status === "ready" ? list.state.items : [];
  const visible = rows.filter((row) => matchesQuery(query, [row.description]));
  function tabOpen(index: number) {
    if (index === 0) return true;
    if (!draft) return false;
    if (index === 1) return draft.scheduled || editingId !== null;
    return editingId !== null;
  }

  return (
    <section className="sheet flows-sheet">
      <header className="sheet-head">
        <div>
          <h1>{title}</h1>
          <p>Definizione dello scambio: direzione, anagrafiche, schedule, flow data, mapping e allegati. Un solo canale viene salvato.</p>
        </div>
        <div className="excel-toolbar">
          {operatorOnly ? null : <button
            type="button"
            className="button"
            onClick={() => {
              setDraft(blankDraft());
              setEditingId(null);
              setStep(0);
              setMapping([]);
              setDocuments([]);
              setHostStep(140);
              setTestLog([]);
              setTestFile(null);
              setTitle("*Flussi");
              dialogRef.current?.showModal();
            }}
          >
            Nuovo
          </button>}
          {operatorOnly ? null : <button type="button" className="button button-quiet" disabled={selectedIds.length === 0} onClick={() => void removeSelected()}>
            Elimina{selectedIds.length > 0 ? ` (${selectedIds.length})` : ""}
          </button>}
        </div>
      </header>
      {list.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {list.state.status === "error" ? <RegistryStatus status="error" message={list.state.message} /> : null}
      {list.state.status === "ready" && rows.length === 0 ? <RegistryStatus status="empty" message="Nessun flusso." /> : null}
      {rows.length > 0 ? <SearchField id="flows-search" label="Cerca descrizione" value={query} onChange={setQuery} /> : null}
      {notice ? (
        <p className="status status-error" role="alert">
          {notice}
        </p>
      ) : null}
      {list.state.status === "ready" && rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
      {visible.length > 0 ? (
        <DeletePickTable
          caption="Flussi"
          rows={visible}
          rowKey={(row) => String(row.id)}
          selectedIds={selectedIds}
          rowId={(row) => row.id}
          rowLabel={(row) => row.description?.trim() || `id ${row.id}`}
          onToggle={toggleSelected}
          onTogglePage={togglePage}
          actions={(row) => (
            <>
              <RowAction label="Modifica" icon="edit" onClick={() => void edit(row.id)} />
              {operatorOnly ? null : <IconAction
                label={row.active ? "Disattiva" : "Attiva"}
                icon="active"
                onClick={() => {
                  if (!row.active && !allowRealExecution) {
                    setNotice("Esecuzione reale disabilitata.");
                    return;
                  }
                  void apiSend(`/api/flows/${row.id}/active`, { method: "POST", body: JSON.stringify({ active: !row.active }) }).then(() => list.reload()).catch((error: unknown) => setNotice(error instanceof ApiError ? error.message : "Aggiornamento dello stato non riuscito."));
                }}
              />}
              {operatorOnly ? null : <IconAction label="Clona" icon="clone" onClick={() => setCloneOf(row.id)} />}
            </>
          )}
          columns={[
            { id: "active", label: "Stato", filterText: (row) => (row.active ? "Attivo" : "Non attivo"), cell: (row) => <ActiveBadge active={row.active} /> },
            { id: "sched", label: "Pianificato", filterText: (row) => (row.scheduled ? "Sì" : "No"), cell: (row) => (row.scheduled ? "Sì" : "No") },
            { id: "test", label: "Test", filterText: (row) => (row.isTest ? "Sì" : "No"), cell: (row) => (row.isTest ? "Sì" : "No") },
            { id: "id", label: "Id", mono: true, filterText: (row) => String(row.id), cell: (row) => row.id },
            { id: "delivery", label: "Direzione", filterText: (row) => row.delivery, cell: (row) => <FlowDeliveryCell delivery={row.delivery} /> },
            { id: "plant", label: "Stabilimento", filterText: (row) => row.plantCode ?? "", cell: (row) => row.plantCode },
            { id: "actor", label: "Attore", filterText: (row) => `${row.actorCode ?? ""} ${row.actorDescription ?? ""}`, cell: (row) => `${row.actorCode ?? ""} ${row.actorDescription ?? ""}` },
            { id: "doc", label: "Documento", filterText: (row) => row.docType ?? "", cell: (row) => row.docType },
            { id: "description", label: "Descrizione", filterText: (row) => row.description ?? "", cell: (row) => row.description },
            { id: "updated", label: "Ultimo aggiornamento", filterText: (row) => when(row.lastUpdate), cell: (row) => when(row.lastUpdate) },
            { id: "type", label: "Tipo", filterText: (row) => row.flowType ?? "", cell: (row) => row.flowType },
            { id: "plantName", label: "Descrizione stabilimento", filterText: (row) => row.plantDescription ?? "", cell: (row) => row.plantDescription },
            { id: "company", label: "Azienda", filterText: (row) => `${row.companyCode ?? ""} ${row.companyDescription ?? ""}`, cell: (row) => `${row.companyCode ?? ""} ${row.companyDescription ?? ""}` },
            { id: "guid", label: "GUID", mono: true, filterText: (row) => row.guid, cell: (row) => row.guid },
            { id: "sp", label: "Sp info master", filterText: (row) => row.spHostInfoMaster ?? "", cell: (row) => row.spHostInfoMaster },
            { id: "next", label: "Prossima esecuzione", filterText: (row) => when(row.nextRun), cell: (row) => when(row.nextRun) },
            { id: "lastRun", label: "Ultima esecuzione", filterText: (row) => when(row.lastRun), cell: (row) => when(row.lastRun) },
            { id: "currentRun", label: "Esecuzione in corso", filterText: (row) => when(row.currentRun), cell: (row) => when(row.currentRun) },
            { id: "note", label: "Nota", filterText: (row) => row.note ?? "", cell: (row) => row.note },
            { id: "manual", label: "Consegna manuale", filterText: (row) => (row.manualDelivery ? "Sì" : "No"), cell: (row) => (row.manualDelivery ? "Sì" : "No") },
          ]}
        />
      ) : null}

      <dialog ref={dialogRef} className="record-dialog catalog-dialog flow-dialog" aria-labelledby="flow-title" onCancel={(event) => event.preventDefault()}>
        {draft ? (
          <form
            className="catalog-form"
            onSubmit={(event) => {
              event.preventDefault();
              void save();
            }}
          >
            <header className="dialog-head flow-dialog-head">
              <h2 id="flow-title">{editingId ? draft.description : "Nuovo flusso"}</h2>
              <button
                type="button"
                className="flow-dialog-close"
                aria-label="Chiudi"
                onClick={() => {
                  dialogRef.current?.close();
                  setDraft(null);
                  setEditingId(null);
                  setDataEditor(null);
                  setTitle("Flussi");
                }}
              >
                <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
                  <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
                </svg>
              </button>
            </header>
            {message ? <p role="status">{message}</p> : null}
            <div className="catalog-layout">
              <div className="catalog-steps flow-steps" role="tablist" aria-label="Passi del flusso">
                {steps.map((label, index) => (
                  <button
                    key={label}
                    type="button"
                    role="tab"
                    aria-selected={step === index}
                    disabled={!tabOpen(index)}
                    className={step === index ? "flow-step is-active" : "flow-step"}
                    onClick={() => {
                      if (tabOpen(index)) setStep(index);
                    }}
                  >
                    <span className="flow-step-index" aria-hidden="true">
                      {index + 1}
                    </span>
                    <span className="flow-step-label">{label}</span>
                  </button>
                ))}
              </div>
              <div role="tabpanel">
                {step === 0 ? (
                  <fieldset disabled={operatorOnly} className="catalog-form" style={{ border: 0, margin: 0, padding: 0, minInlineSize: 0 }}>
                    <div className="catalog-row">
                      <div>
                        Direzione <abbr className="req" title="obbligatorio">*</abbr>
                        <label>
                          <input type="radio" name="flow-delivery" required checked={rx} onChange={() => setDraft({ ...draft, deliveryTypeId: 1, manualDelivery: false })} /> RX - ingresso
                        </label>
                        <label>
                          <input type="radio" name="flow-delivery" required checked={tx} onChange={() => setDraft({ ...draft, deliveryTypeId: 2 })} /> TX - uscita
                        </label>
                      </div>
                      <label>
                        <input type="checkbox" style={checkboxSize} checked={draft.scheduled} onChange={(event) => setDraft({ ...draft, scheduled: event.target.checked })} /> Pianificato
                      </label>
                      <label>
                        <input type="checkbox" style={checkboxSize} disabled={!tx} checked={tx && draft.manualDelivery} onChange={(event) => setDraft({ ...draft, manualDelivery: event.target.checked })} /> Consegna manuale
                      </label>
                    </div>
                    <label>
                      Descrizione <abbr className="req" title="obbligatorio">*</abbr>
                      <input required maxLength={500} value={draft.description ?? ""} onChange={(event) => setDraft({ ...draft, description: event.target.value })} />
                    </label>
                    <div className="catalog-row">
                      <Select label="Azienda" value={draft.companyId} options={options?.companies ?? []} onChange={(companyId) => setDraft({ ...draft, companyId, plantId: null, actorId: null })} />
                      <Select label="Stabilimento" value={draft.plantId} options={plants} disabled={draft.companyId == null} onChange={(plantId) => setDraft({ ...draft, plantId })} />
                      <Select label="Attore" value={draft.actorId} options={actors} disabled={draft.companyId == null} onChange={(actorId) => setDraft({ ...draft, actorId })} />
                      <Select label="Tipo flusso" value={draft.flowTypeId} options={options?.flowTypes ?? []} onChange={(flowTypeId) => setDraft({ ...draft, flowTypeId })} />
                      <SearchSelect required label="Tipo documento" value={draft.docTypeId} options={options?.docTypes ?? []} onChange={(docTypeId) => setDraft({ ...draft, docTypeId })} />
                    </div>
                    <div className="flow-oracle-row">
                      <label>
                        Stringa Oracle dello stabilimento, override facoltativo
                        <input type="text" autoComplete="off" maxLength={500} placeholder={draft.hasOracleConnectionString ? "Valorizzata, lascia vuoto per non cambiarla" : "[Plant string Oracle connection]"} value={draft.oracleConnectionString} onChange={(event) => setDraft({ ...draft, oracleConnectionString: event.target.value, clearOracleConnectionString: false })} />
                      </label>
                      <div className="flow-oracle-actions">
                        <button type="button" className="button" disabled={pending} onClick={() => void testOracle()}>
                          Testa connessione
                        </button>
                        {draft.hasOracleConnectionString ? (
                          <button type="button" className="button button-quiet" onClick={() => setDraft({ ...draft, oracleConnectionString: "", clearOracleConnectionString: true, hasOracleConnectionString: false })}>
                            Rimuovi override
                          </button>
                        ) : null}
                      </div>
                    </div>
                    <label>
                      Sp info master
                      <input maxLength={100} value={draft.spHostInfoMaster ?? ""} onChange={(event) => setDraft({ ...draft, spHostInfoMaster: event.target.value })} />
                    </label>
                    <label>
                      Nota
                      <textarea maxLength={500} rows={3} value={draft.note ?? ""} onChange={(event) => setDraft({ ...draft, note: event.target.value })} />
                    </label>
                    <div className="catalog-row">
                      <label>
                        <input type="checkbox" style={checkboxSize} checked={draft.notificationMail} onChange={(event) => setDraft({ ...draft, notificationMail: event.target.checked })} /> Notifica
                      </label>
                      <label>
                        <input type="checkbox" style={checkboxSize} checked={draft.notificationMailKo} onChange={(event) => setDraft({ ...draft, notificationMailKo: event.target.checked })} /> Notifica solo KO
                      </label>
                    </div>
                    <div className="catalog-row">
                      <label>A{draft.notificationMail || draft.notificationMailKo ? <abbr className="req" title="obbligatorio">*</abbr> : null}<input required={draft.notificationMail || draft.notificationMailKo} maxLength={256} title="Per più indirizzi usare la virgola come separatore." value={draft.mailTo ?? ""} onChange={(event) => setDraft({ ...draft, mailTo: event.target.value })} /></label>
                      <label>Ccn<input maxLength={100} value={draft.mailCcn ?? ""} onChange={(event) => setDraft({ ...draft, mailCcn: event.target.value })} /></label>
                      <label>Bcn<input maxLength={100} value={draft.mailBcn ?? ""} onChange={(event) => setDraft({ ...draft, mailBcn: event.target.value })} /></label>
                    </div>
                    <label>Oggetto{draft.notificationMail || draft.notificationMailKo ? <abbr className="req" title="obbligatorio">*</abbr> : null}<input required={draft.notificationMail || draft.notificationMailKo} maxLength={256} value={draft.mailSubject ?? ""} onChange={(event) => setDraft({ ...draft, mailSubject: event.target.value })} /></label>
                    <label>Corpo{draft.notificationMail || draft.notificationMailKo ? <abbr className="req" title="obbligatorio">*</abbr> : null}<textarea required={draft.notificationMail || draft.notificationMailKo} maxLength={500} rows={3} value={draft.mailBody ?? ""} onChange={(event) => setDraft({ ...draft, mailBody: event.target.value })} /></label>
                  </fieldset>
                ) : null}
                {step === 1 ? (
                  <ScheduleForm schedule={draft.schedule} disabled={operatorOnly || !draft.scheduled} onChange={(schedule) => setDraft({ ...draft, schedule })} />
                ) : null}
                {step === 2 ? (
                  <>
                    <p className="flow-data-banner">{operatorOnly ? "Puoi modificare solo la mailing list dei destinatari dei flow data classificati come estrazione." : "Aggiungere un flow Data specificando la metodologia di collegamento e uno Schema."}</p>
                    <FlowDataForm
                      rows={draft.flowData}
                      rx={Boolean(rx)}
                      mailOnly={operatorOnly}
                      options={options}
                      schemas={schemas.state.status === "ready" ? schemas.state.items : []}
                      outputs={outputs.state.status === "ready" ? outputs.state.items : []}
                      onEdit={(index) => setDataEditor({ index, row: { ...draft.flowData[index] } })}
                      onClone={(index) => {
                        if (!window.confirm("Clonare il flow data selezionato?")) return;
                        const source = draft.flowData[index];
                        const progressive = draft.flowData.reduce((max, item) => Math.max(max, item.progressive ?? 0), 0) + 1;
                        const description = `${(source.description ?? "").trim() || "Copia"} copia`.slice(0, 1020);
                        const keepsPassword = Boolean(source.hasPassword && !source.clearPassword && !source.password);
                        commitFlowData([
                          ...draft.flowData,
                          {
                            ...source,
                            id: null,
                            description,
                            progressive,
                            password: source.password ?? "",
                            clearPassword: false,
                            hasPassword: keepsPassword || Boolean(source.password),
                            copyPasswordFromId: keepsPassword ? source.id : null,
                          },
                        ]);
                      }}
                      onRemove={(index) => {
                        if (window.confirm("Rimuovere il flow data selezionato?")) {
                          commitFlowData(draft.flowData.filter((_, itemIndex) => itemIndex !== index));
                        }
                      }}
                    />
                    {operatorOnly ? null : <div className="dialog-actions">
                      <button
                        type="button"
                        className="button button-quiet"
                        onClick={() => {
                          const row = { ...emptyData(), progressive: draft.flowData.length + 1 };
                          setDataEditor({ index: null, row });
                        }}
                      >
                        Nuovo flow data
                      </button>
                    </div>}
                  </>
                ) : null}
                {step === 3 ? (
                  <MappingPanel
                    saved={editingId !== null}
                    locked={operatorOnly}
                    views={mapping}
                    onMessage={setMessage}
                    onReload={async () => {
                      if (!editingId) return;
                      setMapping(await apiGet(`/api/flows/${editingId}/mapping`));
                    }}
                    onAdd={async (flowDataId, schemaFieldId) => {
                      if (!editingId) return;
                      const query = schemaFieldId ? `?schemaFieldId=${schemaFieldId}` : "";
                      await apiSend(`/api/flows/${editingId}/flow-data/${flowDataId}/add-output${query}`, { method: "POST" });
                      setMapping(await apiGet(`/api/flows/${editingId}/mapping`));
                    }}
                    onSave={async (flowDataId, row, outputName, fixedValue) => {
                      if (!editingId) return;
                      await apiSend(`/api/flows/${editingId}/flow-data/${flowDataId}/mapping`, {
                        method: "PUT",
                        body: JSON.stringify({ flowOutputId: row.id, schemaFieldId: row.schemaFieldId, position: row.position, outputName, fixedValue }),
                      });
                      setMapping(await apiGet(`/api/flows/${editingId}/mapping`));
                    }}
                    onRemove={async (flowDataId, flowOutputId) => {
                      if (!editingId) return;
                      await apiSend(`/api/flows/${editingId}/flow-data/${flowDataId}/mapping/${flowOutputId}`, { method: "DELETE" });
                      setMapping(await apiGet(`/api/flows/${editingId}/mapping`));
                    }}
                    onReorder={async (flowDataId, ids) => {
                      if (!editingId) return;
                      await apiSend(`/api/flows/${editingId}/flow-data/${flowDataId}/mapping/order`, {
                        method: "PUT",
                        body: JSON.stringify({ ids }),
                      });
                      setMapping(await apiGet(`/api/flows/${editingId}/mapping`));
                    }}
                  />
                ) : null}
                {step === 4 ? (
                  <div className="catalog-form">
                    <p className="flow-test-banner">Test per verificare la corretta configurazione del flusso.</p>
                    <div className="flow-test-layout">
                      <fieldset className="flow-test-actions" disabled={operatorOnly || draft.active || !draft.isTest || !editingId || !allowRealExecution}>
                        {rx ? (
                          <>
                            <button type="button" className="button button-quiet flow-test-run" onClick={() => void run(1)}>Test gateway</button>
                            <button type="button" className="button button-quiet flow-test-run" onClick={() => void run(2)}>Anteprima</button>
                            <label>
                              Passo host
                              <select value={hostStep} onChange={(event) => setHostStep(Number(event.target.value))}>
                                {hostSteps.map((item) => (
                                  <option key={item.id} value={item.id}>{item.label}</option>
                                ))}
                              </select>
                            </label>
                          </>
                        ) : tx ? (
                          <>
                            <button type="button" className="button button-quiet" onClick={() => void run(5)}>Test connessione</button>
                            <button type="button" className="button button-quiet" onClick={() => void run(4)}>Test trasmissione</button>
                          </>
                        ) : (
                          <p>Scegliere la direzione del flusso.</p>
                        )}
                      </fieldset>
                      <table className="catalog-grid">
                        <caption>Esiti</caption>
                        <thead>
                          <tr>
                            <th>Ora</th>
                            <th>Sorgente</th>
                            <th>Codice</th>
                            <th>Errore</th>
                          </tr>
                        </thead>
                        <tbody>
                          {testLog.length === 0 ? (
                            <tr>
                              <td colSpan={4}>Nessun esito.</td>
                            </tr>
                          ) : testLog.map((row) => (
                            <tr key={row.id}>
                              <td>{row.time}</td>
                              <td>{row.source}</td>
                              <td>{row.code}</td>
                              <td>{row.error}</td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </div>
                ) : null}
                {step === 5 && editingId ? <DocumentsPanel flowId={editingId} locked={operatorOnly} documents={documents} onChange={setDocuments} onMessage={setMessage} /> : null}
                {step === 5 && !editingId ? <p>Salva il flusso prima di allegare un file.</p> : null}
              </div>
            </div>
            <div className="dialog-actions flow-dialog-bottom">
              <div className="flow-dialog-nav">
                <button type="button" className="button button-quiet" disabled={!steps.some((_, index) => index < step && tabOpen(index))} onClick={() => {
                  for (let index = step - 1; index >= 0; index -= 1) {
                    if (tabOpen(index)) {
                      setStep(index);
                      return;
                    }
                  }
                }}>
                  Precedente
                </button>
                <button type="button" className="button button-quiet" disabled={!steps.some((_, index) => index > step && tabOpen(index))} onClick={() => {
                  for (let index = step + 1; index < steps.length; index += 1) {
                    if (tabOpen(index)) {
                      setStep(index);
                      return;
                    }
                  }
                }}>
                  Successivo
                </button>
              </div>
              <div className="flow-dialog-footer">
                <input
                  ref={testFileRef}
                  type="file"
                  hidden
                  onChange={(event) => {
                    const file = event.target.files?.[0] ?? null;
                    setTestFile(file);
                    if (file) {
                      setTestLog((rows) => [{ id: crypto.randomUUID(), time: new Date().toLocaleString(), source: `Upload file: ${file.name}`, code: "1", error: "" }, ...rows]);
                    }
                  }}
                />
                <button type="button" className="button button-quiet" disabled={operatorOnly || !rx || !editingId || !draft.isTest || draft.active || !allowRealExecution} onClick={() => testFileRef.current?.click()}>
                  Upload file
                </button>
                <button type="button" className={draft.isTest ? "button button-quiet flow-flag is-on" : "button button-quiet flow-flag"} disabled={operatorOnly || !editingId || pending} onClick={() => void flipTest()}>
                  <span className="flow-flag-dot" aria-hidden="true" />
                  {draft.isTest ? "Test ON" : "Test OFF"}
                </button>
                <button type="button" className={draft.active ? "button button-quiet flow-flag is-on" : "button button-quiet flow-flag"} disabled={operatorOnly || !editingId || pending || (!draft.active && !allowRealExecution)} onClick={() => void toggleActive()}>
                  <span className="flow-flag-dot" aria-hidden="true" />
                  {draft.active ? "Attivo" : "Disattivo"}
                </button>
                <button
                  type="button"
                  className="button button-quiet"
                  onClick={() => {
                    dialogRef.current?.close();
                    setDraft(null);
                    setEditingId(null);
                    setDataEditor(null);
                    setTitle("Flussi");
                  }}
                >
                  Annulla
                </button>
                {missingGeneral(draft).length > 0 ? <p className="flow-save-hint">Per salvare mancano: {missingGeneral(draft).join(", ")}.</p> : null}
                <button className="button" type="submit" disabled={operatorOnly || pending || !generalReady(draft)}>Salva</button>
              </div>
            </div>
          </form>
        ) : null}
      </dialog>
      <FlowDataDialog
        open={dataEditor !== null}
        creating={dataEditor === null || dataEditor.index === null}
        rx={Boolean(rx)}
        row={dataEditor?.row ?? emptyData()}
        options={options}
        schemas={schemas.state.status === "ready" ? schemas.state.items : []}
        outputs={outputs.state.status === "ready" ? outputs.state.items : []}
        mailOnly={operatorOnly}
        flowId={draft && !draft.clearOracleConnectionString ? editingId : null}
        plantId={draft?.plantId ?? null}
        connectionString={draft?.oracleConnectionString ?? ""}
        onChange={(row) => setDataEditor((current) => (current ? { ...current, row } : current))}
        onClose={() => setDataEditor(null)}
        onSave={(row) => {
          if (!draft) return;
          const index = dataEditor?.index ?? null;
          const flowData = draft.flowData.slice();
          if (index === null) flowData.push(row);
          else flowData[index] = row;
          commitFlowData(flowData);
          setDataEditor(null);
        }}
      />
      {cloneOf ? (
        <CloneDialog
          companies={options?.companies ?? []}
          plants={options?.plants ?? []}
          actors={options?.actors ?? []}
          documents={options?.docTypes ?? []}
          onClose={() => setCloneOf(null)}
          onClone={async (body) => {
            await apiSend(`/api/flows/${cloneOf}/clone`, { method: "POST", body: JSON.stringify(body) });
            setCloneOf(null);
            list.reload();
          }}
        />
      ) : null}
    </section>
  );

  async function testOracle() {
    if (!draft) return;
    setPending(true);
    setMessage(null);
    try {
      const result = await apiSend<{ reachable: boolean; message: string }>("/api/flows/connection-test", {
        method: "POST",
        body: JSON.stringify({ flowId: editingId, plantId: draft.plantId, connectionString: draft.oracleConnectionString }),
      });
      setMessage(result.message);
    } catch (error) {
      setMessage(error instanceof ApiError ? error.message : "Connessione non riuscita.");
    } finally {
      setPending(false);
    }
  }

  async function run(buttonId: number) {
    if (!editingId || !draft || draft.active || !draft.isTest || !allowRealExecution) return;
    try {
      const result = await apiSend<{ label: string; ok: boolean; message: string }>(`/api/flows/${editingId}/run-test`, {
        method: "POST",
        body: JSON.stringify({ buttonId, hostStep: rx ? hostStep : null }),
      });
      const error = result.ok ? "" : result.message;
      let source = result.ok ? `${result.label}: ${result.message}` : result.label;
      if (buttonId === 2 && testFile) {
        const text = await testFile.text();
        const lines = text.split(/\r?\n/).filter((line) => line.length > 0).length;
        source = `${result.label}: ${testFile.name}, ${lines} righe. ${result.ok ? result.message : ""}`.trim();
      }

      setTestLog((rows) => [{ id: crypto.randomUUID(), time: new Date().toLocaleString(), source, code: result.ok ? "1" : "0", error }, ...rows]);
    } catch (error) {
      const message = error instanceof ApiError ? error.message : "Prova non riuscita.";
      setMessage(message);
      setTestLog((rows) => [{ id: crypto.randomUUID(), time: new Date().toLocaleString(), source: "Prova", code: "0", error: message }, ...rows]);
    }
  }

  async function flipTest() {
    if (!editingId || !draft) return;
    const next = !draft.isTest;
    try {
      await apiSend(`/api/flows/${editingId}/test`, { method: "POST", body: JSON.stringify({ test: next }) });
      setDraft({ ...draft, isTest: next });
      list.reload();
    } catch (error) {
      setMessage(error instanceof ApiError ? error.message : "Aggiornamento del test non riuscito.");
    }
  }

  async function toggleActive() {
    if (!editingId || !draft) return;
    const next = !draft.active;
    if (next && !allowRealExecution) {
      setMessage("Esecuzione reale disabilitata.");
      return;
    }
    try {
      await apiSend(`/api/flows/${editingId}/active`, { method: "POST", body: JSON.stringify({ active: next }) });
      setDraft({ ...draft, active: next });
      list.reload();
    } catch (error) {
      setMessage(error instanceof ApiError ? error.message : "Aggiornamento dello stato non riuscito.");
    }
  }

  function toggleSelected(id: number) {
    setSelectedIds((current) => (current.includes(id) ? current.filter((item) => item !== id) : [...current, id]));
  }

  function togglePage(ids: number[], on: boolean) {
    setSelectedIds((current) => (on ? [...new Set([...current, ...ids])] : current.filter((id) => !ids.includes(id))));
  }

  async function removeSelected() {
    const chosen = rows.filter((item) => selectedIds.includes(item.id));
    if (chosen.length === 0) {
      setNotice("Nessun elemento selezionato.");
      return;
    }
    const prompt =
      chosen.length === 1
        ? `Eliminare il flusso «${chosen[0].description?.trim() || `id ${chosen[0].id}`}» (id ${chosen[0].id})?`
        : `Eliminare ${chosen.length} flussi?\n${chosen.map((row) => `• ${row.description?.trim() || `id ${row.id}`} (id ${row.id})`).join("\n")}`;
    if (!window.confirm(prompt)) return;
    setNotice(null);
    const failed: number[] = [];
    let error: unknown = null;
    for (const row of chosen) {
      try {
        await apiSend(`/api/flows/${row.id}`, { method: "DELETE" });
      } catch (caught) {
        failed.push(row.id);
        error ??= caught;
      }
    }
    setSelectedIds(failed);
    list.reload();
    if (error) setNotice(error instanceof ApiError ? error.message : "L'operazione non è riuscita.");
  }
}

function IconAction({ label, icon, onClick }: { label: string; icon: "clone" | "delete" | "active"; onClick: () => void }) {
  return (
    <button type="button" className="row-action" aria-label={label} onClick={onClick}>
      {icon === "clone" ? (
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <rect x="8" y="8" width="12" height="12" rx="1.5" />
          <path d="M16 8V5.5A1.5 1.5 0 0 0 14.5 4H5.5A1.5 1.5 0 0 0 4 5.5v9A1.5 1.5 0 0 0 5.5 16H8" />
        </svg>
      ) : icon === "active" ? (
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path d="M12 3v6" />
          <path d="M7.5 6.2a7 7 0 1 0 9 0" />
        </svg>
      ) : (
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path d="M4 7h16" />
          <path d="M9 7V5h6v2" />
          <path d="M7 7l1 12h8l1-12" />
        </svg>
      )}
      <span className="row-tip" aria-hidden="true">
        {label}
      </span>
    </button>
  );
}

function SearchSelect({
  label,
  value,
  options,
  onChange,
  disabled = false,
  required = false,
  emptyLabel = "Scegli",
  floating = false,
}: {
  label?: ReactNode;
  value: number | null;
  options: { id: number; label: string }[];
  onChange: (value: number | null) => void;
  disabled?: boolean;
  required?: boolean;
  emptyLabel?: string;
  floating?: boolean;
}) {
  const [text, setText] = useState("");
  const [open, setOpen] = useState(false);
  const [box, setBox] = useState<{ top: number; left: number; width: number } | null>(null);
  const rootRef = useRef<HTMLDivElement>(null);
  const listRef = useRef<HTMLUListElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const selected = options.find((item) => item.id === value) ?? null;
  const needle = text.trim().toLowerCase();
  const visible = options.filter((item) => item.label.toLowerCase().includes(needle));

  useLayoutEffect(() => {
    if (!open || !floating) return;
    const list = listRef.current;
    if (list && !list.matches(":popover-open")) list.showPopover();
    function place() {
      const element = inputRef.current;
      if (!element) return;
      const rect = element.getBoundingClientRect();
      const next = { top: rect.bottom + 4, left: rect.left, width: Math.max(rect.width, 220) };
      setBox((current) => (current && current.top === next.top && current.left === next.left && current.width === next.width ? current : next));
    }
    place();
    window.addEventListener("scroll", place, true);
    window.addEventListener("resize", place);
    return () => {
      window.removeEventListener("scroll", place, true);
      window.removeEventListener("resize", place);
      if (list?.matches(":popover-open")) list.hidePopover();
    };
  }, [open, floating]);

  useEffect(() => {
    if (!open) return;
    function onPointer(event: PointerEvent) {
      const target = event.target as Node;
      if (rootRef.current?.contains(target) || listRef.current?.contains(target)) return;
      setOpen(false);
    }
    document.addEventListener("pointerdown", onPointer);
    return () => document.removeEventListener("pointerdown", onPointer);
  }, [open]);

  const input = (
    <>
      {required ? <input className="visually-hidden" tabIndex={-1} required value={value ?? ""} onChange={() => undefined} /> : null}
      <input
        ref={inputRef}
        role="combobox"
        aria-expanded={open}
        aria-autocomplete="list"
        autoComplete="off"
        disabled={disabled}
        placeholder="Cerca"
        value={open ? text : selected?.label ?? ""}
        onFocus={() => {
          if (disabled) return;
          setText("");
          setOpen(true);
        }}
        onChange={(event) => {
          if (disabled) return;
          setText(event.target.value);
          setOpen(true);
        }}
        onKeyDown={(event) => {
          if (event.key === "Escape") setOpen(false);
          if (event.key === "Enter" && open) {
            event.preventDefault();
            const match = visible[0];
            if (match) {
              onChange(match.id);
              setOpen(false);
            }
          }
        }}
      />
    </>
  );

  const list = open && !disabled ? (
    <ul
      ref={listRef}
      className="flow-search-list"
      role="listbox"
      popover={floating ? "manual" : undefined}
      style={floating ? { position: "fixed", top: box?.top ?? 0, left: box?.left ?? 0, width: box?.width ?? 220, right: "auto", bottom: "auto", margin: 0, zIndex: 30, visibility: box ? "visible" : "hidden" } : undefined}
    >
      <li>
        <button type="button" onMouseDown={(event) => event.preventDefault()} onClick={() => { onChange(null); setOpen(false); }}>
          {emptyLabel.trim() === "" ? "\u00a0" : emptyLabel}
        </button>
      </li>
      {visible.length === 0 ? <li className="flow-search-empty">Nessun risultato</li> : visible.map((item) => (
        <li key={item.id}>
          <button
            type="button"
            role="option"
            aria-selected={item.id === value}
            onMouseDown={(event) => event.preventDefault()}
            onClick={() => {
              onChange(item.id);
              setOpen(false);
            }}
          >
            {item.label}
          </button>
        </li>
      ))}
    </ul>
  ) : null;

  return (
    <div className="flow-search-select" ref={rootRef} style={floating ? { width: "100%" } : undefined}>
      {label ? <label>{label}{required ? <abbr className="req" title="obbligatorio">*</abbr> : null}{input}</label> : input}
      {floating ? (list ? createPortal(list, inputRef.current?.closest("dialog") ?? document.body) : null) : list}
    </div>
  );
}

function Select({ label, value, options, onChange, disabled = false }: { label: string; value: number | null; options: { id: number; label: string }[]; onChange: (value: number | null) => void; disabled?: boolean }) {
  return (
    <label>
      {label} <abbr className="req" title="obbligatorio">*</abbr>
      <select required={!disabled} disabled={disabled} value={value ?? ""} onChange={(event) => onChange(event.target.value ? Number(event.target.value) : null)}>
        <option value="">Scegli</option>
        {options.map((item) => (
          <option key={item.id} value={item.id}>{item.label}</option>
        ))}
      </select>
    </label>
  );
}

function ScheduleForm({ schedule, disabled, onChange }: { schedule: Schedule; disabled: boolean; onChange: (schedule: Schedule) => void }) {
  const days = [
    ["monday", "Lunedì"],
    ["tuesday", "Martedì"],
    ["wednesday", "Mercoledì"],
    ["thursday", "Giovedì"],
    ["friday", "Venerdì"],
    ["saturday", "Sabato"],
    ["sunday", "Domenica"],
  ] as const;
  const positions = [
    [1, "primo"],
    [2, "secondo"],
    [4, "terzo"],
    [8, "quarto"],
    [16, "ultimo"],
  ] as const;
  const namedDays = [
    [2, "lunedì"],
    [3, "martedì"],
    [4, "mercoledì"],
    [5, "giovedì"],
    [6, "venerdì"],
    [7, "sabato"],
    [1, "domenica"],
    [8, "giorno"],
    [9, "giorno lavorativo"],
  ] as const;
  const weekly = !disabled && schedule.occurs === 8;
  const monthly = !disabled && schedule.occurs === 16;
  const unit = disabled ? "-- --" : schedule.occurs === 8 ? "settimana/e" : schedule.occurs === 16 ? "mese/i" : "giorno/i";
  return (
    <div className="catalog-form">
      <label>
        Ricorrenza
        <select disabled={disabled} value={schedule.occurs} onChange={(event) => onChange({ ...schedule, occurs: Number(event.target.value) })}>
          <option value={4}>Giornaliera</option>
          <option value={8}>Settimanale</option>
          <option value={16}>Mensile</option>
        </select>
      </label>
      <label>
        Ogni
        <span>{unit}</span>
        <input type="number" min={1} disabled={disabled} value={schedule.recursEvery} onChange={(event) => onChange({ ...schedule, recursEvery: Number(event.target.value) })} />
      </label>
      <div className="catalog-row">
        {days.map(([key, label]) => (
          <label key={key}>
            <input type="checkbox" style={checkboxSize} disabled={!weekly} checked={schedule[key]} onChange={(event) => onChange({ ...schedule, [key]: event.target.checked })} /> {label}
          </label>
        ))}
      </div>
      <label>
        <input type="radio" disabled={!monthly} checked={schedule.monthlyKind !== "the"} onChange={() => onChange({ ...schedule, monthlyKind: "day" })} /> Giorno del mese
      </label>
      <label>
        Giorno
        <input type="number" min={1} disabled={!monthly || schedule.monthlyKind === "the"} value={schedule.dayNumber} onChange={(event) => onChange({ ...schedule, dayNumber: Number(event.target.value) })} />
      </label>
      <label>
        Ogni mesi
        <input type="number" min={1} disabled={!monthly || schedule.monthlyKind === "the"} value={schedule.monthNumber} onChange={(event) => onChange({ ...schedule, monthNumber: Number(event.target.value) })} />
      </label>
      <label>
        <input type="radio" disabled={!monthly} checked={schedule.monthlyKind === "the"} onChange={() => onChange({ ...schedule, monthlyKind: "the" })} /> Il
      </label>
      <label>
        Posizione
        <select disabled={!monthly || schedule.monthlyKind !== "the"} value={schedule.theInterval} onChange={(event) => onChange({ ...schedule, theInterval: Number(event.target.value) })}>
          {positions.map(([value, label]) => (
            <option key={value} value={value}>{label}</option>
          ))}
        </select>
      </label>
      <label>
        Giorno nominato
        <select disabled={!monthly || schedule.monthlyKind !== "the"} value={schedule.theDay} onChange={(event) => onChange({ ...schedule, theDay: Number(event.target.value) })}>
          {namedDays.map(([value, label]) => (
            <option key={value} value={value}>{label}</option>
          ))}
        </select>
      </label>
      <label>
        <input type="radio" disabled={disabled} checked={schedule.once} onChange={() => onChange({ ...schedule, once: true })} /> Una volta alle
      </label>
      <label>
        Ora
        <input type="time" step={1} disabled={disabled || !schedule.once} value={(schedule.onceAt ?? "").slice(0, 8)} onChange={(event) => onChange({ ...schedule, onceAt: event.target.value || null })} />
      </label>
      <label>
        <input type="radio" disabled={disabled} checked={!schedule.once} onChange={() => onChange({ ...schedule, once: false })} /> Ogni intervallo
      </label>
      <label>
        Dalle
        <input type="time" step={1} disabled={disabled || schedule.once} value={(schedule.startingAt ?? "").slice(0, 8)} onChange={(event) => onChange({ ...schedule, startingAt: event.target.value || null })} />
      </label>
      <label>
        Alle
        <input type="time" step={1} disabled={disabled || schedule.once} value={(schedule.endingAt ?? "").slice(0, 8)} onChange={(event) => onChange({ ...schedule, endingAt: event.target.value || null })} />
      </label>
      <label>
        Unità
        <select disabled={disabled || schedule.once} value={schedule.subdayType ?? ""} onChange={(event) => onChange({ ...schedule, subdayType: event.target.value === "" ? null : Number(event.target.value) })}>
          <option value=""> </option>
          <option value={8}>ore</option>
          <option value={4}>minuti</option>
          <option value={2}>secondi</option>
        </select>
      </label>
      <label>
        Intervallo
        <input type="number" min={1} disabled={disabled || schedule.once} value={schedule.subdayInterval ?? 1} onChange={(event) => onChange({ ...schedule, subdayInterval: Number(event.target.value) })} />
      </label>
      <label>
        Data inizio
        <input type="date" disabled={disabled} value={schedule.startDate ?? ""} onChange={(event) => onChange({ ...schedule, startDate: event.target.value })} />
      </label>
      <label>
        <input type="checkbox" style={checkboxSize} disabled={disabled} checked={schedule.noEndDate} onChange={(event) => onChange({ ...schedule, noEndDate: event.target.checked })} /> Senza data fine
      </label>
      <label>
        Data fine
        <input type="date" disabled={disabled || schedule.noEndDate} value={schedule.endDate ?? ""} onChange={(event) => onChange({ ...schedule, endDate: event.target.value })} />
      </label>
    </div>
  );
}

function FlowBool({ checked, disabled, onChange }: { checked: boolean; disabled?: boolean; onChange: (checked: boolean) => void }) {
  const choice = (value: boolean, label: string) => (
    <button
      type="button"
      disabled={disabled}
      aria-pressed={checked === value}
      onMouseDown={(event) => event.preventDefault()}
      onClick={() => onChange(value)}
      style={{
        width: "auto",
        minHeight: 0,
        padding: "0.28rem 0.7rem",
        border: 0,
        background: checked === value ? (value ? "#1f7a3a" : "#5c6b82") : "transparent",
        color: checked === value ? "#fff" : "#5c6b82",
        font: "inherit",
        fontSize: "0.82rem",
        fontWeight: 650,
        lineHeight: 1.2,
        cursor: disabled ? "default" : "pointer",
        opacity: disabled ? 0.5 : 1,
      }}
    >
      {label}
    </button>
  );
  return (
    <div role="group" aria-label={checked ? "Sì" : "No"} style={{ display: "inline-flex", width: "auto", border: "1px solid #c5d8f2", borderRadius: "999px", overflow: "hidden", background: "#fff" }}>
      {choice(true, "Sì")}
      {choice(false, "No")}
    </div>
  );
}

type FlowDataIssue = { field: string; message: string };

function flowDataText(value: string | null | undefined) {
  return value?.trim() ?? "";
}

function flowDataIssues(row: FlowData, rx: boolean): FlowDataIssue[] {
  const issues: FlowDataIssue[] = [];
  const add = (field: string, message: string) => issues.push({ field, message });
  const requireText = (field: string, text: string | null | undefined, max: number, required: string, tooLong: string) => {
    const current = flowDataText(text);
    if (!current) add(field, required);
    else if (current.length > max) add(field, tooLong);
  };
  const optionalText = (field: string, text: string | null | undefined, max: number, tooLong: string) => {
    if (flowDataText(text).length > max) add(field, tooLong);
  };
  requireText("description", row.description, 1020, "La descrizione del flow data è obbligatoria.", "La descrizione del flow data supera i 1020 caratteri.");
  if (row.schemaId === null) add("schemaId", "Lo schema è obbligatorio.");
  requireText("keyFile", row.keyFile, 800, "Il key file è obbligatorio.", "Il key file supera gli 800 caratteri.");
  requireText("hostProcedure", row.hostProcedure, 200, "La host procedure è obbligatoria.", "La host procedure supera i 200 caratteri.");
  optionalText("mailInfoProcedure", row.mailInfoProcedure, 400, "La host procedure per la mail supera i 400 caratteri.");
  optionalText("note", row.note, 2000, "La nota supera i 2000 caratteri.");
  optionalText("trafficLight", row.trafficLight, 80, "Il semaforo supera gli 80 caratteri.");
  optionalText("mailCcn", row.mailCcn, 400, "Il campo ccn supera i 400 caratteri.");
  optionalText("mailBcn", row.mailBcn, 400, "Il campo bcn supera i 400 caratteri.");
  optionalText("mailBody", row.mailBody, 2000, "Il corpo supera i 2000 caratteri.");
  const channel = row.transferTypeId;
  const knownChannel = channel === 1 || channel === 2 || channel === 3 || channel === 4 || channel === 5;
  if (rx) {
    if (!knownChannel) add("transferTypeId", "Il tipo trasferimento è obbligatorio.");
    if (row.errorTypeId !== 1 && row.errorTypeId !== 2) add("errorTypeId", "Il tipo errore è obbligatorio in ricezione.");
    if (row.checkHost) requireText("checkHostProcedure", row.checkHostProcedure, 200, "La check host procedure è obbligatoria.", "La check host procedure supera i 200 caratteri.");
    else optionalText("checkHostProcedure", row.checkHostProcedure, 200, "La check host procedure supera i 200 caratteri.");
    requireText("destination", row.destination, 400, "La destinazione è obbligatoria in ricezione.", "La destinazione supera i 400 caratteri.");
  } else {
    if (channel === null || channel === 5) add("transferTypeId", "Il tipo destinazione è obbligatorio.");
    if (row.fileEncode !== 0 && row.fileEncode !== 1) add("fileEncode", "Il formato file è obbligatorio in trasmissione.");
    optionalText("checkHostProcedure", row.checkHostProcedure, 200, "La check host procedure supera i 200 caratteri.");
    optionalText("destination", row.destination, 400, "La destinazione supera i 400 caratteri.");
  }
  if (!rx && channel === 3) {
    requireText("mailTo", row.mailTo, 3800, "Il destinatario della consegna è obbligatorio.", "Il destinatario supera i 3800 caratteri.");
    requireText("mailSubject", row.mailSubject, 1024, "L'oggetto della consegna è obbligatorio.", "L'oggetto supera i 1024 caratteri.");
  } else {
    optionalText("mailTo", row.mailTo, 3800, "Il destinatario supera i 3800 caratteri.");
    optionalText("mailSubject", row.mailSubject, 1024, "L'oggetto supera i 1024 caratteri.");
  }
  const needs = channelFields(channel);
  const source = needs.source;
  const path = needs.path;
  if (source) requireText("sourceName", row.sourceName, 1000, "La sorgente è obbligatoria.", "La sorgente supera i 1000 caratteri.");
  else optionalText("sourceName", row.sourceName, 1000, "La sorgente supera i 1000 caratteri.");
  if (path) requireText("sourcePath", row.sourcePath, 1000, "Il percorso sorgente è obbligatorio.", "Il percorso sorgente supera i 1000 caratteri.");
  else optionalText("sourcePath", row.sourcePath, 1000, "Il percorso sorgente supera i 1000 caratteri.");
  if (source) requireText("sourceUsername", row.sourceUsername, 320, "L'utente del canale è obbligatorio.", "L'utente supera i 320 caratteri.");
  else optionalText("sourceUsername", row.sourceUsername, 320, "L'utente supera i 320 caratteri.");
  const passwordKept = row.hasPassword && !row.clearPassword && (row.password === null || row.password === "");
  if (source && !passwordKept && (row.password === null || row.password === "")) add("password", "La password del canale è obbligatoria.");
  else if ((row.password?.length ?? 0) > 320) add("password", "La password supera i 320 caratteri.");
  return issues;
}

function FlowDataForm({
  rows,
  rx,
  mailOnly,
  options,
  schemas,
  outputs,
  onEdit,
  onClone,
  onRemove,
}: {
  rows: FlowData[];
  rx: boolean;
  mailOnly: boolean;
  options: CatalogLookups | null;
  schemas: FlowSchema[];
  outputs: { id: number; description: string | null }[];
  onEdit: (index: number) => void;
  onClone: (index: number) => void;
  onRemove: (index: number) => void;
}) {
  const text = (value: string | number | null | undefined) => (value === null || value === undefined || value === "" ? "" : String(value));
  const yesNo = (value: boolean) => (value ? "Sì" : "No");
  const optionLabel = (items: { id: number; label?: string | null; description?: string | null }[] | undefined, id: number | null | undefined, withId = false) => {
    if (id === null || id === undefined) return "";
    const item = items?.find((entry) => entry.id === id);
    if (!item) return String(id);
    const name = item.label ?? item.description ?? "";
    return withId ? `${item.id} ${name}`.trim() : name || String(item.id);
  };
  const nd = options?.transferTypes.find((item) => item.hidden || item.id === 5);
  return (
    <div style={{ overflowX: "auto", overflowY: "hidden", maxWidth: "100%" }}>
      <table className="catalog-grid" style={{ width: "max-content", minWidth: "100%" }}>
        <thead>
          <tr>
            {["Azioni", "Descrizione", "Progressivo", "Schema", "Estrazione", "Tipo errore", "File unico", "Intestazione multipla", "Obbligatorio", "Key file", "Host procedure", "Host procedure per la mail", "Tipo trasferimento", "Tipo destinazione", "Controllo host", "Procedura di controllo", "Destinazione", "Semaforo", "Rimuovi file non conformi", "Output", "Ultimo campo variabile", "Codifica", "Accodamento", "File vuoto", "Sorgente", "Percorso", "Utente", "Password", "Mail consegna", "Ccn consegna", "Bcn consegna", "Oggetto consegna", "Corpo", "Nota"].map((label) => (
              <th key={label} scope="col">{label}</th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row, index) => (
            <tr key={index}>
              <td>
                <div style={{ display: "flex", gap: "0.45rem" }}>
                  <RowAction label={mailOnly ? (row.extraction ? "Destinatari" : "Dettaglio") : "Modifica"} icon="edit" onClick={() => onEdit(index)} />
                  {mailOnly ? null : <IconAction label="Clona" icon="clone" onClick={() => onClone(index)} />}
                  {mailOnly ? null : <IconAction label="Rimuovi" icon="delete" onClick={() => onRemove(index)} />}
                </div>
              </td>
              <td>{text(row.description)}</td>
              <td>{text(row.progressive ?? index + 1)}</td>
              <td>{optionLabel(schemas, row.schemaId, true)}</td>
              <td>{yesNo(row.extraction)}</td>
              <td>{optionLabel(options?.errorTypes, row.errorTypeId)}</td>
              <td>{yesNo(row.fileUnique)}</td>
              <td>{yesNo(row.multiHeader)}</td>
              <td>{yesNo(row.required)}</td>
              <td>{text(row.keyFile)}</td>
              <td>{text(row.hostProcedure)}</td>
              <td>{text(row.mailInfoProcedure)}</td>
              <td>{optionLabel(options?.transferTypes, rx ? row.transferTypeId : nd?.id)}</td>
              <td>{optionLabel(options?.transferTypes, rx ? nd?.id : row.transferTypeId)}</td>
              <td>{yesNo(row.checkHost)}</td>
              <td>{text(row.checkHostProcedure)}</td>
              <td>{text(row.destination)}</td>
              <td>{text(row.trafficLight)}</td>
              <td>{yesNo(row.removeNonCompliant)}</td>
              <td>{optionLabel(outputs, row.outputId, true)}</td>
              <td>{yesNo(row.lastFieldVariable)}</td>
              <td>{optionLabel(options?.fileEncodings, row.fileEncode)}</td>
              <td>{row.fileAppend === 0 ? "0" : optionLabel(options?.fileAppendModes, row.fileAppend)}</td>
              <td>{yesNo(row.acceptEmptyFile)}</td>
              <td>{text(row.sourceName)}</td>
              <td>{text(row.sourcePath)}</td>
              <td>{text(row.sourceUsername)}</td>
              <td>{row.hasPassword || row.password ? "Valorizzata" : "Vuota"}</td>
              <td>{text(row.mailTo)}</td>
              <td>{text(row.mailCcn)}</td>
              <td>{text(row.mailBcn)}</td>
              <td>{text(row.mailSubject)}</td>
              <td>{text(row.mailBody)}</td>
              <td>{text(row.note)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function reqMark(on: boolean) {
  return on ? <abbr className="req" title="obbligatorio">*</abbr> : null;
}

function FlowDataDialog({
  open,
  creating,
  rx,
  mailOnly,
  row,
  options,
  schemas,
  outputs,
  flowId,
  plantId,
  connectionString,
  onChange,
  onClose,
  onSave,
}: {
  open: boolean;
  creating: boolean;
  rx: boolean;
  mailOnly: boolean;
  row: FlowData;
  options: CatalogLookups | null;
  schemas: FlowSchema[];
  outputs: { id: number; description: string | null }[];
  flowId: number | null;
  plantId: number | null;
  connectionString: string;
  onChange: (row: FlowData) => void;
  onClose: () => void;
  onSave: (row: FlowData) => void;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [tab, setTab] = useState(0);
  const [attempted, setAttempted] = useState(false);
  const [hostProcedures, setHostProcedures] = useState<string[]>([]);
  const [hostLoading, setHostLoading] = useState(false);
  const [hostMessage, setHostMessage] = useState<string | null>(null);
  const issues = (mailOnly ? flowDataIssues(row, rx).filter((issue) => issue.field === "mailTo") : flowDataIssues(row, rx));
  const excel = excelSchema(schemas, row.schemaId);
  const lock = { border: 0, margin: 0, padding: 0, minInlineSize: 0 } as const;
  const invalid = (field: string) => attempted && issues.some((issue) => issue.field === field);
  const channels = (options?.transferTypes ?? []).filter((item) => !item.hidden && item.id !== 5);
  const nd = options?.transferTypes.find((item) => item.hidden || item.id === 5) ?? { id: 5, label: "ND" };
  const transferOptions = rx ? [...channels, nd] : channels;
  const schemaOptions = schemas.map((item) => ({ id: item.id, label: `${item.id} ${item.description ?? ""}`.trim() }));
  const outputOptions = outputs.map((item) => ({ id: item.id, label: `${item.id} ${item.description ?? ""}`.trim() }));
  const channel = row.transferTypeId;
  const needs = channelFields(channel);
  const source = needs.source;
  const path = needs.path;
  const passwordKept = row.hasPassword && !row.clearPassword && (row.password === null || row.password === "");
  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (open && !dialog.open) dialog.showModal();
    if (!open && dialog.open) dialog.close();
    setTab(0);
    setAttempted(false);
  }, [open]);
  useEffect(() => {
    if (!open || mailOnly) return;
    const controller = new AbortController();
    setHostLoading(true);
    setHostMessage(null);
    setHostProcedures([]);
    apiSend<{ reachable: boolean; message: string; names: string[] }>("/api/flows/host-procedures", {
      method: "POST",
      signal: controller.signal,
      body: JSON.stringify({
        flowId,
        plantId,
        connectionString: connectionString.trim() ? connectionString : null,
      }),
    })
      .then((result) => {
        setHostProcedures(result.names ?? []);
        setHostMessage(result.reachable ? result.message || null : result.message || "Procedure non disponibili.");
      })
      .catch((error: unknown) => {
        if (error instanceof DOMException && error.name === "AbortError") return;
        setHostProcedures([]);
        setHostMessage(error instanceof ApiError ? error.message : "Procedure non disponibili.");
      })
      .finally(() => {
        if (!controller.signal.aborted) setHostLoading(false);
      });
    return () => controller.abort();
  }, [open, mailOnly, flowId, plantId, connectionString]);
  const currentHost = row.hostProcedure ?? "";
  const hostOptions = currentHost && !hostProcedures.includes(currentHost) ? [currentHost, ...hostProcedures] : hostProcedures;
  return (
    <dialog
      ref={dialogRef}
      className="record-dialog catalog-dialog flow-dialog"
      aria-labelledby="flow-data-title"
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
    >
      <form
        className="catalog-form"
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          event.stopPropagation();
          if (mailOnly && !row.extraction) return;
          if (issues.length > 0) {
            setAttempted(true);
            const onChannel = ["transferTypeId", "checkHostProcedure", "destination", "fileEncode", "mailTo", "mailSubject", "sourceName", "sourcePath", "sourceUsername", "password"];
            setTab(onChannel.includes(issues[0].field) ? 1 : 0);
            return;
          }
          onSave(mailOnly ? { ...row } : row);
        }}
      >
        <header className="dialog-head flow-dialog-head">
          <h2 id="flow-data-title">{creating ? "Nuovo flow data" : `Modifica flow data${row.id ? ` - ${row.id}` : ""} ${row.description ?? ""}`.trim()}</h2>
          <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={onClose}>
            <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
              <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
            </svg>
          </button>
        </header>
        <div className="catalog-layout">
          <div className="catalog-steps flow-steps" role="tablist" aria-label="Flow data">
            {["Dati generali", rx ? "Rx" : "Tx"].map((label, index) => (
              <button key={label} type="button" role="tab" aria-selected={tab === index} className={tab === index ? "flow-step is-active" : "flow-step"} onClick={() => setTab(index)}>
                <span className="flow-step-index" aria-hidden="true">{index + 1}</span>
                <span className="flow-step-label">{label}</span>
              </button>
            ))}
          </div>
          <div role="tabpanel">
        {tab === 0 ? <fieldset disabled={mailOnly} className="catalog-form" style={lock}>
          <div className="catalog-row">
            <label>
              Descrizione <abbr className="req" title="obbligatorio">*</abbr>
              <input aria-invalid={invalid("description")} maxLength={1020} value={row.description ?? ""} onChange={(event) => onChange({ ...row, description: event.target.value })} />
            </label>
            <label>
              Progressivo <abbr className="req" title="obbligatorio">*</abbr>
              <input required type="number" min={1} value={row.progressive ?? 1} onChange={(event) => onChange({ ...row, progressive: Number(event.target.value) })} />
            </label>
          </div>
          <SearchSelect floating label="Schema" required value={row.schemaId} options={schemaOptions} onChange={(schemaId) => onChange({ ...row, schemaId, extraction: excelSchema(schemas, schemaId) ? row.extraction : false })} />
          {excel ? <label><input type="checkbox" style={checkboxSize} checked={row.extraction} onChange={(event) => onChange({ ...row, extraction: event.target.checked })} /> Estrazione</label> : null}
          <div className="catalog-row">
            <SearchSelect floating label="Tipo errore" required={rx} disabled={!rx} value={row.errorTypeId} options={options?.errorTypes ?? []} onChange={(errorTypeId) => onChange({ ...row, errorTypeId })} />
            <label><input type="checkbox" style={checkboxSize} checked={row.fileUnique} onChange={(event) => onChange({ ...row, fileUnique: event.target.checked })} /> File unico</label>
            <label><input type="checkbox" style={checkboxSize} checked={row.multiHeader} onChange={(event) => onChange({ ...row, multiHeader: event.target.checked })} /> Intestazione multipla</label>
            <label><input type="checkbox" style={checkboxSize} checked={row.required} onChange={(event) => onChange({ ...row, required: event.target.checked })} /> Obbligatorio</label>
          </div>
          <div className="catalog-row">
            <label>
              Key file <abbr className="req" title="obbligatorio">*</abbr>
              <input aria-invalid={invalid("keyFile")} required maxLength={800} value={row.keyFile ?? ""} onChange={(event) => onChange({ ...row, keyFile: event.target.value })} />
            </label>
            <label>
              Host procedure <abbr className="req" title="obbligatorio">*</abbr>
              <select aria-invalid={invalid("hostProcedure")} required disabled={hostLoading} value={currentHost} onChange={(event) => onChange({ ...row, hostProcedure: event.target.value })}>
                <option value="">{hostLoading ? "Caricamento..." : "Scegli"}</option>
                {hostOptions.map((name) => (
                  <option key={name} value={name}>{name}</option>
                ))}
              </select>
              {hostMessage ? <span className="flow-save-hint">{hostMessage}</span> : null}
            </label>
          </div>
          <label>
            Host procedure per la mail
            <input maxLength={400} value={row.mailInfoProcedure ?? ""} onChange={(event) => onChange({ ...row, mailInfoProcedure: event.target.value })} />
          </label>
          <label>
            Nota
            <textarea maxLength={2000} rows={3} value={row.note ?? ""} onChange={(event) => onChange({ ...row, note: event.target.value })} />
          </label>
        </fieldset> : <>
          <fieldset disabled={mailOnly} className="catalog-form" style={lock}>
          <div className="catalog-row">
            <SearchSelect floating label="Tipo trasferimento" required={rx} disabled={!rx} value={rx ? row.transferTypeId : nd.id} options={rx ? transferOptions : [nd, ...channels]} onChange={(transferTypeId) => { if (rx) onChange({ ...row, transferTypeId }); }} />
            <label><input type="checkbox" style={checkboxSize} disabled={!rx} checked={rx && row.checkHost} onChange={(event) => onChange({ ...row, checkHost: event.target.checked })} /> Controllo host</label>
            <label>
              Procedura di controllo {reqMark(rx && row.checkHost)}
              <input aria-invalid={invalid("checkHostProcedure")} disabled={!rx || !row.checkHost} required={rx && row.checkHost} maxLength={200} value={row.checkHostProcedure ?? ""} onChange={(event) => onChange({ ...row, checkHostProcedure: event.target.value })} />
            </label>
          </div>
          <div className="catalog-row">
            <label>
              Destinazione {reqMark(rx)}
              <input aria-invalid={invalid("destination")} disabled={!rx} required={rx} maxLength={400} value={row.destination ?? ""} onChange={(event) => onChange({ ...row, destination: event.target.value })} />
            </label>
            <label>
              Semaforo
              <input disabled={!rx} maxLength={80} value={row.trafficLight ?? ""} onChange={(event) => onChange({ ...row, trafficLight: event.target.value })} />
            </label>
            <label><input type="checkbox" style={checkboxSize} disabled={!rx} checked={rx && row.removeNonCompliant} onChange={(event) => onChange({ ...row, removeNonCompliant: event.target.checked })} /> Rimuovi file non conformi</label>
          </div>
          <div className="catalog-row">
            <SearchSelect floating label="Output" disabled={!rx} emptyLabel=" " value={row.outputId} options={outputOptions} onChange={(outputId) => onChange({ ...row, outputId })} />
            <label><input type="checkbox" style={checkboxSize} disabled={!rx} checked={rx && row.lastFieldVariable} onChange={(event) => onChange({ ...row, lastFieldVariable: event.target.checked })} /> Ultimo campo variabile</label>
          </div>
          <div className="catalog-row">
            <SearchSelect floating label="Tipo destinazione" disabled={rx} required={!rx} value={rx ? nd.id : row.transferTypeId} options={rx ? [nd, ...channels] : transferOptions} onChange={(transferTypeId) => { if (!rx && transferTypeId !== null && transferTypeId !== 5) onChange({ ...row, transferTypeId }); }} />
            <label>
              Codifica {reqMark(!rx)}
              <select aria-invalid={invalid("fileEncode")} disabled={rx} required={!rx} value={row.fileEncode ?? ""} onChange={(event) => onChange({ ...row, fileEncode: event.target.value === "" ? null : Number(event.target.value) })}>
                <option value=""> </option>
                {options?.fileEncodings.map((item) => <option key={item.id} value={item.id}>{item.label}</option>)}
              </select>
            </label>
            <label>
              Accodamento
              <select disabled={rx} value={row.fileAppend ?? ""} onChange={(event) => onChange({ ...row, fileAppend: event.target.value === "" ? null : Number(event.target.value) })}>
                <option value=""> </option>
                {row.fileAppend === 0 ? <option value={0}>0</option> : null}
                {options?.fileAppendModes.map((item) => <option key={item.id} value={item.id}>{item.label}</option>)}
              </select>
            </label>
            <label><input type="checkbox" style={checkboxSize} disabled={rx} checked={!rx && row.acceptEmptyFile} onChange={(event) => onChange({ ...row, acceptEmptyFile: event.target.checked })} /> File vuoto</label>
          </div>
          </fieldset>
          <label>
            Mail consegna {reqMark(!mailOnly && !rx && row.transferTypeId === 3)}
            <input aria-invalid={invalid("mailTo")} disabled={mailOnly ? !row.extraction : rx} required={!mailOnly && !rx && row.transferTypeId === 3} maxLength={3800} title="Per più indirizzi usare la virgola come separatore." value={row.mailTo ?? ""} onChange={(event) => onChange({ ...row, mailTo: event.target.value })} />
          </label>
          <fieldset disabled={mailOnly} className="catalog-form" style={lock}>
          <label>Ccn consegna<input disabled={rx} maxLength={400} value={row.mailCcn ?? ""} onChange={(event) => onChange({ ...row, mailCcn: event.target.value })} /></label>
          <label>Bcn consegna<input disabled={rx} maxLength={400} value={row.mailBcn ?? ""} onChange={(event) => onChange({ ...row, mailBcn: event.target.value })} /></label>
          <label>
            Oggetto consegna {reqMark(!rx && row.transferTypeId === 3)}
            <input aria-invalid={invalid("mailSubject")} disabled={rx} required={!rx && row.transferTypeId === 3} maxLength={1024} value={row.mailSubject ?? ""} onChange={(event) => onChange({ ...row, mailSubject: event.target.value })} />
          </label>
          <label>Corpo<textarea disabled={rx} maxLength={2000} rows={3} value={row.mailBody ?? ""} onChange={(event) => onChange({ ...row, mailBody: event.target.value })} /></label>
          <label>
            Sorgente {reqMark(source)}
            <input aria-invalid={invalid("sourceName")} required={source} maxLength={1000} value={row.sourceName ?? ""} onChange={(event) => onChange({ ...row, sourceName: event.target.value })} />
          </label>
          <label>
            Percorso {reqMark(path)}
            <input aria-invalid={invalid("sourcePath")} required={path} maxLength={1000} value={row.sourcePath ?? ""} onChange={(event) => onChange({ ...row, sourcePath: event.target.value })} />
          </label>
          <div className="catalog-row">
            <label>
              Utente {reqMark(source)}
              <input aria-invalid={invalid("sourceUsername")} required={source} maxLength={320} value={row.sourceUsername ?? ""} onChange={(event) => onChange({ ...row, sourceUsername: event.target.value })} />
            </label>
            <label>
              Password {reqMark(source && !passwordKept)}
              <input aria-invalid={invalid("password")} type="password" autoComplete="new-password" required={source && !passwordKept} maxLength={320} placeholder={row.hasPassword ? "Valorizzata" : "Vuota"} value={row.password ?? ""} onChange={(event) => onChange({ ...row, password: event.target.value, clearPassword: false })} />
            </label>
          </div>
          </fieldset>
        </>}
          </div>
        </div>
        {attempted && issues.length > 0 ? (
          <ul className="flow-data-issues" role="alert">
            {issues.map((issue) => <li key={issue.field}>{issue.message}</li>)}
          </ul>
        ) : null}
        <div className="dialog-actions flow-dialog-bottom">
          <div className="flow-dialog-footer">
            <button type="button" className="button button-quiet" onClick={onClose}>Annulla</button>
            <button className="button" type="submit" disabled={mailOnly && !row.extraction}>Salva</button>
          </div>
        </div>
      </form>
    </dialog>
  );
}

function schemaFieldsOf(view: MappingView): MappingSchemaField[] {
  if (view.fields?.length) return view.fields;
  const byId = new Map<number, MappingSchemaField>();
  for (const row of view.rows ?? []) {
    const id = row.schemaFieldId;
    if (id == null || byId.has(id)) continue;
    byId.set(id, {
      id,
      position: row.positionOld ?? 0,
      sourceName: row.sourceName ?? null,
      name: row.nameField ?? null,
      type: row.type ?? null,
      required: row.required === true,
      skip: row.fieldSkip === true,
      isKey: row.isKey === true,
      isRecordTypeIdentifier: row.isRecordTypeIdentifier === true,
      used: row.flowOutputId != null,
    });
  }
  return [...byId.values()].sort((left, right) => left.position - right.position || left.id - right.id);
}

function flowOutputsOf(view: MappingView): MappingFlowOutput[] {
  if (view.flowOutputs) return view.flowOutputs;
  return (view.rows ?? [])
    .filter((row) => row.flowOutputId != null && row.schemaFieldId != null)
    .map((row) => ({
      id: row.flowOutputId as number,
      schemaFieldId: row.schemaFieldId as number,
      position: row.position,
      outputName: row.outputName,
      fixedValue: row.fixedValue,
      type: row.type ?? null,
      nameField: row.nameField ?? null,
      required: row.required === true,
      fieldSkip: row.fieldSkip === true,
      trim: row.trim === true,
      isKey: row.isKey === true,
      isRecordTypeIdentifier: row.isRecordTypeIdentifier === true,
      align: row.align ?? null,
      minusPosition: row.minusPosition ?? null,
      factor: row.factor ?? null,
      filler: row.filler ?? null,
    }));
}

function mappingMark(state: string) {
  if (state === "same") return { className: "mark-same", label: "Output nella stessa posizione", glyph: "↔" };
  if (state === "moved") return { className: "mark-moved", label: "Output in una posizione diversa", glyph: "⇄" };
  return { className: "mark-missing", label: "Corrispondenza tra output e campo non trovata", glyph: "!" };
}

function MappingPanel({
  saved,
  locked,
  views,
  onMessage,
  onReload,
  onAdd,
  onSave,
  onRemove,
  onReorder,
}: {
  saved: boolean;
  locked: boolean;
  views: MappingView[];
  onMessage: (message: string | null) => void;
  onReload: () => Promise<void>;
  onAdd: (flowDataId: number, schemaFieldId?: number) => Promise<void>;
  onSave: (flowDataId: number, row: MappingFlowOutput, outputName: string, fixedValue: string) => Promise<void>;
  onRemove: (flowDataId: number, flowOutputId: number) => Promise<void>;
  onReorder: (flowDataId: number, ids: number[]) => Promise<void>;
}) {
  const [index, setIndex] = useState(0);
  const [openId, setOpenId] = useState<number | null>(null);
  const [selectedField, setSelectedField] = useState<number | null>(null);
  const [selectedOutput, setSelectedOutput] = useState<number | null>(null);
  const [editing, setEditing] = useState<MappingFlowOutput | null>(null);
  const [dragId, setDragId] = useState<number | null>(null);
  const view = views[index] ?? views[0];
  async function run(action: () => Promise<void>) {
    try {
      onMessage(null);
      await action();
    } catch (error) {
      onMessage(error instanceof ApiError ? error.message : "Operazione non riuscita.");
    }
  }
  if (!view) return <p>{saved ? "Nessun flow data da mappare." : "Salva il flusso: il mapping confronta i campi dell'output con lo schema."}</p>;
  const fields = schemaFieldsOf(view);
  const rows = view.rows ?? [];
  const flowOutputs = flowOutputsOf(view);
  const selected = fields.find((field) => field.id === selectedField) ?? null;
  const openedSchema = views.find((item, itemIndex) => openId === item.flowDataId && itemIndex === index) ?? null;
  const openedFields = openedSchema ? schemaFieldsOf(openedSchema) : [];
  return (
    <div className="mapping-board">
      <section className="mapping-card">
        <header className="mapping-card-head">
          <div className="mapping-card-title">
            <p>Confronto</p>
            <h3>{view.output ? `Output - ${view.output}` : "Output"}</h3>
          </div>
          <button type="button" className="button button-quiet" onClick={() => void run(onReload)}>Ricarica</button>
        </header>
        <div className="mapping-scroll">
          <table className="catalog-grid mapping-table">
            <caption>Confronto tra output di catalogo e schema</caption>
            <thead>
              <tr>
                <th>Controllo</th>
                <th>Posizione</th>
                <th>Posizione precedente</th>
                <th>Nome campo output</th>
                <th>Valore fisso</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((row, rowIndex) => {
                const mark = mappingMark(row.state);
                const short = row.state === "same" ? "Uguale" : row.state === "moved" ? "Diversa" : "Assente";
                return (
                  <tr key={`${row.outputName ?? ""}-${row.position}-${rowIndex}`}>
                    <td>
                      <span className={`mapping-state ${mark.className}`} role="img" aria-label={mark.label} title={mark.label}>{short}</span>
                    </td>
                    <td className="mapping-num">{row.position}</td>
                    <td className="mapping-num">{row.positionOld ?? ""}</td>
                    <td>{row.outputName}</td>
                    <td>{row.fixedValue}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </section>
      <section className="mapping-card">
        <header className="mapping-card-head">
          <div className="mapping-card-title">
            <p>Scelta del tracciato</p>
            <h3>Flow data</h3>
          </div>
          <div className="mapping-card-actions">
            <button type="button" className="button button-quiet" onClick={() => void run(onReload)}>Ricarica</button>
            {locked ? null : <button
              type="button"
              className="button"
              onClick={() => void run(async () => {
                if (selected?.used) {
                  onMessage("Il campo è già presente nel flow output.");
                  return;
                }
                await onAdd(view.flowDataId, selected && !selected.used ? selected.id : undefined);
              })}
            >
              Aggiungi output
            </button>}
          </div>
        </header>
        <div className="mapping-scroll">
          <table className="catalog-grid mapping-table">
            <caption>Flow data del flusso</caption>
            <thead>
              <tr>
                <th></th>
                <th>Id flow data</th>
                <th>Descrizione</th>
                <th>Id schema</th>
                <th>Schema</th>
                <th>Campi</th>
              </tr>
            </thead>
            <tbody>
              {views.map((item, itemIndex) => {
                const opened = openId === item.flowDataId && itemIndex === index;
                return (
                  <tr
                    key={item.flowDataId}
                    className={itemIndex === index ? "mapping-selected" : undefined}
                    onClick={() => {
                      setIndex(itemIndex);
                      setSelectedField(null);
                      setSelectedOutput(null);
                    }}
                  >
                    <td>
                      <button
                        type="button"
                        className="mapping-expand"
                        aria-expanded={opened}
                        aria-label={opened ? "Chiudi campi schema" : "Apri campi schema"}
                        onClick={() => {
                          setIndex(itemIndex);
                          setSelectedField(null);
                          setSelectedOutput(null);
                          setOpenId(opened ? null : item.flowDataId);
                        }}
                      >
                        {opened ? "−" : "+"}
                      </button>
                    </td>
                    <td className="mapping-num">{item.flowDataId}</td>
                    <td>{item.flowData}</td>
                    <td className="mapping-num">{item.schemaId ?? ""}</td>
                    <td>{item.schema}</td>
                    <td className="mapping-num">{item.schemaFields}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        {openedSchema && openedFields.length === 0 ? <p className="mapping-hint">Nessun campo schema.</p> : null}
        {openedSchema && openedFields.length > 0 ? (
          <div className="mapping-scroll mapping-schema-scroll">
            <table className="catalog-grid mapping-table">
              <caption>Campi dello schema</caption>
              <thead>
                <tr>
                  <th>Uso</th>
                  <th>Posizione</th>
                  <th>Nome sorgente</th>
                  <th>Nome campo</th>
                  <th>Tipo</th>
                  <th>Obbligatorio</th>
                  <th>Skip</th>
                  <th>Chiave</th>
                  <th>Tipo record</th>
                </tr>
              </thead>
              <tbody>
                {openedFields.map((field) => (
                  <tr
                    key={field.id}
                    className={selectedField === field.id ? "mapping-selected" : undefined}
                    onClick={() => setSelectedField(field.id)}
                  >
                    <td>
                      <span className={field.used ? "mapping-state mark-missing" : "mapping-state mark-same"} role="img" aria-label={field.used ? "In uso" : "Non in uso"} title={field.used ? "In uso" : "Non in uso"}>{field.used ? "In uso" : "Libero"}</span>
                    </td>
                    <td className="mapping-num">{field.position}</td>
                    <td>{field.sourceName}</td>
                    <td>{field.name}</td>
                    <td>{field.type}</td>
                    <td><input className="mapping-flag" type="checkbox" style={checkboxSize} checked={field.required} disabled aria-label="Obbligatorio" /></td>
                    <td><input className="mapping-flag" type="checkbox" style={checkboxSize} checked={field.skip} disabled aria-label="Skip" /></td>
                    <td><input className="mapping-flag" type="checkbox" style={checkboxSize} checked={field.isKey} disabled aria-label="Chiave" /></td>
                    <td><input className="mapping-flag" type="checkbox" style={checkboxSize} checked={field.isRecordTypeIdentifier} disabled aria-label="Tipo record" /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
      </section>
      <section className="mapping-card">
        <header className="mapping-card-head">
          <div className="mapping-card-title">
            <p>Mappa del flusso</p>
            <h3>Flow output</h3>
          </div>
          {locked ? null : <button
            type="button"
            className="button button-quiet"
            onClick={() => {
              if (selectedOutput === null) {
                onMessage("Nessuna riga selezionata.");
                return;
              }
              if (!window.confirm("Rimuovere l'elemento selezionato?")) return;
              void run(() => onRemove(view.flowDataId, selectedOutput));
            }}
          >
            Rimuovi
          </button>}
        </header>
        {flowOutputs.length === 0 ? <p className="mapping-hint">Nessun flow output.</p> : <p className="mapping-hint">{locked ? "Sola lettura." : "Trascina le righe per riordinarle."}</p>}
        {flowOutputs.length === 0 ? null : (
        <div className="mapping-scroll">
          <table className="catalog-grid mapping-table">
            <caption>Flow output</caption>
            <thead>
              <tr>
                <th>Modifica</th>
                <th>Id</th>
                <th>Posizione</th>
                <th>Nome output</th>
                <th>Valore fisso</th>
                <th>Tipo</th>
                <th>Nome campo</th>
              </tr>
            </thead>
            <tbody>
              {flowOutputs.map((row) => (
                <tr
                  key={row.id}
                  draggable={!locked}
                  className={selectedOutput === row.id ? "mapping-selected mapping-draggable" : "mapping-draggable"}
                  onClick={() => setSelectedOutput(row.id)}
                  onDragStart={() => { if (!locked) setDragId(row.id); }}
                  onDragOver={(event) => { if (!locked) event.preventDefault(); }}
                  onDrop={() => {
                    if (locked || dragId === null || dragId === row.id) return;
                    const ids = flowOutputs.map((item) => item.id);
                    const from = ids.indexOf(dragId);
                    const to = ids.indexOf(row.id);
                    if (from < 0 || to < 0) return;
                    ids.splice(from, 1);
                    ids.splice(to, 0, dragId);
                    setDragId(null);
                    void run(() => onReorder(view.flowDataId, ids));
                  }}
                >
                  <td>
                    {locked ? null : <button type="button" className="mapping-expand" aria-label="Modifica" title="Modifica" onClick={() => setEditing(row)}>✎</button>}
                  </td>
                  <td className="mapping-num">{row.id}</td>
                  <td className="mapping-num">{row.position}</td>
                  <td>{row.outputName}</td>
                  <td>{row.fixedValue}</td>
                  <td>{row.type}</td>
                  <td>{row.nameField}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        )}
      </section>
      {editing ? (
        <OutputFieldDialog
          row={editing}
          flowData={view.flowData}
          schema={view.schema}
          onClose={() => setEditing(null)}
          onSave={(outputName, fixedValue) => run(async () => {
            await onSave(view.flowDataId, editing, outputName, fixedValue);
            setEditing(null);
          })}
        />
      ) : null}
    </div>
  );
}

function OutputFieldDialog({
  row,
  flowData,
  schema,
  onClose,
  onSave,
}: {
  row: MappingFlowOutput;
  flowData: string | null;
  schema: string | null;
  onClose: () => void;
  onSave: (outputName: string, fixedValue: string) => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const [name, setName] = useState(row.outputName ?? "");
  const [fixed, setFixed] = useState(row.fixedValue ?? "");
  useEffect(() => {
    ref.current?.setAttribute("closedby", "none");
    ref.current?.showModal();
  }, []);
  return createPortal(
    <dialog ref={ref} className="record-dialog catalog-dialog flow-dialog mapping-field-dialog" aria-labelledby="output-field-title" onCancel={(event) => event.preventDefault()}>
      <form
        className="catalog-form"
        onSubmit={(event) => {
          event.preventDefault();
          event.stopPropagation();
          onSave(name, fixed);
        }}
      >
        <header className="dialog-head flow-dialog-head">
          <h2 id="output-field-title">Modifica output</h2>
          <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={onClose}>
            <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
              <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
            </svg>
          </button>
        </header>
        <section className="mapping-field-info">
          <h3>Info</h3>
          <label>Flow data<input readOnly value={flowData ?? ""} /></label>
          <label>Schema<input readOnly value={schema ?? ""} /></label>
          <div className="catalog-row">
            <label>Campo<input readOnly value={row.nameField ?? ""} /></label>
            <label>Tipo<input readOnly value={row.type ?? ""} /></label>
          </div>
          <div className="catalog-row">
            <label><input type="checkbox" style={checkboxSize} checked={row.required} disabled /> Obbligatorio</label>
            <label><input type="checkbox" style={checkboxSize} checked={row.fieldSkip} disabled /> Skip</label>
            <label><input type="checkbox" style={checkboxSize} checked={row.trim} disabled /> Trim</label>
            <label><input type="checkbox" style={checkboxSize} checked={row.isKey} disabled /> Chiave</label>
            <label><input type="checkbox" style={checkboxSize} checked={row.isRecordTypeIdentifier} disabled /> Tipo record</label>
          </div>
          <div className="catalog-row">
            <label>Allineamento<input readOnly value={row.align ?? ""} /></label>
            <label>Segno<input readOnly value={row.minusPosition ?? ""} /></label>
            <label>Fattore<input readOnly value={row.factor ?? ""} /></label>
            <label>Filler<input readOnly value={row.filler ?? ""} /></label>
          </div>
        </section>
        <div className="catalog-row">
          <label>Nome output<input maxLength={50} value={name} onChange={(event) => setName(event.target.value)} /></label>
          <label>Valore fisso<input maxLength={500} value={fixed} onChange={(event) => setFixed(event.target.value)} /></label>
        </div>
        <div className="dialog-actions flow-dialog-bottom">
          <div className="flow-dialog-footer">
            <button type="button" className="button button-quiet" onClick={onClose}>Annulla</button>
            <button className="button" type="submit">Salva</button>
          </div>
        </div>
      </form>
    </dialog>,
    document.body,
  );
}

function DocumentsPanel({
  flowId,
  locked,
  documents,
  onChange,
  onMessage,
}: {
  flowId: number;
  locked: boolean;
  documents: { guid: string; name: string | null; description: string | null; note: string | null; uploadedAt: string | null }[];
  onChange: (documents: { guid: string; name: string | null; description: string | null; note: string | null; uploadedAt: string | null }[]) => void;
  onMessage: (message: string) => void;
}) {
  const [description, setDescription] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const fileRef = useRef<HTMLInputElement>(null);
  return (
    <div className="catalog-form">
      {locked ? null : <label>
        File <abbr className="req" title="obbligatorio">*</abbr>
        <input
          ref={fileRef}
          type="file"
          onChange={(event) => setFile(event.target.files?.[0] ?? null)}
        />
      </label>}
      {locked ? null : <label>
        Descrizione <abbr className="req" title="obbligatorio">*</abbr>
        <input maxLength={500} value={description} onChange={(event) => setDescription(event.target.value)} />
      </label>}
      {locked ? null : <button
        type="button"
        className="button"
        disabled={!file || !description.trim()}
        onClick={() => {
          if (!file || !description.trim()) return;
          const body = new FormData();
          body.set("file", file);
          body.set("description", description.trim());
          body.set("note", "");
          void catalogForm(`/api/flows/${flowId}/documents`, body).then(() => apiGet<typeof documents>(`/api/flows/${flowId}/documents`).then((rows) => {
            onChange(rows);
            setDescription("");
            setFile(null);
            if (fileRef.current) fileRef.current.value = "";
          })).catch((error: unknown) => onMessage(error instanceof ApiError ? error.message : "Caricamento non riuscito."));
        }}
      >
        Carica allegato
      </button>}
      <table className="catalog-grid">
        <caption>Allegati</caption>
        <thead><tr><th>Nome</th><th>Descrizione</th><th>Quando</th><th></th></tr></thead>
        <tbody>
          {documents.map((item) => (
            <tr key={item.guid}>
              <td>{item.name}</td>
              <td>{item.description}</td>
              <td>{when(item.uploadedAt)}</td>
              <td>
                <button
                  type="button"
                  className="button button-quiet"
                  onClick={() => {
                    const token = authStorage.getToken();
                    void fetch(`/api/flows/${flowId}/documents/${item.guid}`, {
                      headers: token ? { Authorization: `Bearer ${token}` } : {},
                    }).then(async (response) => {
                      if (!response.ok) {
                        onMessage("Scarico non riuscito.");
                        return;
                      }
                      const blob = await response.blob();
                      const url = URL.createObjectURL(blob);
                      const anchor = document.createElement("a");
                      anchor.href = url;
                      anchor.download = item.name ?? "allegato";
                      anchor.click();
                      URL.revokeObjectURL(url);
                    }).catch(() => onMessage("Scarico non riuscito."));
                  }}
                >
                  Scarica
                </button>
                {locked ? null : <button type="button" className="button button-quiet" onClick={() => void apiSend(`/api/flows/${flowId}/documents/${item.guid}`, { method: "DELETE" }).then(() => onChange(documents.filter((row) => row.guid !== item.guid))).catch((error: unknown) => onMessage(error instanceof ApiError ? error.message : "Rimozione non riuscita."))}>
                  Rimuovi
                </button>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function CloneDialog({
  companies,
  plants,
  actors,
  documents,
  onClose,
  onClone,
}: {
  companies: { id: number; label: string }[];
  plants: { id: number; companyId: number | null; label: string }[];
  actors: { id: number; companyId: number | null; label: string }[];
  documents: { id: number; label: string }[];
  onClose: () => void;
  onClone: (body: { companyId: number; plantId: number; actorId: number; docTypeId: number }) => Promise<void>;
}) {
  const [companyId, setCompanyId] = useState<number | null>(null);
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    ref.current?.setAttribute("closedby", "none");
    ref.current?.showModal();
  }, []);
  return (
    <dialog ref={ref} className="record-dialog" aria-labelledby="clone-title" onCancel={(event) => event.preventDefault()}>
      <form
        className="catalog-form"
        onSubmit={(event) => {
          event.preventDefault();
          const data = new FormData(event.currentTarget);
          void onClone({
            companyId: Number(data.get("companyId")),
            plantId: Number(data.get("plantId")),
            actorId: Number(data.get("actorId")),
            docTypeId: Number(data.get("docTypeId")),
          });
        }}
      >
        <header className="dialog-head"><h2 id="clone-title">Clona flusso</h2></header>
        <label>Azienda<select name="companyId" required onChange={(event) => setCompanyId(Number(event.target.value))}><option value="">Scegli</option>{companies.map((item) => <option key={item.id} value={item.id}>{item.label}</option>)}</select></label>
        <label>Stabilimento<select name="plantId" required><option value="">Scegli</option>{plants.filter((item) => !companyId || item.companyId === companyId).map((item) => <option key={item.id} value={item.id}>{item.label}</option>)}</select></label>
        <label>Attore<select name="actorId" required><option value="">Scegli</option>{actors.filter((item) => !companyId || item.companyId === companyId).map((item) => <option key={item.id} value={item.id}>{item.label}</option>)}</select></label>
        <label>Tipo documento<select name="docTypeId" required><option value="">Scegli</option>{documents.map((item) => <option key={item.id} value={item.id}>{item.label}</option>)}</select></label>
        <div className="dialog-actions">
          <button className="button" type="submit">Clona</button>
          <button type="button" className="button button-quiet" onClick={onClose}>Chiudi</button>
        </div>
      </form>
    </dialog>
  );
}
