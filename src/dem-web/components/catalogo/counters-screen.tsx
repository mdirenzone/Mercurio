"use client";

import { useMemo, useRef, useState } from "react";
import { ApiError, apiSend } from "@/lib/api";
import { useResource } from "@/lib/use-resource";
import { RegistryStatus } from "@/components/anagrafiche/registry-table";

type CounterRow = {
  id: number;
  plantId: number;
  actorId: number;
  docTypeId: number;
  plant: string;
  actor: string;
  docType: string;
  progressive: number;
  plantInactive: boolean;
  actorInactive: boolean;
  docTypeInactive: boolean;
};

type SortKey = "id" | "plantId" | "actorId" | "docTypeId" | "progressive";

const columns: { key: SortKey; label: string; numeric: boolean }[] = [
  { key: "id", label: "ID", numeric: true },
  { key: "plantId", label: "Plant", numeric: false },
  { key: "actorId", label: "Actor", numeric: false },
  { key: "docTypeId", label: "Doc type", numeric: false },
  { key: "progressive", label: "Progressive counter", numeric: true },
];

function lookup(label: string, inactive: boolean) {
  if (!label) return null;
  if (!inactive) return label;
  return (
    <span className="counter-inactive">
      {label}
      <span className="counter-badge">Non attivo</span>
    </span>
  );
}

function sortText(row: CounterRow, key: SortKey) {
  if (key === "plantId") return row.plant;
  if (key === "actorId") return row.actor;
  if (key === "docTypeId") return row.docType;
  return "";
}

function compare(left: CounterRow, right: CounterRow, key: SortKey, numeric: boolean) {
  if (numeric) {
    return left[key] - right[key];
  }
  return sortText(left, key).localeCompare(sortText(right, key), "it", { sensitivity: "base" });
}

function parseProgressive(raw: string): { error: string } | { value: number } {
  const text = raw.trim();
  if (!text) return { error: "Il progressivo è obbligatorio." };
  if (!/^-?\d+$/.test(text)) return { error: "Il progressivo deve essere un numero intero." };
  const value = Number(text);
  if (!Number.isSafeInteger(value) || value < -2147483648 || value > 2147483647) {
    return { error: "Il progressivo è fuori dall'intervallo consentito." };
  }
  if (value < 0) return { error: "Il progressivo non può essere negativo." };
  return { value };
}

function xmlEscape(value: string) {
  return value.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
}

function csvCell(value: string | number) {
  const text = String(value);
  return /[",\n]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text;
}

function download(filename: string, type: string, content: string) {
  const blob = new Blob([content], { type });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = filename;
  link.click();
  URL.revokeObjectURL(url);
}

function inactiveState(row: CounterRow) {
  const parts = [
    row.plantInactive ? "Plant" : "",
    row.actorInactive ? "Actor" : "",
    row.docTypeInactive ? "Doc type" : "",
  ].filter(Boolean);
  return parts.length > 0 ? parts.join(", ") : "No";
}

function exportRows(format: "xml" | "xls" | "csv", rows: CounterRow[]) {
  if (format === "csv") {
    const lines = [
      ["ID", "Plant", "Actor", "Doc type", "Progressive", "Non attivo", "ID_PLANT", "ID_ACTOR", "ID_DOC_TYPE"].join(","),
      ...rows.map((row) =>
        [row.id, row.plant, row.actor, row.docType, row.progressive, inactiveState(row), row.plantId, row.actorId, row.docTypeId]
          .map(csvCell)
          .join(","),
      ),
    ];
    download("Counter.csv", "text/csv;charset=utf-8", lines.join("\r\n"));
    return;
  }
  if (format === "xml") {
    const body = rows
      .map(
        (row) =>
          `  <Counter><ID>${row.id}</ID><Plant>${xmlEscape(row.plant)}</Plant><Actor>${xmlEscape(row.actor)}</Actor><DocType>${xmlEscape(row.docType)}</DocType><Progressive>${row.progressive}</Progressive><NonAttivo>${xmlEscape(inactiveState(row))}</NonAttivo><ID_PLANT>${row.plantId}</ID_PLANT><ID_ACTOR>${row.actorId}</ID_ACTOR><ID_DOC_TYPE>${row.docTypeId}</ID_DOC_TYPE></Counter>`,
      )
      .join("\n");
    download("Counter.xml", "application/xml;charset=utf-8", `<?xml version="1.0" encoding="utf-8"?>\n<Counters>\n${body}\n</Counters>\n`);
    return;
  }
  const html = `<!DOCTYPE html><html><head><meta charset="utf-8"></head><body><table><thead><tr><th>ID</th><th>Plant</th><th>Actor</th><th>Doc type</th><th>Progressive</th><th>Non attivo</th><th>ID_PLANT</th><th>ID_ACTOR</th><th>ID_DOC_TYPE</th></tr></thead><tbody>${rows
    .map(
      (row) =>
        `<tr><td>${row.id}</td><td>${xmlEscape(row.plant)}</td><td>${xmlEscape(row.actor)}</td><td>${xmlEscape(row.docType)}</td><td>${row.progressive}</td><td>${xmlEscape(inactiveState(row))}</td><td>${row.plantId}</td><td>${row.actorId}</td><td>${row.docTypeId}</td></tr>`,
    )
    .join("")}</tbody></table></body></html>`;
  download("Counter.xls", "application/vnd.ms-excel;charset=utf-8", html);
}

export function CountersScreen() {
  const list = useResource<CounterRow[]>("/api/counters");
  const fetched = list.state.status === "ready" ? list.state.items : null;
  const [synced, setSynced] = useState<CounterRow[] | null>(null);
  const [values, setValues] = useState<Map<number, number>>(new Map());
  const [saved, setSaved] = useState<Map<number, number>>(new Map());
  const [sort, setSort] = useState<{ key: SortKey; direction: "asc" | "desc" }>({ key: "id", direction: "asc" });
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const skipBlur = useRef(false);
  const closed = useRef(false);
  const committing = useRef(false);

  if (fetched && fetched !== synced) {
    const next = new Map(fetched.map((row) => [row.id, row.progressive]));
    setSynced(fetched);
    setValues(next);
    setSaved(new Map(next));
    setEditingId(null);
    setMessage(null);
  }

  const rows = synced?.map((row) => ({ ...row, progressive: values.get(row.id) ?? row.progressive })) ?? null;

  const sorted = useMemo(() => {
    if (!rows) return [];
    const column = columns.find((item) => item.key === sort.key) ?? columns[0];
    const copy = rows.slice();
    copy.sort((left, right) => {
      const result = compare(left, right, column.key, column.numeric);
      return sort.direction === "asc" ? result : -result;
    });
    return copy;
  }, [rows, sort]);

  function toggleSort(key: SortKey) {
    setSort((current) => (current.key === key ? { key, direction: current.direction === "asc" ? "desc" : "asc" } : { key, direction: "asc" }));
  }

  async function commit(row: CounterRow, raw: string) {
    if (committing.current) return;
    committing.current = true;
    const parsed = parseProgressive(raw);
    if ("error" in parsed) {
      committing.current = false;
      setMessage(parsed.error);
      return;
    }
    closed.current = true;
    setEditingId(null);
    if (parsed.value === row.progressive) {
      committing.current = false;
      setMessage(null);
      return;
    }
    const next = parsed.value;
    setPending(true);
    setValues((current) => new Map(current).set(row.id, next));
    try {
      await apiSend(`/api/counters/${row.id}`, { method: "PUT", body: JSON.stringify({ progressive: next }) });
      setSaved((current) => new Map(current).set(row.id, next));
      setMessage(null);
    } catch (error) {
      setMessage(error instanceof ApiError ? error.message : "Salvataggio non riuscito.");
    } finally {
      committing.current = false;
      setPending(false);
    }
  }

  const canExport = list.state.status === "ready" && !!rows && rows.length > 0;

  function beginEdit(id: number) {
    closed.current = false;
    setSelectedId(id);
    setEditingId(id);
    setMessage(null);
  }

  return (
    <section className="sheet counter-sheet" aria-busy={list.state.status === "loading" || pending}>
      <header className="sheet-head">
        <h1>Contatori</h1>
        <p className="counter-hint">Clicca il progressivo per modificarlo.</p>
      </header>
      <div className="counter-toolbar">
        <button type="button" className="button button-quiet" onClick={() => list.reload()}>
          Ricarica
        </button>
        <div className="counter-toolbar-end">
          <button type="button" className="button button-quiet" onClick={() => window.print()}>
            Stampa
          </button>
          <button type="button" className="button button-quiet" disabled={!canExport} onClick={() => exportRows("xml", sorted)}>
            XML
          </button>
          <button type="button" className="button button-quiet" disabled={!canExport} onClick={() => exportRows("xls", sorted)}>
            Excel
          </button>
          <button type="button" className="button button-quiet" disabled={!canExport} onClick={() => exportRows("csv", sorted)}>
            CSV
          </button>
        </div>
      </div>
      {message ? (
        <p className="status status-error" role="alert">
          {message}
        </p>
      ) : null}
      {list.state.status === "loading" && !rows ? <RegistryStatus status="loading" /> : null}
      {list.state.status === "error" ? <RegistryStatus status="error" message={list.state.message} /> : null}
      {list.state.status === "ready" && rows && rows.length === 0 ? <RegistryStatus status="empty" message="Nessun contatore." /> : null}
      {rows && rows.length > 0 ? (
        <div className="table-wrap" tabIndex={0} role="region" aria-labelledby="counter-caption">
          <table>
            <caption id="counter-caption" className="visually-hidden">
              Contatori
            </caption>
            <colgroup>
              <col className="counter-col-id" />
              <col className="counter-col-plant" />
              <col className="counter-col-actor" />
              <col className="counter-col-doc" style={{ width: "12rem" }} />
              <col className="counter-col-progr" style={{ width: "11rem" }} />
            </colgroup>
            <thead>
              <tr>
                {columns.map((column) => {
                  const active = sort.key === column.key;
                  return (
                    <th key={column.key} scope="col" className={column.key === "progressive" ? "num" : undefined} aria-sort={active ? (sort.direction === "asc" ? "ascending" : "descending") : "none"}>
                      <button type="button" className="counter-sort" onClick={() => toggleSort(column.key)}>
                        {column.label}
                      </button>
                    </th>
                  );
                })}
              </tr>
            </thead>
            <tbody>
              {sorted.map((row) => {
                const dirty = saved.get(row.id) !== row.progressive;
                const selected = selectedId === row.id;
                return (
                  <tr
                    key={row.id}
                    className={selected ? "is-selected" : undefined}
                    tabIndex={0}
                    onClick={() => setSelectedId(row.id)}
                    onKeyDown={(event) => {
                      if (event.key === "Enter" && editingId !== row.id) {
                        event.preventDefault();
                        beginEdit(row.id);
                      }
                    }}
                  >
                    <td className="cell-code">{row.id}</td>
                    <td>{lookup(row.plant, row.plantInactive)}</td>
                    <td>{lookup(row.actor, row.actorInactive)}</td>
                    <td>{lookup(row.docType, row.docTypeInactive)}</td>
                    <td
                      className={dirty ? "num counter-dirty" : "num"}
                      onClick={(event) => {
                        event.stopPropagation();
                        beginEdit(row.id);
                      }}
                      onDoubleClick={() => beginEdit(row.id)}
                    >
                      {editingId === row.id ? (
                        <input
                          aria-label={`Progressive counter ${row.id}`}
                          autoFocus
                          defaultValue={String(row.progressive)}
                          inputMode="numeric"
                          onClick={(event) => event.stopPropagation()}
                          onKeyDown={(event) => {
                            event.stopPropagation();
                            if (event.key === "Escape") {
                              skipBlur.current = true;
                              setEditingId(null);
                              setMessage(null);
                            }
                            if (event.key === "Enter") {
                              event.preventDefault();
                              void commit(row, event.currentTarget.value);
                            }
                          }}
                          onBlur={(event) => {
                            if (skipBlur.current || closed.current) {
                              skipBlur.current = false;
                              return;
                            }
                            void commit(row, event.currentTarget.value);
                          }}
                        />
                      ) : (
                        row.progressive
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      ) : null}
    </section>
  );
}
