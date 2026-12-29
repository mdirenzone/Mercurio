"use client";

import { useMemo, useState } from "react";
import { HostErrorsDialog } from "@/components/monitoraggio/host-errors-dialog";
import { SortHead } from "@/components/monitoraggio/sort-head";
import { UnavailableButton } from "@/components/monitoraggio/unavailable-button";
import { canSeeReworks } from "@/lib/auth";
import {
  formatDateTime,
  type LogEvent,
  type MonitoringView,
  type Transmission,
  type TransmissionDetail,
  type TransmissionQuery,
  type Transmissions,
  type TransmissionStatus,
} from "@/lib/monitoring";
import { exportExcel, sortRows, type Sort, type TableColumn } from "@/lib/monitoring-table";
import { useResource, type ResourceState } from "@/lib/use-resource";

type Column = TableColumn<Transmission> & {
  /** Presente solo sulle colonne che online hanno il filtro testuale. */
  text?: (row: Transmission) => string;
  flowsOnly?: boolean;
};

const columns: Column[] = [
  { id: "status", label: "STATUS", cell: (row) => <StatusMark status={row.status} />, value: (row) => row.status, unsortable: true },
  { id: "reworks", label: "Reworks", cell: () => <UnavailableButton label="Reworks" compact />, flowsOnly: true },
  { id: "processedAt", label: "PROCESSED DATE", cell: (row) => formatDateTime(row.processedAt), value: (row) => row.processedAt, kind: "dateTime" },
  { id: "docKey", label: "DOC KEY", cell: (row) => row.docKey, value: (row) => row.docKey, text: (row) => row.docKey ?? "" },
  { id: "masterInfo", label: "MASTER_INFO", cell: (row) => row.masterInfo, value: (row) => row.masterInfo, text: (row) => row.masterInfo ?? "" },
  {
    id: "deliveryType",
    label: "DELIVERY_TYPE",
    cell: (row) => row.deliveryType,
    value: (row) => row.deliveryType,
    text: (row) => row.deliveryType ?? "",
  },
  { id: "receivedAt", label: "DATE", cell: (row) => formatDateTime(row.receivedAt), value: (row) => row.receivedAt, kind: "dateTime" },
  { id: "id", label: "ID", cell: (row) => row.id, value: (row) => row.id },
  {
    id: "flowId",
    label: "ID_FLOW",
    cell: (row) => row.flowId,
    value: (row) => row.flowId,
    text: (row) => String(row.flowId ?? ""),
    flowsOnly: true,
  },
  {
    id: "eventType",
    label: "EVENT_TYPE",
    cell: (row) => (
      <>
        {row.eventType} <span className="mon-muted">{row.eventTypeDescription}</span>
      </>
    ),
    value: (row) => row.eventType,
  },
  { id: "company", label: "COMPANY", cell: (row) => row.company, value: (row) => row.company },
  { id: "plant", label: "PLANT", cell: (row) => row.plant, value: (row) => row.plant, text: (row) => row.plant },
  { id: "actor", label: "ACTOR", cell: (row) => row.actor, value: (row) => row.actor, text: (row) => row.actor },
  {
    id: "docType",
    label: "DOC TYPE",
    cell: (row) => row.docType,
    value: (row) => row.docType,
    text: (row) => row.docType ?? "",
    flowsOnly: true,
  },
];

export function DetailPanel({
  view,
  query,
  selectedId,
  onSelect,
}: {
  view: MonitoringView;
  query: TransmissionQuery | null;
  selectedId: number | null;
  onSelect: (id: number) => void;
}) {
  const [hostOpen, setHostOpen] = useState(false);
  const transmissions = useResource<Transmissions>(query?.path ?? null);
  const detail = useResource<TransmissionDetail>(selectedId === null ? null : `/api/monitoring/transmissions/${selectedId}`);

  return (
    <div className="mon-detail">
      <TransmissionTable view={view} query={query} state={transmissions.state} selectedId={selectedId} onSelect={onSelect} />
      {view === "po" ? null : <FlowData state={detail.state} />}
      <LogTransmission state={detail.state} onOpenHost={() => setHostOpen(true)} />
      <HostErrorsDialog transmissionId={hostOpen ? selectedId : null} onClose={() => setHostOpen(false)} />
    </div>
  );
}

function TransmissionTable({
  view,
  query,
  state,
  selectedId,
  onSelect,
}: {
  view: MonitoringView;
  query: TransmissionQuery | null;
  state: ResourceState<Transmissions>;
  selectedId: number | null;
  onSelect: (id: number) => void;
}) {
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [needles, setNeedles] = useState<Record<string, string>>({});
  const [sort, setSort] = useState<Sort | null>(null);
  const reworks = canSeeReworks();
  const visibleColumns = columns.filter((column) => (view === "flows" || !column.flowsOnly) && (reworks || column.id !== "reworks"));
  const all = state.status === "ready" ? state.items.rows : null;

  const filtered = useMemo(() => {
    const active = columns
      .filter((column) => column.text && (view === "flows" || !column.flowsOnly))
      .map((column) => ({ text: column.text!, needle: (needles[column.id] ?? "").trim().toLocaleLowerCase() }))
      .filter((filter) => filter.needle);
    return (all ?? []).filter((row) => active.every((filter) => filter.text(row).toLocaleLowerCase().includes(filter.needle)));
  }, [all, needles, view]);
  const rows = useMemo(() => sortRows(filtered, columns.filter((column) => view === "flows" || !column.flowsOnly), sort), [filtered, sort, view]);

  return (
    <section className="mon-panel mon-transmissions" aria-labelledby="mon-transmissions-title">
      <header className="mon-panel-head">
        <h2 id="mon-transmissions-title">{query?.title ?? "Transmission"}</h2>
        <div className="mon-tools">
          {all ? (
            <span className="mon-muted" role="status">
              {rows.length === all.length ? `${all.length} righe` : `${rows.length} di ${all.length} righe`}
            </span>
          ) : null}
          <button
            type="button"
            className="mon-button"
            aria-pressed={filtersOpen}
            onClick={() => {
              setFiltersOpen(!filtersOpen);
              setNeedles({});
            }}
          >
            {filtersOpen ? "Nascondi filtri" : "Filtri"}
          </button>
          <ExcelButton name="Transmission" columns={visibleColumns} rows={rows} />
          <UnavailableButton label="Upload file (RX)" />
          <UnavailableButton label="Unlock Manual Delivery" />
        </div>
        {state.status === "ready" && state.items.truncated ? (
          <p className="mon-warning" role="status">
            Troppi risultati: sono mostrati solo i {all?.length} più recenti. Restringi il valore cercato o scegli un nodo più preciso.
          </p>
        ) : null}
      </header>
      <div className="mon-scroll" aria-busy={state.status === "loading"}>
        <Message
          state={state}
          idle={query ? "Nessuna riga: non è selezionato alcun nodo." : "Scegli un nodo dell'albero, poi una cella di Monitor."}
        />
        {all ? (
          <table className="mon-table">
            <caption className="visually-hidden">{query?.title}</caption>
            <thead>
              <tr>
                {visibleColumns.map((column) => (
                  <SortHead key={column.id} column={column} sort={sort} onSort={setSort}>
                    {filtersOpen && column.text ? (
                      <input
                        type="search"
                        aria-label={`Filtro ${column.label}`}
                        value={needles[column.id] ?? ""}
                        onChange={(event) => setNeedles({ ...needles, [column.id]: event.target.value })}
                      />
                    ) : null}
                  </SortHead>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.length === 0 ? (
                <tr>
                  <td className="mon-empty" colSpan={visibleColumns.length}>
                    Nessuna trasmissione.
                  </td>
                </tr>
              ) : (
                rows.map((row) => (
                  <tr key={row.id} className={row.id === selectedId ? "is-selected" : undefined} onClick={() => onSelect(row.id)}>
                    {visibleColumns.map((column) => (
                      <td key={column.id}>
                        {column.id === "id" ? (
                          <button type="button" className="mon-link" aria-pressed={row.id === selectedId} title="Mostra file e log">
                            {row.id}
                          </button>
                        ) : (
                          column.cell(row)
                        )}
                      </td>
                    ))}
                  </tr>
                ))
              )}
            </tbody>
          </table>
        ) : null}
      </div>
    </section>
  );
}

const fileColumns: TableColumn<TransmissionDetail["files"][number]>[] = [
  { id: "flowData", label: "Flow data", cell: (row) => row.flowData, value: (row) => row.flowData },
  { id: "fileName", label: "File name", cell: (row) => row.fileName, value: (row) => row.fileName },
];

function FlowData({ state }: { state: ResourceState<TransmissionDetail> }) {
  const [sort, setSort] = useState<Sort | null>(null);
  const detail = state.status === "ready" ? state.items : null;
  return (
    <section className="mon-panel mon-files" aria-labelledby="mon-files-title">
      <header className="mon-panel-head">
        <h2 id="mon-files-title">{detail?.flowDescription ?? "Flow data"}</h2>
      </header>
      <div className="mon-scroll" aria-busy={state.status === "loading"}>
        <Message state={state} idle="Seleziona una trasmissione." />
        {detail ? (
          <table className="mon-table">
            <caption className="visually-hidden">File della trasmissione {detail.id}</caption>
            <thead>
              <tr>
                {fileColumns.map((column) => (
                  <SortHead key={column.id} column={column} sort={sort} onSort={setSort} />
                ))}
              </tr>
            </thead>
            <tbody>
              {detail.files.length === 0 ? (
                <tr>
                  <td className="mon-empty" colSpan={fileColumns.length}>
                    Nessun file in questa copia dei dati.
                  </td>
                </tr>
              ) : (
                sortRows(detail.files, fileColumns, sort).map((file) => (
                  <tr key={file.id}>
                    {fileColumns.map((column) => (
                      <td key={column.id}>{column.cell(file)}</td>
                    ))}
                  </tr>
                ))
              )}
            </tbody>
          </table>
        ) : null}
      </div>
    </section>
  );
}

type LogColumn = TableColumn<LogEvent> & { hidden?: boolean; wrap?: boolean };

// Intestazioni della console online, compreso il refuso "Souce". Quelle con hidden online sono nascoste.
const logColumns: LogColumn[] = [
  { id: "date", label: "Time", cell: (row) => formatDateTime(row.date), value: (row) => row.date, kind: "dateTime" },
  {
    id: "type",
    label: "Description type event",
    cell: (row) => <span className={`mon-event mon-event-${row.type ?? ""}`}>{row.type}</span>,
    value: (row) => row.type,
  },
  { id: "description", label: "Description event", cell: (row) => row.description, value: (row) => row.description, wrap: true },
  { id: "id", label: "ID", cell: (row) => row.id, value: (row) => row.id },
  { id: "transmissionId", label: "ID_REF", cell: (row) => row.transmissionId, value: (row) => row.transmissionId },
  { id: "source", label: "Source event description", cell: (row) => row.source, value: (row) => row.source },
  { id: "sourceDetail", label: "Souce event detail", cell: (row) => row.sourceDetail, value: (row) => row.sourceDetail, wrap: true },
  { id: "userId", label: "User", cell: (row) => row.userId, value: (row) => row.userId },
  { id: "hostError", label: "Host error", cell: (row) => row.hostError, value: (row) => row.hostError, hidden: true, wrap: true },
  { id: "sourceCode", label: "Source event", cell: (row) => row.sourceCode, value: (row) => row.sourceCode, hidden: true },
  { id: "resultCode", label: "Code result event", cell: (row) => row.resultCode, value: (row) => row.resultCode, hidden: true },
  { id: "errorCode", label: "Code error", cell: (row) => row.errorCode, value: (row) => row.errorCode, hidden: true },
  {
    id: "errorDescription",
    label: "Local error",
    cell: (row) => row.errorDescription,
    value: (row) => row.errorDescription,
    hidden: true,
    wrap: true,
  },
];

function LogTransmission({ state, onOpenHost }: { state: ResourceState<TransmissionDetail>; onOpenHost: () => void }) {
  const [showHidden, setShowHidden] = useState(false);
  const [sort, setSort] = useState<Sort | null>(null);
  const detail = state.status === "ready" ? state.items : null;
  const visible = logColumns.filter((column) => showHidden || !column.hidden);
  const events = sortRows(detail?.events ?? [], visible, sort);
  return (
    <section className="mon-panel mon-log" aria-labelledby="mon-log-title">
      <header className="mon-panel-head">
        <h2 id="mon-log-title">Log transmission</h2>
        <div className="mon-tools">
          <label className="mon-check">
            <input type="checkbox" checked={showHidden} onChange={(event) => setShowHidden(event.target.checked)} />
            Colonne nascoste
          </label>
          <ExcelButton name="Log transmission" columns={visible} rows={events} />
          <button type="button" className="mon-button" title="Error host" disabled={!detail} onClick={onOpenHost}>
            Log error host
          </button>
        </div>
      </header>
      <div className="mon-scroll" aria-busy={state.status === "loading"}>
        <Message state={state} idle="Seleziona una trasmissione." />
        {detail ? (
          <table className="mon-table">
            <caption className="visually-hidden">Log della trasmissione {detail.id}</caption>
            <thead>
              <tr>
                {visible.map((column) => (
                  <SortHead key={column.id} column={column} sort={sort} onSort={setSort} />
                ))}
              </tr>
            </thead>
            <tbody>
              {events.length === 0 ? (
                <tr>
                  <td className="mon-empty" colSpan={visible.length}>
                    Nessun evento in questa copia dei dati.
                  </td>
                </tr>
              ) : (
                events.map((row) => (
                  <tr key={row.id}>
                    {visible.map((column) => (
                      <td key={column.id} className={column.wrap ? "mon-wrap" : undefined}>
                        {column.cell(row)}
                      </td>
                    ))}
                  </tr>
                ))
              )}
            </tbody>
          </table>
        ) : null}
      </div>
    </section>
  );
}

function ExcelButton<T>({ name, columns, rows }: { name: string; columns: TableColumn<T>[]; rows: T[] }) {
  return (
    <button
      type="button"
      className="mon-button"
      title="Esporta in Excel le righe visibili"
      disabled={rows.length === 0}
      onClick={() => exportExcel(name, columns, rows)}
    >
      Excel
    </button>
  );
}

function Message({ state, idle }: { state: ResourceState<unknown>; idle: string }) {
  if (state.status === "error") {
    return (
      <p className="status status-error" role="alert">
        {state.message}
      </p>
    );
  }
  if (state.status === "ready") {
    return null;
  }
  return <p className="mon-empty">{state.status === "loading" ? "Caricamento in corso." : idle}</p>;
}

const statusIcons: Record<TransmissionStatus, string> = {
  OK: "M3.5 8.5l3 3 6-7",
  KO: "M4 4l8 8M12 4l-8 8",
  Pending: "M8 4v4.5l3 1.5",
  ErrGiallo: "M8 3.5v5.5M8 12v.2",
};

function StatusMark({ status }: { status: TransmissionStatus }) {
  return (
    <span className={`mon-status mon-status-${status}`}>
      <svg viewBox="0 0 16 16" aria-hidden="true">
        <path d={statusIcons[status]} />
      </svg>
      {status}
    </span>
  );
}
