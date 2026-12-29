"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { ApiError, apiSend } from "@/lib/api";
import { useResource } from "@/lib/use-resource";
import { RegistryStatus } from "@/components/anagrafiche/registry-table";

type ConfigurationRow = {
  id: number;
  key: string;
  description: string | null;
  value: string | null;
  password: boolean;
};

type SortKey = "key" | "description" | "value";

const passwordKeys = new Set(["MPSW", "WINSCP_PWD"]);
const discardMessage = "Ci sono modifiche non salvate. Ricaricare e perderle?";

function isSecret(row: { key: string; password: boolean }) {
  return row.password || passwordKeys.has(row.key);
}

const columns: { key: SortKey; label: string }[] = [
  { key: "key", label: "Key" },
  { key: "description", label: "Descrizione" },
  { key: "value", label: "Valore" },
];

function textOf(row: ConfigurationRow, key: SortKey) {
  if (key === "key") return row.key;
  if (key === "description") return row.description ?? "";
  return row.value ?? "";
}

function compare(left: ConfigurationRow, right: ConfigurationRow, key: SortKey) {
  return textOf(left, key).localeCompare(textOf(right, key), "it", { numeric: true, sensitivity: "base" });
}

export function ConfigurationsScreen() {
  const list = useResource<ConfigurationRow[]>("/api/configurations");
  const fetched = list.state.status === "ready" ? list.state.items : null;
  const [synced, setSynced] = useState<ConfigurationRow[] | null>(null);
  const [values, setValues] = useState<Map<number, string>>(new Map());
  const [saved, setSaved] = useState<Map<number, string>>(new Map());
  const [sort, setSort] = useState<{ key: SortKey; direction: "asc" | "desc" } | null>(null);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [autosave, setAutosave] = useState(true);
  const [message, setMessage] = useState<string | null>(null);
  const [messageTone, setMessageTone] = useState<"info" | "error">("info");
  const [pending, setPending] = useState(false);
  const [reveal, setReveal] = useState(false);
  const skipBlur = useRef(false);
  const closed = useRef(false);
  const autosaveRef = useRef(autosave);
  const dirtyRef = useRef(false);
  autosaveRef.current = autosave;

  if (fetched && fetched !== synced) {
    const next = new Map(fetched.map((row) => [row.id, row.value ?? ""]));
    setSynced(fetched);
    setValues(next);
    setSaved(new Map(next));
    setEditingId(null);
    setMessage(null);
  }

  const rows = synced?.map((row) => ({ ...row, value: values.get(row.id) ?? row.value ?? "" })) ?? null;

  const sorted = useMemo(() => {
    if (!rows) return [];
    if (!sort) return rows;
    const copy = rows.slice();
    copy.sort((left, right) => {
      const result = compare(left, right, sort.key);
      return sort.direction === "asc" ? result : -result;
    });
    return copy;
  }, [rows, sort]);

  dirtyRef.current = !autosave && !!rows?.some((row) => (values.get(row.id) ?? "") !== (saved.get(row.id) ?? ""));

  useEffect(() => {
    function onClick(event: MouseEvent) {
      if (autosaveRef.current || !dirtyRef.current) {
        return;
      }
      const anchor = (event.target as Element | null)?.closest("a[href]");
      if (!anchor) {
        return;
      }
      const href = anchor.getAttribute("href") ?? "";
      if (href.startsWith("#")) {
        return;
      }
      if (!window.confirm(discardMessage)) {
        event.preventDefault();
        event.stopPropagation();
      }
    }
    function onLeave(event: BeforeUnloadEvent) {
      if (autosaveRef.current || !dirtyRef.current) {
        return;
      }
      event.preventDefault();
      event.returnValue = "";
    }
    document.addEventListener("click", onClick, true);
    window.addEventListener("beforeunload", onLeave);
    return () => {
      document.removeEventListener("click", onClick, true);
      window.removeEventListener("beforeunload", onLeave);
    };
  }, []);

  function note(text: string, tone: "info" | "error") {
    setMessage(text);
    setMessageTone(tone);
  }

  function toggleSort(key: SortKey) {
    setSort((current) =>
      current?.key === key ? { key, direction: current.direction === "asc" ? "desc" : "asc" } : { key, direction: "asc" },
    );
  }

  function toggleAutosave() {
    setAutosave((current) => {
      const next = !current;
      note(next ? "Auto-Saved enabled" : "Auto-Save disabled", "info");
      return next;
    });
  }

  async function persist(row: ConfigurationRow, value: string) {
    await apiSend(`/api/configurations/${row.id}`, {
      method: "PUT",
      body: JSON.stringify({ value, password: isSecret(row) }),
    });
    setSaved((current) => new Map(current).set(row.id, value));
  }

  function requestReload() {
    if (!autosave && dirtyRef.current && !window.confirm(discardMessage)) {
      return;
    }
    list.reload();
  }

  async function commit(row: ConfigurationRow, raw: string) {
    closed.current = true;
    setEditingId(null);
    const persisted = saved.get(row.id) ?? "";
    if (raw === persisted) {
      if ((values.get(row.id) ?? "") !== raw) {
        setValues((current) => new Map(current).set(row.id, raw));
      }
      return;
    }
    setValues((current) => new Map(current).set(row.id, raw));
    if (!autosave) {
      setMessage(null);
      return;
    }
    setPending(true);
    try {
      await persist(row, raw);
      setMessage(null);
    } catch (error) {
      note(error instanceof ApiError ? error.message : "Salvataggio non riuscito.", "error");
    } finally {
      setPending(false);
    }
  }

  async function saveAll() {
    if (!rows || pending) return;
    const dirty = rows.filter((row) => (values.get(row.id) ?? "") !== (saved.get(row.id) ?? ""));
    if (dirty.length === 0) {
      note("Nessuna modifica da salvare.", "info");
      return;
    }
    setPending(true);
    try {
      for (const row of dirty) {
        const value = values.get(row.id) ?? "";
        await persist(row, value);
      }
      note("Configurazioni salvate.", "info");
    } catch (error) {
      note(error instanceof ApiError ? error.message : "Salvataggio non riuscito.", "error");
    } finally {
      setPending(false);
    }
  }

  return (
    <section className="sheet counter-sheet config-sheet" aria-busy={list.state.status === "loading" || pending}>
      <header className="sheet-head" style={{ marginBlockEnd: "0.7rem" }}>
        <h1>Configurazioni globali</h1>
        <div className="excel-toolbar" style={{ margin: 0 }}>
          <button type="button" className="button button-quiet config-autosave" aria-pressed={autosave} onClick={toggleAutosave}>
            Salvataggio automatico
          </button>
          <button type="button" className="button button-quiet" onClick={requestReload}>
            Ricarica
          </button>
        </div>
      </header>
      {message ? (
        <p className={messageTone === "error" ? "status status-error" : "status"} role={messageTone === "error" ? "alert" : "status"}>
          {message}
        </p>
      ) : null}
      {list.state.status === "loading" && !rows ? <RegistryStatus status="loading" /> : null}
      {list.state.status === "error" ? <RegistryStatus status="error" message={list.state.message} /> : null}
      {list.state.status === "ready" && rows && rows.length === 0 ? <RegistryStatus status="empty" message="Nessuna configurazione." /> : null}
      {rows && rows.length > 0 ? (
        <div className="table-wrap" tabIndex={0} role="region" aria-labelledby="config-caption">
          <table>
            <caption id="config-caption" className="visually-hidden">
              Configurazioni globali
            </caption>
            <colgroup>
              <col className="config-col-key" />
              <col className="config-col-description" />
              <col className="config-col-value" />
            </colgroup>
            <thead>
              <tr>
                {columns.map((column) => {
                  const active = sort?.key === column.key;
                  return (
                    <th key={column.key} scope="col" aria-sort={active ? (sort.direction === "asc" ? "ascending" : "descending") : "none"}>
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
                const current = values.get(row.id) ?? "";
                const dirty = (saved.get(row.id) ?? "") !== current;
                const masked = isSecret(row);
                return (
                  <tr key={row.id} className={selectedId === row.id ? "is-selected" : undefined} onClick={() => setSelectedId(row.id)}>
                    <td className="cell-code" title={row.key} style={{ overflow: "hidden", maxInlineSize: "18rem", inlineSize: "18rem" }}>
                      <span className="col-label">{row.key}</span>
                    </td>
                    <td>{row.description}</td>
                    <td
                      className={dirty ? "counter-dirty" : undefined}
                      onDoubleClick={() => {
                        closed.current = false;
                        setReveal(false);
                        setEditingId(row.id);
                        setMessage(null);
                      }}
                    >
                      {editingId === row.id ? (
                        <span className="config-value-edit">
                          <input
                            aria-label={`Valore ${row.key}`}
                            autoFocus
                            type={masked && !reveal ? "password" : "text"}
                            defaultValue={current}
                            onClick={(event) => event.stopPropagation()}
                            onKeyDown={(event) => {
                              if (event.key === "Escape") {
                                skipBlur.current = true;
                                setEditingId(null);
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
                          {masked ? (
                            <button
                              type="button"
                              className="button button-quiet"
                              onMouseDown={(event) => event.preventDefault()}
                              onClick={() => setReveal((current) => !current)}
                            >
                              {reveal ? "Nascondi" : "Mostra"}
                            </button>
                          ) : null}
                        </span>
                      ) : masked ? (
                        "******"
                      ) : (
                        current
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      ) : null}
      {autosave ? null : (
        <div className="excel-toolbar">
          <button type="button" className="button" disabled={pending} onClick={() => void saveAll()}>
            Salva tutto
          </button>
        </div>
      )}
    </section>
  );
}
