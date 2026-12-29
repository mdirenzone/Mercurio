"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError, apiGet, apiSend } from "@/lib/api";
import { useResource } from "@/lib/use-resource";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { ActiveBadge, RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";

type OutputField = { id: number | null; position: number; name: string | null; fixedValue: string | null };
type OutputRow = {
  id: number;
  description: string | null;
  note: string | null;
  fields: number;
  lastUpdate: string | null;
  active: boolean;
  fieldRows: OutputField[] | null;
  usages: { flowId: number; flow: string | null; flowDataId: number; flowData: string | null }[] | null;
};

const blank = { description: "", note: "", active: false, fields: [] as OutputField[] };

export function OutputsScreen() {
  const list = useResource<OutputRow[]>("/api/outputs");
  const [title, setTitle] = useState("Output");
  const [draft, setDraft] = useState<typeof blank | null>(null);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [usages, setUsages] = useState<OutputRow["usages"]>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [query, setQuery] = useState("");
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialogRef.current?.setAttribute("closedby", "none");
  });

  async function edit(id: number) {
    const detail = await apiGet<OutputRow>(`/api/outputs/${id}`);
    setDraft({ description: detail.description ?? "", note: detail.note ?? "", active: detail.active, fields: detail.fieldRows ?? [] });
    setUsages(detail.usages);
    setEditingId(id);
    setTitle("*Output");
    setMessage(null);
    dialogRef.current?.showModal();
  }

  function create() {
    setDraft(blank);
    setUsages([]);
    setEditingId(null);
    setTitle("*Output");
    setMessage(null);
    dialogRef.current?.showModal();
  }

  function close() {
    dialogRef.current?.close();
    setDraft(null);
    setEditingId(null);
    setTitle("Output");
  }

  async function save() {
    if (!draft) return;
    setPending(true);
    setMessage(null);
    try {
      const result = await apiSend<{ id: number }>(editingId ? `/api/outputs/${editingId}` : "/api/outputs", {
        method: editingId ? "PUT" : "POST",
        body: JSON.stringify({ ...draft, note: draft.note || null, fields: draft.fields.map((field, index) => ({ ...field, position: index + 1 })) }),
      });
      const detail = await apiGet<OutputRow>(`/api/outputs/${result.id}`);
      setEditingId(result.id);
      setDraft({ description: detail.description ?? "", note: detail.note ?? "", active: detail.active, fields: detail.fieldRows ?? [] });
      setUsages(detail.usages);
      list.reload();
      setMessage("Output salvato.");
    } catch (error) {
      setMessage(error instanceof ApiError ? error.message : "Salvataggio non riuscito.");
    } finally {
      setPending(false);
    }
  }

  const rows = list.state.status === "ready" ? list.state.items : [];
  const visible = rows.filter((row) => matchesQuery(query, [row.description, row.note, String(row.id)]));

  return (
    <section className="sheet">
      <header className="sheet-head">
        <div>
          <h1>{title}</h1>
          <p>Trascodifica dei file in ingresso: nome colonna di destinazione, posizione e valore fisso. Non è il file prodotto da un flusso in uscita.</p>
        </div>
        <button type="button" className="button" onClick={create}>
          Nuovo
        </button>
      </header>
      {list.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {list.state.status === "error" ? <RegistryStatus status="error" message={list.state.message} /> : null}
      {list.state.status === "ready" && rows.length === 0 ? <RegistryStatus status="empty" message="Nessun output." /> : null}
      {rows.length > 0 ? <SearchField id="outputs-search" label="Cerca descrizione" value={query} onChange={setQuery} /> : null}
      {list.state.status === "ready" && rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
      {visible.length > 0 ? (
        <RegistryTable
          caption="Output"
          rows={visible}
          rowKey={(row) => String(row.id)}
          actionsText={() => "Modifica"}
          actions={(row) => (
            <>
              <RowAction label="Modifica" icon="edit" onClick={() => void edit(row.id)} />
              <RowAction
                label="Elimina"
                icon="delete"
                onClick={() => {
                  if (window.confirm("Eliminare l'elemento selezionato?")) {
                    void apiSend(`/api/outputs/${row.id}`, { method: "DELETE" }).then(() => list.reload());
                  }
                }}
              />
            </>
          )}
          columns={[
            { id: "id", label: "Id", mono: true, filterText: (row) => String(row.id), cell: (row) => row.id },
            { id: "description", label: "Descrizione", filterText: (row) => row.description ?? "", cell: (row) => row.description },
            { id: "note", label: "Nota", filterText: (row) => row.note ?? "", cell: (row) => row.note },
            { id: "fields", label: "Campi", filterText: (row) => String(row.fields), cell: (row) => row.fields },
            { id: "active", label: "Stato", filterText: (row) => (row.active ? "Attivo" : "Non attivo"), cell: (row) => <ActiveBadge active={row.active} /> },
          ]}
        />
      ) : null}
      <dialog ref={dialogRef} className="record-dialog catalog-dialog" aria-labelledby="output-title" onCancel={(event) => event.preventDefault()}>
        {draft ? (
          <form
            className="catalog-form"
            onSubmit={(event) => {
              event.preventDefault();
              void save();
            }}
          >
            <header className="dialog-head flow-dialog-head">
              <h2 id="output-title">{editingId ? `Output ${editingId}` : "Nuovo elemento"}</h2>
              <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={close}>
                <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
                  <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
                </svg>
              </button>
            </header>
            {message ? <p role="status">{message}</p> : null}
            <label>
              Descrizione
              <input required maxLength={255} value={draft.description} onChange={(event) => setDraft({ ...draft, description: event.target.value })} />
            </label>
            <label>
              Nota
              <textarea maxLength={255} rows={3} value={draft.note} onChange={(event) => setDraft({ ...draft, note: event.target.value })} />
            </label>
            <button
              type="button"
              className="button button-quiet"
              onClick={() => setDraft({ ...draft, fields: [...draft.fields, { id: null, position: draft.fields.length + 1, name: "", fixedValue: "" }] })}
            >
              Nuovo campo
            </button>
            <table className="catalog-grid">
              <caption>Campi di trascodifica</caption>
              <thead>
                <tr>
                  <th>Posizione</th>
                  <th>Nome colonna</th>
                  <th>Valore fisso</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {draft.fields.map((field, index) => (
                  <tr
                    key={`${field.id ?? "new"}-${index}`}
                    draggable
                    onDragStart={(event) => event.dataTransfer.setData("text/plain", String(index))}
                    onDragOver={(event) => event.preventDefault()}
                    onDrop={(event) => {
                      event.preventDefault();
                      const from = Number(event.dataTransfer.getData("text/plain"));
                      const fields = draft.fields.slice();
                      const [item] = fields.splice(from, 1);
                      fields.splice(index, 0, item);
                      setDraft({ ...draft, fields });
                    }}
                  >
                    <td>{index + 1}</td>
                    <td>
                      <input aria-label="Nome colonna" required maxLength={50} value={field.name ?? ""} onChange={(event) => update(index, { ...field, name: event.target.value })} />
                    </td>
                    <td>
                      <input aria-label="Valore fisso" maxLength={500} value={field.fixedValue ?? ""} onChange={(event) => update(index, { ...field, fixedValue: event.target.value })} />
                    </td>
                    <td>
                      <RowAction
                        label="Elimina"
                        icon="delete"
                        onClick={() => {
                          if (window.confirm("Rimuovere l'elemento selezionato?")) {
                            setDraft({ ...draft, fields: draft.fields.filter((_, item) => item !== index) });
                          }
                        }}
                      />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            <table className="catalog-grid">
              <caption>Flussi che usano questo output</caption>
              <thead>
                <tr>
                  <th>Flusso</th>
                  <th>Descrizione</th>
                  <th>Flow data</th>
                  <th>Descrizione flow data</th>
                </tr>
              </thead>
              <tbody>
                {(usages ?? []).map((usage) => (
                  <tr key={usage.flowDataId}>
                    <td>{usage.flowId}</td>
                    <td>{usage.flow}</td>
                    <td>{usage.flowDataId}</td>
                    <td>{usage.flowData}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="dialog-actions flow-dialog-bottom">
              <div className="flow-dialog-footer">
                <button
                  type="button"
                  className="button button-quiet"
                  onClick={() => {
                    const next = !draft.active;
                    setDraft({ ...draft, active: next });
                    if (editingId) {
                      void apiSend(`/api/outputs/${editingId}/active`, { method: "POST", body: JSON.stringify({ active: next }) }).then(() => list.reload());
                    }
                  }}
                >
                  {draft.active ? "Attivo" : "Disattivato"}
                </button>
                <button className="button" type="submit" disabled={pending}>
                  Salva
                </button>
              </div>
            </div>
          </form>
        ) : null}
      </dialog>
    </section>
  );

  function update(index: number, field: OutputField) {
    if (!draft) return;
    const fields = draft.fields.slice();
    fields[index] = field;
    setDraft({ ...draft, fields });
  }
}
