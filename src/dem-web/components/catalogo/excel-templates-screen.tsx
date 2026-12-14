"use client";

import { useEffect, useId, useMemo, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { ApiError, apiSend } from "@/lib/api";
import { authStorage } from "@/lib/auth";
import { catalogForm } from "@/lib/catalog-api";
import { useResource } from "@/lib/use-resource";
import { matchesQuery } from "@/components/anagrafiche/fields";
import { RegistryStatus, RowAction } from "@/components/anagrafiche/registry-table";

type ExcelTemplate = { id: number; fileNameOut: string | null; lastUpdate: string | null };
type DialogMode = { kind: "create" } | { kind: "replace"; id: number; name: string } | { kind: "rename"; id: number; name: string };
type SortKey = "id" | "name" | "updated";

const PAGE_SIZE = 10;
const excelExtension = /\.(xlsx|xlsm)$/i;
const filterKeys = ["id", "name", "updated"] as const;
const idColumn = { boxSizing: "border-box", width: "4.25rem", minWidth: "4.25rem", maxWidth: "4.25rem", inlineSize: "4.25rem", paddingInline: "0.35rem" } as const;

function FilterIcon() {
  return (
    <svg viewBox="0 0 16 16" aria-hidden="true">
      <path d="M1.5 2.5h13l-5 6.2V13l-3 1.2V8.7z" />
    </svg>
  );
}

function columnText(row: ExcelTemplate, key: (typeof filterKeys)[number]) {
  if (key === "id") return String(row.id);
  if (key === "name") return row.fileNameOut ?? "";
  return when(row.lastUpdate);
}

function when(value: string | null) {
  if (!value) return "";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return value;
  const pad = (part: number) => String(part).padStart(2, "0");
  return `${pad(date.getDate())}/${pad(date.getMonth() + 1)}/${date.getFullYear()} ${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`;
}

function stamp(value: string | null) {
  if (!value) return 0;
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? 0 : date.getTime();
}

function compareText(left: string, right: string) {
  return left.localeCompare(right, "it", { sensitivity: "base", numeric: true });
}

function failure(error: unknown) {
  if (!(error instanceof ApiError)) return "L'operazione non è riuscita.";
  return error.fieldErrors.file?.[0] || error.fieldErrors.fileNameOut?.[0] || error.message;
}

function templateLabel(row: ExcelTemplate) {
  return row.fileNameOut?.trim() || `id ${row.id}`;
}

export function ExcelTemplatesScreen() {
  const list = useResource<ExcelTemplate[]>("/api/excel-templates");
  const fetched = list.state.status === "ready" ? list.state.items : null;
  const [synced, setSynced] = useState<ExcelTemplate[] | null>(null);
  const [sort, setSort] = useState<{ key: SortKey; direction: "asc" | "desc" } | null>(null);
  const [query, setQuery] = useState("");
  const [filtersOpen, setFiltersOpen] = useState<Record<string, boolean>>({});
  const [filterValues, setFilterValues] = useState<Record<string, string>>({});
  const [filterSlot, setFilterSlot] = useState<HTMLElement | null>(null);
  const [page, setPage] = useState(0);
  const [selectedIds, setSelectedIds] = useState<number[]>([]);
  const [mode, setMode] = useState<DialogMode | null>(null);
  const [name, setName] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const fileRef = useRef<HTMLInputElement>(null);
  const filterUid = useId();

  if (fetched && fetched !== synced) {
    setSynced(fetched);
  }

  const rows = synced;

  useEffect(() => {
    dialogRef.current?.setAttribute("closedby", "none");
  });

  useEffect(() => {
    setFilterSlot(document.querySelector<HTMLElement>("[data-filter-slot]"));
  }, [rows]);

  const allFiltersOpen = filterKeys.every((key) => filtersOpen[key]);
  const filtersVisible = filterKeys.some((key) => filtersOpen[key]);

  const filtered = useMemo(() => {
    const source = rows ?? [];
    return source.filter((row) => {
      if (!matchesQuery(query, [row.fileNameOut, String(row.id)])) return false;
      return filterKeys.every((key) => {
        if (!filtersOpen[key]) return true;
        const needle = (filterValues[key] ?? "").trim().toLocaleLowerCase();
        if (!needle) return true;
        return columnText(row, key).toLocaleLowerCase().includes(needle);
      });
    });
  }, [rows, query, filtersOpen, filterValues]);

  const ordered = useMemo(() => {
    if (!sort) return filtered;
    const copy = filtered.slice();
    copy.sort((left, right) => {
      const result =
        sort.key === "id"
          ? left.id - right.id
          : sort.key === "name"
            ? compareText(left.fileNameOut ?? "", right.fileNameOut ?? "")
            : stamp(left.lastUpdate) - stamp(right.lastUpdate);
      return sort.direction === "asc" ? result : -result;
    });
    return copy;
  }, [filtered, sort]);

  const pageCount = Math.max(1, Math.ceil(ordered.length / PAGE_SIZE));
  const safePage = Math.min(page, pageCount - 1);
  const pageRows = ordered.slice(safePage * PAGE_SIZE, safePage * PAGE_SIZE + PAGE_SIZE);
  const from = ordered.length === 0 ? 0 : safePage * PAGE_SIZE + 1;
  const to = Math.min(ordered.length, safePage * PAGE_SIZE + PAGE_SIZE);

  function toggleSort(key: SortKey) {
    setPage(0);
    setSort((current) => (current?.key === key ? { key, direction: current.direction === "asc" ? "desc" : "asc" } : { key, direction: "asc" }));
  }

  function toggleAllFilters() {
    setPage(0);
    if (allFiltersOpen) {
      setFilterValues({});
      setFiltersOpen({});
      return;
    }
    setFiltersOpen(Object.fromEntries(filterKeys.map((key) => [key, true])));
  }

  function refresh() {
    setSort(null);
    setSelectedIds([]);
    setMessage(null);
    setPage(0);
    list.reload();
  }

  function showDialog() {
    if (!dialogRef.current?.open) dialogRef.current?.showModal();
  }

  function openUpload(next: DialogMode) {
    setMode(next);
    setName(next.kind === "rename" ? next.name : "");
    setFile(null);
    setMessage(null);
    if (fileRef.current) fileRef.current.value = "";
    showDialog();
  }

  function close() {
    dialogRef.current?.close();
    setMode(null);
    setName("");
    setFile(null);
    setMessage(null);
  }

  async function upload() {
    if (!mode || mode.kind === "rename") return;
    const chosen = fileRef.current?.files?.[0] ?? file;
    if (!chosen || chosen.size === 0) {
      setMessage("Seleziona un file da caricare.");
      return;
    }
    if (!excelExtension.test(chosen.name)) {
      setMessage("Il file deve essere un Excel (.xlsx o .xlsm).");
      return;
    }
    setPending(true);
    setMessage(null);
    try {
      const body = new FormData();
      body.set("file", chosen);
      if (mode.kind === "create") {
        await catalogForm("/api/excel-templates", body);
      } else {
        await catalogForm(`/api/excel-templates/${mode.id}/file`, body);
      }
      list.reload();
      close();
    } catch (error) {
      setMessage(failure(error));
    } finally {
      setPending(false);
    }
  }

  async function rename() {
    if (mode?.kind !== "rename") return;
    const raw = name.trim();
    if (!raw) {
      setMessage("Il nome file è obbligatorio.");
      return;
    }
    if (raw.length > 256) {
      setMessage("Il nome file supera i 256 caratteri.");
      return;
    }
    if (raw === mode.name.trim()) {
      close();
      return;
    }
    setPending(true);
    setMessage(null);
    try {
      await apiSend(`/api/excel-templates/${mode.id}`, {
        method: "PUT",
        body: JSON.stringify({ fileNameOut: raw }),
      });
      list.reload();
      close();
    } catch (error) {
      setMessage(failure(error));
    } finally {
      setPending(false);
    }
  }

  async function download(row: ExcelTemplate) {
    setMessage(null);
    try {
      const token = authStorage.getToken();
      const response = await fetch(`/api/excel-templates/${row.id}/file`, {
        headers: token ? { Authorization: `Bearer ${token}` } : {},
      });
      if (!response.ok) {
        setMessage("Scarico non riuscito.");
        return;
      }
      const blob = await response.blob();
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = row.fileNameOut || "template.xlsx";
      anchor.click();
      URL.revokeObjectURL(url);
    } catch {
      setMessage("Scarico non riuscito.");
    }
  }

  function toggleSelected(id: number) {
    setSelectedIds((current) => (current.includes(id) ? current.filter((item) => item !== id) : [...current, id]));
  }

  function togglePage(ids: number[], on: boolean) {
    setSelectedIds((current) => (on ? [...new Set([...current, ...ids])] : current.filter((id) => !ids.includes(id))));
  }

  async function remove() {
    const chosen = (rows ?? []).filter((item) => selectedIds.includes(item.id));
    if (chosen.length === 0) {
      setMessage("Nessun elemento selezionato.");
      return;
    }
    const prompt =
      chosen.length === 1
        ? `Eliminare il template «${templateLabel(chosen[0])}» (id ${chosen[0].id})?`
        : `Eliminare ${chosen.length} template?\n${chosen.map((row) => `• ${templateLabel(row)} (id ${row.id})`).join("\n")}`;
    if (!window.confirm(prompt)) return;
    setMessage(null);
    const failed: number[] = [];
    let error: unknown = null;
    for (const row of chosen) {
      try {
        await apiSend(`/api/excel-templates/${row.id}`, { method: "DELETE" });
      } catch (caught) {
        failed.push(row.id);
        error ??= caught;
      }
    }
    setSelectedIds(failed);
    list.reload();
    if (error) setMessage(failure(error));
  }

  const dialogTitle = mode?.kind === "rename" ? "Rinomina template Excel" : mode?.kind === "replace" ? "Sostituisci template Excel" : "Carica template Excel";

  return (
    <section className="sheet excel-sheet" aria-busy={list.state.status === "loading" || pending}>
      <header className="sheet-head">
        <div>
          <h1>Template Excel</h1>
        </div>
        <div className="excel-toolbar" style={{ margin: 0 }}>
          <button type="button" className="button" onClick={() => openUpload({ kind: "create" })}>
            Nuovo
          </button>
          <button type="button" className="button button-quiet" onClick={refresh}>
            Ricarica
          </button>
          <button type="button" className="button button-quiet" disabled={selectedIds.length === 0} onClick={() => void remove()}>
            Elimina{selectedIds.length > 0 ? ` (${selectedIds.length})` : ""}
          </button>
        </div>
      </header>
      <div className="list-tools">
        {rows && rows.length > 0 ? (
          <div className="field field-search">
            <label htmlFor="excel-search">Cerca nome o id</label>
            <input
              id="excel-search"
              type="search"
              value={query}
              autoComplete="off"
              onChange={(event) => {
                setQuery(event.target.value);
                setPage(0);
              }}
            />
          </div>
        ) : (
          <span />
        )}
        <div className="filter-slot" data-filter-slot="" />
      </div>
      {message && !mode ? (
        <p className="status status-error" role="alert">
          {message}
        </p>
      ) : null}
      {list.state.status === "loading" && !rows ? <RegistryStatus status="loading" /> : null}
      {list.state.status === "error" ? <RegistryStatus status="error" message={list.state.message} /> : null}
      {rows && rows.length === 0 ? <RegistryStatus status="empty" message="Nessun template Excel." /> : null}
      {rows && rows.length > 0 ? (
        <div className="table-block">
          {filterSlot
            ? createPortal(
                <button type="button" className={allFiltersOpen ? "table-filters-toggle is-on" : "table-filters-toggle"} aria-pressed={allFiltersOpen} onClick={toggleAllFilters}>
                  <FilterIcon />
                  {allFiltersOpen ? "Nascondi filtri" : "Filtri"}
                </button>,
                filterSlot,
              )
            : null}
          <div className="table-wrap">
            <table>
              <caption className="visually-hidden">Template Excel</caption>
              <colgroup>
                <col />
                <col />
                <col style={idColumn} />
                <col />
                <col />
              </colgroup>
              <thead>
                <tr>
                  <th scope="col" className={["excel-pick", filtersVisible ? "is-filtering" : ""].filter(Boolean).join(" ") || undefined}>
                    <input
                      type="checkbox"
                      aria-label="Seleziona la pagina"
                      checked={pageRows.length > 0 && pageRows.every((row) => selectedIds.includes(row.id))}
                      onChange={(event) => togglePage(pageRows.map((row) => row.id), event.target.checked)}
                    />
                    {filtersVisible ? <span className="col-filter" aria-hidden="true" /> : null}
                  </th>
                  <th scope="col" className={["excel-cmd", filtersVisible ? "is-filtering" : ""].filter(Boolean).join(" ") || undefined}>
                    <span className="col-label">Azioni</span>
                    {filtersVisible ? <span className="col-filter" aria-hidden="true" /> : null}
                  </th>
                  {(
                    [
                      ["id", "Id"],
                      ["name", "Nome file"],
                      ["updated", "Ultimo aggiornamento"],
                    ] as const
                  ).map(([key, label]) => {
                    const active = sort?.key === key;
                    const filterActive = Boolean(filtersOpen[key]);
                    return (
                      <th
                        key={key}
                        scope="col"
                        className={[key === "updated" ? "excel-when" : "", key === "id" ? "excel-id" : "", filterActive ? "is-filtering" : ""].filter(Boolean).join(" ") || undefined}
                        style={key === "id" ? idColumn : undefined}
                        aria-sort={active ? (sort.direction === "asc" ? "ascending" : "descending") : "none"}
                      >
                        <button type="button" className="counter-sort" onClick={() => toggleSort(key)}>
                          {label}
                        </button>
                        {filterActive ? (
                          <input
                            id={`${filterUid}-${key}`}
                            className="col-filter"
                            type="search"
                            value={filterValues[key] ?? ""}
                            aria-label={`Filtro ${label}`}
                            onChange={(event) => {
                              setPage(0);
                              setFilterValues((current) => ({ ...current, [key]: event.target.value }));
                            }}
                          />
                        ) : null}
                      </th>
                    );
                  })}
                </tr>
              </thead>
              <tbody>
                {pageRows.length === 0 ? (
                  <tr>
                    <td className="table-empty" colSpan={5}>
                      Nessun risultato.
                    </td>
                  </tr>
                ) : (
                  pageRows.map((row) => (
                    <tr key={row.id} className={selectedIds.includes(row.id) ? "row-selected" : undefined} aria-selected={selectedIds.includes(row.id)} onClick={() => toggleSelected(row.id)}>
                      <td className="excel-pick">
                        <input
                          type="checkbox"
                          aria-label={`Seleziona ${templateLabel(row)}`}
                          checked={selectedIds.includes(row.id)}
                          onClick={(event) => event.stopPropagation()}
                          onChange={() => toggleSelected(row.id)}
                        />
                      </td>
                      <td className="excel-cmd">
                        <div className="row-actions">
                          <RowAction
                            label="Rinomina"
                            icon="edit"
                            onClick={(event) => {
                              event.stopPropagation();
                              openUpload({ kind: "rename", id: row.id, name: row.fileNameOut ?? "" });
                            }}
                          />
                          <button
                            type="button"
                            className="row-action"
                            aria-label="Carica"
                            onClick={(event) => {
                              event.stopPropagation();
                              openUpload({ kind: "replace", id: row.id, name: row.fileNameOut ?? "" });
                            }}
                          >
                            <svg viewBox="0 0 24 24" aria-hidden="true">
                              <path d="M12 16V6" />
                              <path d="m8 9 4-4 4 4" />
                              <path d="M5 19h14" />
                            </svg>
                            <span className="row-tip" aria-hidden="true">
                              Carica
                            </span>
                          </button>
                          <button
                            type="button"
                            className="row-action"
                            aria-label="Scarica"
                            onClick={(event) => {
                              event.stopPropagation();
                              void download(row);
                            }}
                          >
                            <svg viewBox="0 0 24 24" aria-hidden="true">
                              <path d="M12 4v10" />
                              <path d="m8 11 4 4 4-4" />
                              <path d="M5 19h14" />
                            </svg>
                            <span className="row-tip" aria-hidden="true">
                              Scarica
                            </span>
                          </button>
                        </div>
                      </td>
                      <td className="cell-code excel-id" style={idColumn}>{row.id}</td>
                      <td
                        className="excel-name"
                        onDoubleClick={() => {
                          openUpload({ kind: "rename", id: row.id, name: row.fileNameOut ?? "" });
                        }}
                      >
                        {row.fileNameOut}
                      </td>
                      <td className="excel-when">{when(row.lastUpdate)}</td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
          <nav className="table-pager" aria-label="Paginazione">
            <button type="button" className="pager-btn" disabled={safePage === 0} onClick={() => setPage(safePage - 1)}>
              Precedente
            </button>
            <span>
              {from}–{to} di {ordered.length}
            </span>
            <button type="button" className="pager-btn" disabled={safePage >= pageCount - 1} onClick={() => setPage(safePage + 1)}>
              Successiva
            </button>
          </nav>
        </div>
      ) : null}
      <dialog
        ref={dialogRef}
        className="record-dialog catalog-dialog excel-template-dialog"
        aria-labelledby="excel-template-title"
        onCancel={(event) => {
          event.preventDefault();
          close();
        }}
      >
        {mode?.kind === "rename" ? (
          <form
            className="catalog-form"
            onSubmit={(event) => {
              event.preventDefault();
              void rename();
            }}
          >
            <header className="dialog-head">
              <h2 id="excel-template-title">{dialogTitle}</h2>
              <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={close}>
                <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
                  <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
                </svg>
              </button>
            </header>
            {message ? (
              <p className="status status-error" role="alert">
                {message}
              </p>
            ) : null}
            <label>
              Nome file
              <input aria-label={`Nome file ${mode.id}`} maxLength={256} value={name} onChange={(event) => setName(event.target.value)} autoFocus />
            </label>
            <div className="dialog-actions">
              <button className="button" type="submit" disabled={pending}>
                Salva
              </button>
            </div>
          </form>
        ) : mode ? (
          <form
            className="catalog-form"
            onSubmit={(event) => {
              event.preventDefault();
              void upload();
            }}
          >
            <header className="dialog-head">
              <h2 id="excel-template-title">{dialogTitle}</h2>
              <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={close}>
                <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
                  <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
                </svg>
              </button>
            </header>
            {message ? (
              <p className="status status-error" role="alert">
                {message}
              </p>
            ) : null}
            {mode.kind === "replace" ? <p>Il file sostituisce il contenuto di «{templateLabel({ id: mode.id, fileNameOut: mode.name, lastUpdate: null })}». Il nome in elenco resta quello attuale.</p> : null}
            <label>
              Seleziona
              <input
                ref={fileRef}
                type="file"
                accept=".xlsx,.xlsm,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet,application/vnd.ms-excel.sheet.macroEnabled.12"
                onChange={(event) => setFile(event.target.files?.[0] ?? null)}
              />
            </label>
            <p>Solo file Excel .xlsx o .xlsm.</p>
            <div className="dialog-actions">
              <button className="button" type="submit" disabled={pending}>
                Carica
              </button>
            </div>
          </form>
        ) : null}
      </dialog>
    </section>
  );
}
