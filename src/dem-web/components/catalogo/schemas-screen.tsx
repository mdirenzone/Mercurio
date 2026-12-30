"use client";

import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { createPortal } from "react-dom";
import { useRouter } from "next/navigation";
import { ApiError, apiGet, apiSend } from "@/lib/api";
import { catalogForm } from "@/lib/catalog-api";
import { emptyField, type CatalogLookups, type SchemaDetail, type SchemaField } from "@/lib/catalog-types";
import type { ProfileSummary } from "@/lib/json-types";
import { useResource } from "@/lib/use-resource";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { ActiveBadge, RegistryStatus, RowAction, type RegistryColumn } from "@/components/anagrafiche/registry-table";

type SchemaList = Omit<SchemaDetail, "fieldRows">;

const PAGE_SIZE = 10;
const checkboxSize = { width: "1rem", height: "1rem", minHeight: "1rem", margin: 0, padding: 0 } as const;
const pickColumn = { boxSizing: "border-box", width: "2rem", minWidth: "2rem", maxWidth: "2rem", inlineSize: "2rem", minInlineSize: "2rem", maxInlineSize: "2rem", paddingInline: "0.35rem", textAlign: "center", whiteSpace: "nowrap" } as const;

function FilterIcon() {
  return (
    <svg viewBox="0 0 16 16" aria-hidden="true">
      <path d="M1.5 2.5h13l-5 6.2V13l-3 1.2V8.7z" />
    </svg>
  );
}

export function DeletePickTable<T>({
  caption,
  rows,
  rowKey,
  columns,
  actions,
  selectedIds,
  rowId,
  rowLabel,
  onToggle,
  onTogglePage,
}: {
  caption: string;
  rows: T[];
  rowKey: (row: T) => string;
  columns: RegistryColumn<T>[];
  actions: (row: T) => ReactNode;
  selectedIds: number[];
  rowId: (row: T) => number;
  rowLabel: (row: T) => string;
  onToggle: (id: number) => void;
  onTogglePage: (ids: number[], on: boolean) => void;
}) {
  const uid = useId();
  const captionId = `${uid}-caption`;
  const [open, setOpen] = useState<Record<string, boolean>>({});
  const [values, setValues] = useState<Record<string, string>>({});
  const [page, setPage] = useState(0);
  const [filterSlot, setFilterSlot] = useState<HTMLElement | null>(null);

  useEffect(() => {
    setFilterSlot(document.querySelector<HTMLElement>("[data-filter-slot]"));
  }, []);

  const heads = [
    { id: "pick", label: "", mark: false, filterable: false as const },
    { id: "actions", label: "Azioni", mark: false, filterable: false as const },
    ...columns.map((column) => ({ id: column.id, label: column.label, mark: Boolean(column.mark), filterable: true as const })),
  ];
  const filterableHeads = heads.filter((head) => head.filterable);

  const filtered = rows.filter((row) =>
    filterableHeads.every((head) => {
      if (!open[head.id]) return true;
      const needle = (values[head.id] ?? "").trim().toLocaleLowerCase();
      if (!needle) return true;
      const text = columns.find((column) => column.id === head.id)?.filterText(row) ?? "";
      return text.toLocaleLowerCase().includes(needle);
    }),
  );

  const pageCount = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE));
  const safePage = Math.min(page, pageCount - 1);
  const pageRows = filtered.slice(safePage * PAGE_SIZE, safePage * PAGE_SIZE + PAGE_SIZE);
  const from = filtered.length === 0 ? 0 : safePage * PAGE_SIZE + 1;
  const to = Math.min(filtered.length, safePage * PAGE_SIZE + PAGE_SIZE);
  const allOpen = filterableHeads.every((head) => open[head.id]);
  const filtersVisible = filterableHeads.some((head) => open[head.id]);
  const pageIds = pageRows.map(rowId);
  const pageOn = pageRows.length > 0 && pageRows.every((row) => selectedIds.includes(rowId(row)));

  function toggleAllFilters() {
    setPage(0);
    if (allOpen) {
      setValues({});
      setOpen({});
      return;
    }
    setOpen(Object.fromEntries(filterableHeads.map((head) => [head.id, true])));
  }

  const filterButton = (
    <button type="button" className={allOpen ? "table-filters-toggle is-on" : "table-filters-toggle"} aria-pressed={allOpen} onClick={toggleAllFilters}>
      <FilterIcon />
      {allOpen ? "Nascondi filtri" : "Filtri"}
    </button>
  );

  return (
    <div className="table-block">
      {filterSlot ? createPortal(filterButton, filterSlot) : null}
      <div className="table-wrap" tabIndex={0} role="region" aria-labelledby={captionId}>
        <table>
          <caption id={captionId} className="visually-hidden">
            {caption}
          </caption>
          <thead>
            <tr>
              {heads.map((head) => {
                if (head.id === "pick") {
                  return (
                    <th key={head.id} scope="col" className={["excel-pick", filtersVisible ? "is-filtering" : ""].filter(Boolean).join(" ") || undefined} style={pickColumn}>
                      <input type="checkbox" style={checkboxSize} aria-label="Seleziona la pagina" checked={pageOn} onChange={(event) => onTogglePage(pageIds, event.target.checked)} />
                      {filtersVisible ? <span className="col-filter" aria-hidden="true" style={{ width: "100%", minInlineSize: 0, maxInlineSize: "100%" }} /> : null}
                    </th>
                  );
                }
                const filterActive = Boolean(open[head.id]);
                const headClass = [filterActive || (!head.filterable && filtersVisible) ? "is-filtering" : "", head.mark ? "cell-mark" : ""].filter(Boolean).join(" ");
                return (
                  <th key={head.id} scope="col" className={headClass || undefined}>
                    <span className="col-label">{head.label}</span>
                    {filterActive && head.filterable ? (
                      head.mark ? (
                        <select
                          id={`${uid}-${head.id}`}
                          className="col-filter"
                          value={values[head.id] ?? ""}
                          aria-label={`Filtro ${head.label}`}
                          onChange={(event) => {
                            setPage(0);
                            setValues((current) => ({ ...current, [head.id]: event.target.value }));
                          }}
                        >
                          <option value=""></option>
                          <option value="true">Si</option>
                          <option value="false">No</option>
                        </select>
                      ) : (
                        <input
                          id={`${uid}-${head.id}`}
                          className="col-filter"
                          type="search"
                          value={values[head.id] ?? ""}
                          aria-label={`Filtro ${head.label}`}
                          onChange={(event) => {
                            setPage(0);
                            setValues((current) => ({ ...current, [head.id]: event.target.value }));
                          }}
                        />
                      )
                    ) : !head.filterable && filtersVisible ? (
                      <span className="col-filter" aria-hidden="true" />
                    ) : null}
                  </th>
                );
              })}
            </tr>
          </thead>
          <tbody>
            {pageRows.length === 0 ? (
              <tr>
                <td className="table-empty" colSpan={heads.length}>
                  Nessun risultato.
                </td>
              </tr>
            ) : (
              pageRows.map((row) => {
                const id = rowId(row);
                const selected = selectedIds.includes(id);
                return (
                  <tr key={rowKey(row)} className={selected ? "row-selected" : undefined} aria-selected={selected} onClick={() => onToggle(id)}>
                    <td className="excel-pick" style={pickColumn}>
                      <input
                        type="checkbox" style={checkboxSize}
                        aria-label={`Seleziona ${rowLabel(row)}`}
                        checked={selected}
                        onClick={(event) => event.stopPropagation()}
                        onChange={() => onToggle(id)}
                      />
                    </td>
                    <td onClick={(event) => event.stopPropagation()}>{actions(row)}</td>
                    {columns.map((column) => (
                      <td key={column.id} className={[column.mono ? "cell-code" : "", column.mark ? "cell-mark" : ""].filter(Boolean).join(" ") || undefined}>
                        {column.cell(row)}
                      </td>
                    ))}
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
      </div>
      <nav className="table-pager" aria-label="Paginazione">
        <button type="button" className="pager-btn" disabled={safePage === 0} onClick={() => setPage(safePage - 1)}>
          Precedente
        </button>
        <span>
          {from}–{to} di {filtered.length}
        </span>
        <button type="button" className="pager-btn" disabled={safePage >= pageCount - 1} onClick={() => setPage(safePage + 1)}>
          Successiva
        </button>
      </nav>
    </div>
  );
}

const blank = {
  description: "",
  docFormatId: null as number | null,
  csvTerminator: false,
  separatorId: null as number | null,
  hasHeader: false,
  recordTypeIdentifier: "",
  excelTemplateId: null as number | null,
  note: "",
  active: false,
  fields: [] as SchemaField[],
  headerFields: [] as SchemaField[],
};

function draftFrom(detail: SchemaDetail): typeof blank {
  return {
    description: detail.description ?? "",
    docFormatId: detail.docFormatId,
    csvTerminator: detail.csvTerminator,
    separatorId: detail.separatorId,
    hasHeader: detail.hasHeader,
    recordTypeIdentifier: detail.recordTypeIdentifier ?? "",
    excelTemplateId: detail.excelTemplateId,
    note: detail.note ?? "",
    active: detail.active,
    fields: detail.fieldRows ?? [],
    headerFields: detail.headerFieldRows ?? [],
  };
}

export function SchemasScreen() {
  const list = useResource<SchemaList[]>("/api/schemas");
  const lookups = useResource<CatalogLookups>("/api/schemas/lookups");
  const router = useRouter();
  // Se le tabelle dei profili mancano, la schermata degli schemi deve funzionare lo stesso.
  const profiles = useResource<ProfileSummary[]>("/api/json-profiles");
  const linkedProfiles = (schemaId: number) => (profiles.state.status === "ready" ? profiles.state.items.filter((item) => item.schemaId === schemaId) : []);
  const [title, setTitle] = useState("Schemi");
  const [draft, setDraft] = useState<typeof blank | null>(null);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [fieldIndex, setFieldIndex] = useState<number | null>(null);
  const [fieldTarget, setFieldTarget] = useState<"fields" | "headerFields" | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [preview, setPreview] = useState<{ columns: string[]; rows: string[][] } | null>(null);
  const [pending, setPending] = useState(false);
  const [query, setQuery] = useState("");
  const [selectedIds, setSelectedIds] = useState<number[]>([]);
  const [notice, setNotice] = useState<string | null>(null);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const fieldRef = useRef<HTMLDialogElement>(null);
  const fileRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    dialogRef.current?.setAttribute("closedby", "none");
    fieldRef.current?.removeAttribute("closedby");
  });

  function openDialog(next: typeof blank, id: number | null) {
    setMessage(null);
    setDraft(next);
    setEditingId(id);
    setTitle(id ? "*Schemi" : "*Schemi");
    dialogRef.current?.showModal();
  }

  function closeDialog() {
    dialogRef.current?.close();
    setDraft(null);
    setEditingId(null);
    setTitle("Schemi");
  }

  async function edit(id: number) {
    const detail = await apiGet<SchemaDetail>(`/api/schemas/${id}`);
    openDialog(draftFrom(detail), id);
  }

  async function save() {
    if (!draft) return;
    if (excelOn && options) {
      const available = options.excelTemplates.some((item) => item.id === draft.excelTemplateId);
      if (!available) {
        setMessage(draft.excelTemplateId ? "Il template Excel collegato non è più disponibile. Scegline un altro." : "Il template Excel è obbligatorio per questo formato.");
        return;
      }
    }
    setPending(true);
    setMessage(null);
    try {
      const body = {
        ...draft,
        recordTypeIdentifier: draft.recordTypeIdentifier || null,
        note: draft.note || null,
        separatorId: separatorOn ? draft.separatorId : null,
        excelTemplateId: excelOn ? draft.excelTemplateId : null,
        headerFields: draft.hasHeader ? draft.headerFields : [],
        disableUsingFlows: false,
      };
      const result = await apiSend<{ id: number }>(editingId ? `/api/schemas/${editingId}` : "/api/schemas", {
        method: editingId ? "PUT" : "POST",
        body: JSON.stringify(body),
      });
      const detail = await apiGet<SchemaDetail>(`/api/schemas/${result.id}`);
      setEditingId(result.id);
      setDraft(draftFrom(detail));
      list.reload();
      setMessage("Schema salvato.");
    } catch (error) {
      setMessage(error instanceof ApiError ? error.message : "Salvataggio non riuscito.");
    } finally {
      setPending(false);
    }
  }

  async function toggleActive(disableFlows: boolean) {
    if (!draft || editingId === null) return;
    const next = !draft.active;
    setDraft({ ...draft, active: next });
    await apiSend(`/api/schemas/${editingId}/active`, {
      method: "POST",
      body: JSON.stringify({ active: next, disableUsingFlows: disableFlows }),
    });
    list.reload();
  }

  const separatorOn = draft?.docFormatId === 1 || draft?.docFormatId === 2;
  const excelOn = draft?.docFormatId === 6;
  const options = lookups.state.status === "ready" ? lookups.state.items : null;
  const templateMissing = Boolean(excelOn && draft?.excelTemplateId && options && !options.excelTemplates.some((item) => item.id === draft.excelTemplateId));
  const rows = list.state.status === "ready" ? list.state.items : [];
  const visible = rows.filter((row) => matchesQuery(query, [row.description, row.docFormat, String(row.id)]));

  return (
    <section className="sheet">
      <header className="sheet-head">
        <div>
          <h1>{title}</h1>
          <p>Tracciato del file: formato, separatore, campi, posizioni e formati. Vale sia in ricezione sia in trasmissione.</p>
        </div>
        <div className="excel-toolbar">
          <button type="button" className="button" onClick={() => openDialog(blank, null)}>
            Nuovo
          </button>
          <button type="button" className="button button-quiet" disabled={selectedIds.length === 0} onClick={() => void removeSelected()}>
            Elimina{selectedIds.length > 0 ? ` (${selectedIds.length})` : ""}
          </button>
        </div>
      </header>
      {list.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {list.state.status === "error" ? <RegistryStatus status="error" message={list.state.message} /> : null}
      {list.state.status === "ready" && rows.length === 0 ? <RegistryStatus status="empty" message="Nessuno schema." /> : null}
      {rows.length > 0 ? <SearchField id="schemas-search" label="Cerca descrizione" value={query} onChange={setQuery} /> : null}
      {notice ? (
        <p className="status status-error" role="alert">
          {notice}
        </p>
      ) : null}
      {list.state.status === "ready" && rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
      {visible.length > 0 ? (
        <DeletePickTable
          caption="Schemi"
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
              <RowAction label="Clona" icon="clone" onClick={() => void clone(row.id)} />
              <RowAction label={linkedProfiles(row.id).length > 0 ? "Apri il profilo JSON" : "Collega un JSON"} icon="connect" onClick={() => openJson(row.id)} />
            </>
          )}
          columns={[
            { id: "id", label: "Id", mono: true, filterText: (row) => String(row.id), cell: (row) => row.id },
            { id: "description", label: "Descrizione", filterText: (row) => row.description ?? "", cell: (row) => row.description },
            { id: "format", label: "Formato", filterText: (row) => row.docFormat ?? "", cell: (row) => row.docFormat },
            { id: "template", label: "Template Excel", filterText: (row) => row.excelTemplate ?? "", cell: (row) => row.excelTemplate },
            { id: "separator", label: "Separatore", filterText: (row) => row.separator ?? "", cell: (row) => row.separator },
            { id: "fields", label: "Campi", filterText: (row) => String(row.fields), cell: (row) => row.fields },
            { id: "json", label: "JSON", filterText: (row) => (linkedProfiles(row.id).length > 0 ? "Sì" : "No"), cell: (row) => (linkedProfiles(row.id).length > 0 ? <span className="badge badge-on">JSON</span> : "") },
            { id: "active", label: "Stato", filterText: (row) => (row.active ? "Attivo" : "Non attivo"), cell: (row) => <ActiveBadge active={row.active} /> },
          ]}
        />
      ) : null}

      <dialog
        ref={dialogRef}
        className="record-dialog catalog-dialog flow-dialog"
        aria-labelledby="schema-title"
        onCancel={(event) => {
          if (event.target !== event.currentTarget) return;
          event.preventDefault();
        }}
      >
        {draft ? (
          <form
            className="catalog-form"
            onSubmit={(event) => {
              event.preventDefault();
              void save();
            }}
          >
            <header className="dialog-head flow-dialog-head">
              <h2 id="schema-title">{editingId ? `Schema ${editingId}` : "Nuovo elemento"}</h2>
              <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={closeDialog}>
                <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
                  <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
                </svg>
              </button>
            </header>
            {message ? <p role="status">{message}</p> : null}
            <section className="mapping-card" aria-label="Impostazioni schema">
              <div className="mapping-card-head">
                <div className="mapping-card-title">
                  <p>Schema</p>
                  <h3>Formato e opzioni</h3>
                </div>
              </div>
              <label>
                Descrizione
                <input required maxLength={255} value={draft.description} onChange={(event) => setDraft({ ...draft, description: event.target.value })} />
              </label>
              <div className="catalog-row">
                <label>
                  Formato
                  <select
                    required
                    value={draft.docFormatId ?? ""}
                    onChange={(event) => {
                      if (event.target.value === "json") {
                        openJson(editingId);
                        return;
                      }
                      setDraft({ ...draft, docFormatId: event.target.value ? Number(event.target.value) : null });
                    }}
                  >
                    <option value="">Scegli</option>
                    <option value="json">JSON (procedura guidata)</option>
                    {options?.docFormats.map((item) => (
                      <option key={item.id} value={item.id}>
                        {item.label}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  Separatore
                  <select
                    required={separatorOn}
                    disabled={!separatorOn}
                    value={draft.separatorId ?? ""}
                    onChange={(event) => setDraft({ ...draft, separatorId: event.target.value ? Number(event.target.value) : null })}
                  >
                    <option value=""> </option>
                    {options?.separators.map((item) => (
                      <option key={item.id} value={item.id}>
                        {item.label}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  Identificatore tipo record
                  <input maxLength={20} value={draft.recordTypeIdentifier} onChange={(event) => setDraft({ ...draft, recordTypeIdentifier: event.target.value })} />
                </label>
              </div>
              {excelOn ? (
                <label>
                  Template Excel
                  <select
                    value={draft.excelTemplateId ?? ""}
                    onChange={(event) => setDraft({ ...draft, excelTemplateId: event.target.value ? Number(event.target.value) : null })}
                  >
                    <option value=""> </option>
                    {options?.excelTemplates.map((item) => (
                      <option key={item.id} value={item.id}>
                        {item.label}
                      </option>
                    ))}
                  </select>
                  {templateMissing ? <span className="status status-error">Il template Excel collegato non è più disponibile. Scegline un altro.</span> : null}
                </label>
              ) : null}
              <div className="catalog-row">
                <label>
                  <input type="checkbox" style={checkboxSize} checked={draft.csvTerminator} onChange={(event) => setDraft({ ...draft, csvTerminator: event.target.checked })} />
                  Terminatore CSV
                </label>
                <label>
                  <input type="checkbox" style={checkboxSize} checked={draft.hasHeader} onChange={(event) => setDraft({ ...draft, hasHeader: event.target.checked })} />
                  Intestazione
                </label>
              </div>
              <label>
                Nota
                <input maxLength={255} value={draft.note} onChange={(event) => setDraft({ ...draft, note: event.target.value })} />
              </label>
            </section>
            <section className="mapping-card" aria-label="Importazione da file">
              <div className="mapping-card-head">
                <div className="mapping-card-title">
                  <p>Campi</p>
                  <h3>Importa da file di esempio</h3>
                </div>
              </div>
              <div className="flow-oracle-row">
                <label>
                  File di esempio
                  <input ref={fileRef} type="file" />
                </label>
                <div className="flow-oracle-actions">
                  <button type="button" className="button button-quiet" onClick={() => void inspect("preview")}>
                    Controlla e anteprima
                  </button>
                  <button type="button" className="button button-quiet" onClick={() => void inspect("propose")}>
                    Elenco campi
                  </button>
                </div>
              </div>
              <div className="excel-toolbar excel-toolbar-top">
                <select
                  aria-label="Nuovo campo"
                  defaultValue=""
                  onChange={(event) => {
                    const typeId = Number(event.target.value);
                    if (!typeId) return;
                    setDraft({ ...draft, fields: [...draft.fields, emptyField(draft.fields.length + 1, typeId)] });
                    event.target.value = "";
                  }}
                >
                  <option value="">Nuovo campo</option>
                  {options?.fieldTypes.map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.label}
                    </option>
                  ))}
                </select>
                {draft.hasHeader ? (
                  <select
                    aria-label="Nuovo campo intestazione"
                    defaultValue=""
                    onChange={(event) => {
                      const typeId = Number(event.target.value);
                      if (!typeId) return;
                      setDraft({ ...draft, headerFields: [...draft.headerFields, emptyField(draft.headerFields.length + 1, typeId)] });
                      event.target.value = "";
                    }}
                  >
                    <option value="">Nuovo campo intestazione</option>
                    {options?.fieldTypes.map((item) => (
                      <option key={item.id} value={item.id}>
                        {item.label}
                      </option>
                    ))}
                  </select>
                ) : null}
              </div>
            </section>
            {preview ? (
              <table className="catalog-grid">
                <caption>Anteprima</caption>
                <thead>
                  <tr>
                    {preview.columns.map((column) => (
                      <th key={column}>{column}</th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {preview.rows.map((row, index) => (
                    <tr key={index}>
                      {row.map((cell, cellIndex) => (
                        <td key={cellIndex}>{cell}</td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            ) : null}
            <SchemaFieldGrid
              caption="Campi"
              fields={draft.fields}
              typeLabel={(typeId) => options?.fieldTypes.find((item) => item.id === typeId)?.label}
              onEdit={(index) => {
                setFieldTarget("fields");
                setFieldIndex(index);
                fieldRef.current?.showModal();
              }}
              onDelete={(index) => {
                if (window.confirm("Rimuovere l'elemento selezionato?")) {
                  setDraft({ ...draft, fields: draft.fields.filter((_, item) => item !== index) });
                }
              }}
              onMove={(from, to) => move("fields", from, to)}
            />
            {draft.hasHeader ? (
              <SchemaFieldGrid
                caption="Campi intestazione"
                fields={draft.headerFields}
                typeLabel={(typeId) => options?.fieldTypes.find((item) => item.id === typeId)?.label}
                onEdit={(index) => {
                  setFieldTarget("headerFields");
                  setFieldIndex(index);
                  fieldRef.current?.showModal();
                }}
                onDelete={(index) => {
                  if (window.confirm("Rimuovere l'elemento selezionato?")) {
                    setDraft({ ...draft, headerFields: draft.headerFields.filter((_, item) => item !== index) });
                  }
                }}
                onMove={(from, to) => move("headerFields", from, to)}
              />
            ) : null}
            <div className="dialog-actions flow-dialog-bottom">
              <div className="flow-dialog-footer">
                <button
                  type="button"
                  className="button button-quiet"
                  onClick={() => {
                    if (editingId === null) {
                      setDraft({ ...draft, active: !draft.active });
                      return;
                    }
                    const disable = draft.active && window.confirm("Disattivare anche i flussi che usano questo schema?");
                    void toggleActive(disable);
                  }}
                >
                  {draft.active ? "Attivo" : "Disattivo"}
                </button>
                <button className="button" type="submit" disabled={pending}>
                  Salva
                </button>
              </div>
            </div>
          </form>
        ) : null}
      </dialog>

      <dialog
        ref={fieldRef}
        className="record-dialog catalog-dialog"
        aria-labelledby="field-title"
        onKeyDown={(event) => {
          if (event.key !== "Escape") return;
          event.stopPropagation();
          fieldRef.current?.close();
        }}
        onClose={() => {
          setFieldIndex(null);
          setFieldTarget(null);
        }}
      >
        {draft && fieldTarget && fieldIndex !== null && draft[fieldTarget][fieldIndex] ? (
          <FieldForm
            title={fieldTarget === "headerFields" ? `Campo intestazione ${fieldIndex + 1}` : `Campo ${fieldIndex + 1}`}
            field={draft[fieldTarget][fieldIndex]}
            formatId={draft.docFormatId}
            lookups={options}
            onChange={(field) => {
              const fields = draft[fieldTarget].slice();
              fields[fieldIndex] = field;
              setDraft({ ...draft, [fieldTarget]: fields });
            }}
            onClose={() => {
              fieldRef.current?.close();
              setFieldIndex(null);
              setFieldTarget(null);
            }}
          />
        ) : null}
      </dialog>
    </section>
  );

  function move(target: "fields" | "headerFields", from: number, to: number) {
    if (!draft || Number.isNaN(from) || from === to) return;
    const fields = draft[target].slice();
    const [item] = fields.splice(from, 1);
    fields.splice(to, 0, item);
    setDraft({ ...draft, [target]: fields.map((field, index) => ({ ...field, position: index + 1 })) });
  }

  function openJson(schemaId: number | null) {
    if (draft && !window.confirm("Si apre la procedura guidata per il JSON. Le modifiche non salvate a questo schema andranno perse. Continuare?")) return;
    const linked = schemaId === null ? [] : linkedProfiles(schemaId);
    router.push(linked.length > 1 ? "/configurazione/json" : linked.length === 1 ? `/configurazione/json/profilo?id=${linked[0].id}` : schemaId === null ? "/configurazione/json/profilo" : `/configurazione/json/profilo?schema=${schemaId}`);
  }

  async function clone(id: number) {
    if (!window.confirm("Clonare l'elemento selezionato?")) return;
    const copy = await apiSend<{ id: number }>(`/api/schemas/${id}/clone`, { method: "POST" });
    list.reload();
    // La copia dello schema non porta con sé il profilo: se serve, va detto ora.
    for (const profile of linkedProfiles(id)) {
      if (!window.confirm(`Allo schema è collegato il profilo JSON «${profile.name}». Copiare anche quello, collegandolo al nuovo schema? La copia nasce come bozza.`)) continue;
      try {
        await apiSend(`/api/json-profiles/${profile.id}/clone`, { method: "POST", body: JSON.stringify({ schemaId: copy.id }) });
      } catch (error) {
        setNotice(error instanceof ApiError ? `Schema clonato, ma il profilo JSON no: ${error.message}` : "Schema clonato, ma il profilo JSON no.");
      }
    }
    profiles.reload();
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
        ? `Eliminare lo schema «${chosen[0].description?.trim() || `id ${chosen[0].id}`}» (id ${chosen[0].id})?`
        : `Eliminare ${chosen.length} schemi?\n${chosen.map((row) => `• ${row.description?.trim() || `id ${row.id}`} (id ${row.id})`).join("\n")}`;
    const withJson = chosen.flatMap((row) => linkedProfiles(row.id));
    if (!window.confirm(withJson.length > 0 ? `${prompt}\n\nAttenzione: sono collegati i profili JSON ${withJson.map((profile) => `«${profile.name}»`).join(", ")}.` : prompt)) return;
    setNotice(null);
    const failed: number[] = [];
    let error: unknown = null;
    for (const row of chosen) {
      try {
        await apiSend(`/api/schemas/${row.id}`, { method: "DELETE" });
      } catch (caught) {
        failed.push(row.id);
        error ??= caught;
      }
    }
    setSelectedIds(failed);
    list.reload();
    if (error) setNotice(error instanceof ApiError ? error.message : "L'operazione non è riuscita.");
  }

  async function inspect(kind: "preview" | "propose") {
    if (!draft) return;
    const file = fileRef.current?.files?.[0];
    if (!file) {
      setMessage("Seleziona un file.");
      return;
    }
    const body = new FormData();
    body.set("file", file);
    body.set("formatId", String(draft.docFormatId ?? ""));
    body.set("separator", options?.separators.find((item) => item.id === draft.separatorId)?.label ?? "");
    body.set("hasHeader", String(draft.hasHeader));
    if (kind === "preview") {
      const result = await catalogForm<{ columns: string[]; rows: string[][]; message: string }>("/api/schemas/preview", body);
      setPreview(result);
      setMessage(result.message);
      return;
    }
    const result = await catalogForm<{ fields: SchemaField[]; message: string }>("/api/schemas/propose", body);
    if (result.fields.length === 0) {
      setMessage(result.message);
      return;
    }
    if (window.confirm("Configurare i campi in base al file selezionato?")) {
      setDraft({ ...draft, fields: result.fields });
    }
    setMessage(result.message);
  }
}

function SchemaFieldGrid({
  caption,
  fields,
  typeLabel,
  onEdit,
  onDelete,
  onMove,
}: {
  caption: string;
  fields: SchemaField[];
  typeLabel: (typeId: number | null) => string | undefined;
  onEdit: (index: number) => void;
  onDelete: (index: number) => void;
  onMove: (from: number, to: number) => void;
}) {
  return (
    <table className="catalog-grid">
      <caption>{caption}</caption>
      <thead>
        <tr>
          <th>Pos.</th>
          <th>Sorgente</th>
          <th>Nome</th>
          <th>Tipo</th>
          <th>Inizio</th>
          <th>Lunghezza</th>
          <th></th>
        </tr>
      </thead>
      <tbody>
        {fields.map((field, index) => (
          <tr
            key={`${field.id ?? "new"}-${index}`}
            draggable
            onDragStart={(event) => event.dataTransfer.setData("text/plain", `${caption}:${index}`)}
            onDragOver={(event) => event.preventDefault()}
            onDrop={(event) => {
              event.preventDefault();
              const [mark, fromText] = event.dataTransfer.getData("text/plain").split(":");
              if (mark !== caption) return;
              onMove(Number(fromText), index);
            }}
          >
            <td>{index + 1}</td>
            <td>{field.sourceName}</td>
            <td>{field.name}</td>
            <td>{typeLabel(field.typeId)}</td>
            <td>{field.posStart ?? ""}</td>
            <td>{field.length ?? ""}</td>
            <td>
              <RowAction label="Modifica" icon="edit" onClick={() => onEdit(index)} />
              <RowAction label="Elimina" icon="delete" onClick={() => onDelete(index)} />
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function FieldForm({
  title,
  field,
  formatId,
  lookups,
  onChange,
  onClose,
}: {
  title: string;
  field: SchemaField;
  formatId: number | null;
  lookups: CatalogLookups | null;
  onChange: (field: SchemaField) => void;
  onClose: () => void;
}) {
  const numeric = field.typeId === 1;
  const date = field.typeId === 3;
  const positionsRequired = formatId === 3 || formatId === 4;
  const startLocked = formatId === 1 || formatId === 2 || formatId === 6;
  const lengthLocked = formatId === 2 || formatId === 6;
  const [sample, setSample] = useState("");
  const [numbers, setNumbers] = useState({ positive: "", negative: "" });
  const [testValue, setTestValue] = useState("1234.5678");

  useEffect(() => {
    const pattern = lookups?.dateFormats.find((item) => item.id === field.dateFormatId)?.pattern;
    if (!date || !pattern) {
      setSample("");
      return;
    }
    void apiGet<{ sample: string | null }>(`/api/schemas/date-sample?pattern=${encodeURIComponent(pattern)}`).then((result) => setSample(result.sample ?? ""));
  }, [date, field.dateFormatId, lookups]);

  async function refreshNumber(next = testValue) {
    const thousand = lookups?.fieldSeparators.find((item) => item.id === field.thousandSeparatorId)?.label ?? "";
    const decimalSeparator = lookups?.fieldSeparators.find((item) => item.id === field.decimalSeparatorId)?.label ?? "";
    const result = await apiSend<{ positive: string; negative: string }>("/api/schemas/format-number", {
      method: "POST",
      body: JSON.stringify({
        raw: next,
        decimals: field.decimals,
        thousand,
        decimalSeparator,
        minus: field.minusPosition,
        factor: field.factor,
      }),
    });
    setNumbers(result);
  }

  return (
    <form
      className="catalog-form"
      onSubmit={(event) => {
        event.preventDefault();
        onClose();
      }}
    >
      <header className="dialog-head">
        <h2 id="field-title">{title}</h2>
        <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={onClose}>
          <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
            <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
          </svg>
        </button>
      </header>
      <div className="catalog-row">
        <label>
          Tipo
          <select value={field.typeId ?? ""} onChange={(event) => onChange({ ...field, typeId: Number(event.target.value) })}>
            {lookups?.fieldTypes.map((item) => (
              <option key={item.id} value={item.id}>
                {item.label}
              </option>
            ))}
          </select>
        </label>
        <p>Posizione: {field.position}</p>
      </div>
      <label>
        Nome sorgente
        <input required maxLength={50} value={field.sourceName ?? ""} onChange={(event) => onChange({ ...field, sourceName: event.target.value })} />
      </label>
      <label>
        Nome campo
        <input required maxLength={50} value={field.name ?? ""} onChange={(event) => onChange({ ...field, name: event.target.value })} />
      </label>
      <div className="catalog-row">
        {([
          ["required", "Obbligatorio"],
          ["skip", "Salta"],
          ["trim", "Trim"],
          ["isKey", "Campo chiave"],
          ["isRecordTypeIdentifier", "Identificatore tipo record"],
        ] as const).map(([key, label]) => (
          <label key={key}>
            {label}
            <input type="checkbox" style={checkboxSize} checked={field[key]} onChange={(event) => onChange({ ...field, [key]: event.target.checked })} />
          </label>
        ))}
      </div>
      <div className="catalog-row">
        <label>
          Inizio
          <input type="number" min={0} disabled={startLocked} required={positionsRequired} value={field.posStart ?? ""} onChange={(event) => onChange({ ...field, posStart: event.target.value === "" ? null : Number(event.target.value) })} />
        </label>
        <label>
          Lunghezza
          <input type="number" min={1} disabled={lengthLocked} required={positionsRequired} value={field.length ?? ""} onChange={(event) => onChange({ ...field, length: event.target.value === "" ? null : Number(event.target.value) })} />
        </label>
        <label>
          Allineamento
          <select value={field.align ?? ""} onChange={(event) => onChange({ ...field, align: event.target.value || null })}>
            <option value=""> </option>
            <option value="L">L</option>
            <option value="R">R</option>
          </select>
        </label>
        <label>
          Segno
          <select disabled={!numeric} value={field.minusPosition ?? ""} onChange={(event) => { onChange({ ...field, minusPosition: event.target.value || null }); void refreshNumber(); }}>
            <option value=""> </option>
            <option value="L">L</option>
            <option value="R">R</option>
          </select>
        </label>
      </div>
      <div className="catalog-row">
        <label>
          Separatore decimali
          <select disabled={!numeric} value={field.decimalSeparatorId ?? ""} onChange={(event) => onChange({ ...field, decimalSeparatorId: event.target.value ? Number(event.target.value) : null })}>
            <option value=""> </option>
            {lookups?.fieldSeparators.map((item) => (
              <option key={item.id} value={item.id}>
                {item.label}
              </option>
            ))}
          </select>
        </label>
        <label>
          Separatore migliaia
          <select disabled={!numeric} value={field.thousandSeparatorId ?? ""} onChange={(event) => onChange({ ...field, thousandSeparatorId: event.target.value ? Number(event.target.value) : null })}>
            <option value=""> </option>
            {lookups?.fieldSeparators.map((item) => (
              <option key={item.id} value={item.id}>
                {item.label}
              </option>
            ))}
          </select>
        </label>
        <label>
          Decimali TX
          <input disabled={!numeric} required={numeric} type="number" min={0} value={field.decimals ?? ""} onChange={(event) => onChange({ ...field, decimals: event.target.value === "" ? null : Number(event.target.value) })} />
        </label>
        <label>
          Fattore
          <input disabled={!numeric} value={field.factor ?? ""} onChange={(event) => onChange({ ...field, factor: event.target.value === "" ? null : Number(event.target.value.replace(",", ".")) })} />
        </label>
      </div>
      <div className="catalog-row">
        <label>
          Formato data
          <select disabled={!date} required={date} value={field.dateFormatId ?? ""} onChange={(event) => onChange({ ...field, dateFormatId: event.target.value ? Number(event.target.value) : null })}>
            <option value=""> </option>
            {lookups?.dateFormats.map((item) => (
              <option key={item.id} value={item.id}>
                {item.label}
              </option>
            ))}
          </select>
        </label>
        <p>Esempio formattazione data: {sample}</p>
      </div>
      <div className="catalog-row">
        <label>
          Valore fisso
          <input maxLength={1000} value={field.fixedValue ?? ""} onChange={(event) => onChange({ ...field, fixedValue: event.target.value })} />
        </label>
        <label>
          Filler
          <input maxLength={1} value={field.filler ?? ""} onChange={(event) => onChange({ ...field, filler: event.target.value })} />
        </label>
      </div>
      <label>
        Nota
        <input maxLength={255} value={field.note ?? ""} onChange={(event) => onChange({ ...field, note: event.target.value })} />
      </label>
      <div className="catalog-row">
        <label>
          Prova numero
          <input
            value={testValue}
            onChange={(event) => {
              setTestValue(event.target.value);
              void refreshNumber(event.target.value);
            }}
          />
        </label>
        <p>cifra {numbers.positive}</p>
        <p>cifra in negativo {numbers.negative}</p>
      </div>
      <div className="dialog-actions">
        <button className="button" type="submit">
          Chiudi campo
        </button>
      </div>
    </form>
  );
}
