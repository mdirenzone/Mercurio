"use client";

import { useEffect, useRef, useState } from "react";
import { SortHead } from "@/components/monitoraggio/sort-head";
import { formatDay, type HostError } from "@/lib/monitoring";
import { exportExcel, sortRows, type Sort, type TableColumn } from "@/lib/monitoring-table";
import { useResource } from "@/lib/use-resource";

const fieldSeparator = "\u0018";

const columns: TableColumn<HostError>[] = [
  { id: "date", label: "Date", cell: (row) => formatDay(row.date), value: (row) => row.date, kind: "day" },
  {
    id: "text",
    label: "Text",
    cell: (row) => (row.text ?? "").split(fieldSeparator).map((field, index) => <span key={index}>{field} </span>),
    value: (row) => row.text,
  },
  { id: "log", label: "Log", cell: (row) => row.log, value: (row) => row.log },
];

/** Solo le righe scartate dall'host. Un KO può non averne: l'errore può essere nato prima, nel log. */
export function HostErrorsDialog({ transmissionId, onClose }: { transmissionId: number | null; onClose: () => void }) {
  const ref = useRef<HTMLDialogElement>(null);
  const open = transmissionId !== null;
  const { state } = useResource<HostError[]>(open ? `/api/monitoring/transmissions/${transmissionId}/host-errors` : null);
  const [sort, setSort] = useState<Sort | null>(null);
  const rows = sortRows(state.status === "ready" ? state.items : [], columns, sort);

  useEffect(() => {
    const dialog = ref.current;
    if (open && dialog && !dialog.open) {
      dialog.showModal();
    }
    if (!open && dialog?.open) {
      dialog.close();
    }
  }, [open]);

  return (
    <dialog ref={ref} className="record-dialog mon-dialog" aria-labelledby="mon-host-title" onClose={onClose}>
      <header className="dialog-head">
        <h2 id="mon-host-title">Log error host</h2>
        {state.status === "ready" ? <span className="mon-muted">{state.items.length} righe</span> : null}
      </header>
      <div className="mon-scroll" aria-busy={state.status === "loading"}>
        {state.status === "error" ? (
          <p className="status status-error" role="alert">
            {state.message}
          </p>
        ) : state.status !== "ready" ? (
          <p className="mon-empty">{state.status === "loading" ? "Caricamento in corso." : null}</p>
        ) : state.items.length === 0 ? (
          <p className="mon-empty">Nessuna riga scartata dall&apos;host. Online queste righe restano solo per la giornata in corso.</p>
        ) : (
          <table className="mon-table">
            <caption className="visually-hidden">Righe scartate dall&apos;host per la trasmissione {transmissionId}</caption>
            <thead>
              <tr>
                {columns.map((column) => (
                  <SortHead key={column.id} column={column} sort={sort} onSort={setSort} />
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row.id}>
                  {columns.map((column) => (
                    <td key={column.id} className={column.id === "text" ? "mon-host-text" : undefined}>
                      {column.cell(row)}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
      <div className="dialog-actions">
        <button
          type="button"
          className="button button-quiet"
          title="Esporta in Excel le righe visibili"
          disabled={rows.length === 0}
          onClick={() => exportExcel("Log error host", columns, rows)}
        >
          Extract
        </button>
        <button type="button" className="button" onClick={onClose}>
          Exit
        </button>
      </div>
    </dialog>
  );
}
