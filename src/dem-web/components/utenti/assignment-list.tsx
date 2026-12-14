"use client";

import { useEffect, useId, useRef, useState, type KeyboardEvent as ReactKeyboardEvent, type ReactNode } from "react";
import { ApiError, apiSend } from "@/lib/api";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { RegistryStatus } from "@/components/anagrafiche/registry-table";
import { WarningDialog } from "@/components/anagrafiche/warning-dialog";

export type AssignmentRow = {
  id: number;
  label: string;
  detail?: string;
  assigned: boolean;
  plantIds?: number[];
  plantId?: number | null;
};

export function AssignmentList({
  title,
  path,
  rows,
  empty,
  disabled,
  saveLabel,
  toolbar,
  include,
  onSaved,
  onFilter,
  selectedId,
  searchMenu = false,
  savedMessage = "Associazione salvata.",
}: {
  title: string;
  path: string;
  rows: AssignmentRow[];
  empty: string;
  disabled?: boolean;
  saveLabel: string;
  toolbar?: ReactNode;
  include?: (row: AssignmentRow) => boolean;
  onSaved?: () => void;
  onFilter?: (row: AssignmentRow) => void;
  selectedId?: number | null;
  searchMenu?: boolean;
  savedMessage?: string;
}) {
  const [checked, setChecked] = useState(() => rows.filter((row) => row.assigned).map((row) => row.id));
  const [query, setQuery] = useState("");
  const [serverError, setServerError] = useState<string | null>(null);
  const [warning, setWarning] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [saved, setSaved] = useState(false);
  const pool = include ? rows.filter(include) : rows;
  const visible = pool.filter((row) => matchesQuery(query, [row.label, row.detail]));

  function toggle(id: number) {
    setSaved(false);
    setChecked((current) => (current.includes(id) ? current.filter((item) => item !== id) : [...current, id]));
  }

  async function save() {
    setPending(true);
    setServerError(null);
    setWarning(null);
    setSaved(false);
    try {
      const body = path.endsWith("/rules")
        ? { ruleIds: checked }
        : path.endsWith("/plants")
          ? { plantIds: checked }
          : path.endsWith("/actors")
            ? { actorIds: checked }
            : path.endsWith("/flows")
              ? { flowIds: checked }
              : { actorPlantIds: checked };
      await apiSend(path, { method: "PUT", body: JSON.stringify(body) });
      setSaved(true);
      onSaved?.();
    } catch (error) {
      if (error instanceof ApiError && error.constraint) {
        setWarning(error.message);
      } else {
        setServerError(error instanceof ApiError ? error.message : "L'operazione non è riuscita.");
      }
    } finally {
      setPending(false);
    }
  }

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault();
        void save();
      }}
    >
      <h2 className="panel-title">{title}</h2>
      {toolbar}
      {pool.length > 0 && !searchMenu ? (
        <SearchField id={`${path.replaceAll("/", "-")}-search`} label="Cerca" value={query} onChange={setQuery} />
      ) : null}
      {serverError ? (
        <p className="status status-error" role="alert">
          {serverError}
        </p>
      ) : null}
      {saved ? (
        <p className="status" role="status">
          {savedMessage}
        </p>
      ) : null}
      {pool.length === 0 ? <RegistryStatus status="empty" message={empty} /> : null}
      {searchMenu && pool.length > 0 ? (
        <AssignmentMenu
          title={title}
          path={path}
          rows={pool}
          checked={checked}
          onToggle={toggle}
          onFilter={onFilter}
          selectedId={selectedId}
        />
      ) : null}
      {!searchMenu && pool.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
      {!searchMenu && visible.length > 0 ? (
        <ul className="check-list">
          {visible.map((row) => (
            <li key={row.id} className={selectedId === row.id ? "row-selected" : undefined}>
              <input
                id={`${path.replaceAll("/", "-")}-${row.id}`}
                type="checkbox"
                checked={checked.includes(row.id)}
                onChange={() => toggle(row.id)}
              />
              <label htmlFor={`${path.replaceAll("/", "-")}-${row.id}`}>
                {row.label}
                {row.detail ? <span className="check-detail">{` · ${row.detail}`}</span> : null}
              </label>
              {onFilter ? (
                <button type="button" className="button button-quiet" onClick={() => onFilter(row)}>
                  {selectedId === row.id ? "Filtrato" : "Filtra"}
                </button>
              ) : null}
            </li>
          ))}
        </ul>
      ) : null}
      <div className="dialog-actions">
        <button type="submit" className="button" disabled={pending || disabled}>
          {saveLabel}
        </button>
      </div>
      <WarningDialog message={warning} onClose={() => setWarning(null)} />
    </form>
  );
}

function AssignmentMenu({
  title,
  path,
  rows,
  checked,
  onToggle,
  onFilter,
  selectedId,
}: {
  title: string;
  path: string;
  rows: AssignmentRow[];
  checked: number[];
  onToggle: (id: number) => void;
  onFilter?: (row: AssignmentRow) => void;
  selectedId?: number | null;
}) {
  const listId = useId();
  const rootRef = useRef<HTMLDivElement>(null);
  const searchRef = useRef<HTMLInputElement>(null);
  const listRef = useRef<HTMLUListElement>(null);
  const stick = useRef(false);
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState("");
  const [cursor, setCursor] = useState<number | null>(null);
  const [pinned, setPinned] = useState<number[]>([]);
  const visible = orderedAssignments(rows, query, pinned);
  const chosen = rows.filter((row) => checked.includes(row.id));
  const summary = chosen.length > 0 ? chosen.map((row) => row.label).join(", ") : "";
  const current = cursor == null || visible.length === 0 ? -1 : Math.min(cursor, visible.length - 1);
  const activeRow = current >= 0 ? visible[current] : undefined;
  const activeId = activeRow ? `${listId}-option-${activeRow.id}` : undefined;
  const needle = query.trim();

  function closeMenu() {
    setOpen(false);
    setQuery("");
    setCursor(null);
  }

  function reveal() {
    setPinned(checked);
    setCursor(null);
    setOpen(true);
  }

  useEffect(() => {
    if (!open) {
      return;
    }
    searchRef.current?.focus();
    function onClick(event: MouseEvent) {
      if (!rootRef.current?.contains(event.target as Node)) {
        setOpen(false);
        setQuery("");
        setCursor(null);
      }
    }
    function onKeyDown(event: KeyboardEvent) {
      if (event.key !== "Escape") {
        return;
      }
      event.preventDefault();
      event.stopPropagation();
      setOpen(false);
      setQuery("");
      setCursor(null);
    }
    document.addEventListener("click", onClick);
    document.addEventListener("keydown", onKeyDown, true);
    return () => {
      document.removeEventListener("click", onClick);
      document.removeEventListener("keydown", onKeyDown, true);
    };
  }, [open]);

  useEffect(() => {
    if (!open || !stick.current || !activeId) {
      return;
    }
    stick.current = false;
    const option = document.getElementById(activeId);
    const list = listRef.current;
    if (!option || !list) {
      return;
    }
    const listRect = list.getBoundingClientRect();
    const optionRect = option.getBoundingClientRect();
    if (optionRect.top < listRect.top) {
      list.scrollTop -= listRect.top - optionRect.top;
    } else if (optionRect.bottom > listRect.bottom) {
      list.scrollTop += optionRect.bottom - listRect.bottom;
    }
  }, [open, activeId]);

  useEffect(() => {
    if (listRef.current) {
      listRef.current.scrollTop = 0;
    }
  }, [needle]);

  function moveActive(next: number) {
    const last = Math.max(visible.length - 1, 0);
    const safe = Math.max(0, Math.min(next, last));
    setCursor((index) => {
      if (index === safe) {
        return index;
      }
      stick.current = true;
      return safe;
    });
  }

  function onSearchKeyDown(event: ReactKeyboardEvent<HTMLInputElement>) {
    if (event.key === "ArrowDown") {
      event.preventDefault();
      if (!open) {
        reveal();
        return;
      }
      moveActive(current < 0 ? 0 : current + 1);
      return;
    }
    if (event.key === "ArrowUp") {
      event.preventDefault();
      if (!open) {
        reveal();
        return;
      }
      moveActive(current < 0 ? 0 : current - 1);
      return;
    }
    if (event.key === "Enter") {
      event.preventDefault();
      if (!open) {
        reveal();
        return;
      }
      if (activeRow) {
        onToggle(activeRow.id);
      }
    }
  }

  return (
    <div className="assign-menu" ref={rootRef}>
      <style>{`
        .assign-menu { margin-block: 0.35rem 0.7rem; }
        .assign-menu-field { position: relative; }
        .assign-menu-search {
          margin: 0;
          padding-right: 2.4rem;
        }
        .assign-menu-search::-webkit-search-cancel-button { display: none; }
        .assign-menu-chosen {
          margin: 0 0 0.35rem;
          overflow: hidden;
          color: var(--muted);
          font-size: 0.82rem;
          text-overflow: ellipsis;
          white-space: nowrap;
        }
        .assign-menu-icon {
          position: absolute;
          top: 50%;
          right: 0.35rem;
          display: grid;
          place-items: center;
          width: 1.7rem;
          height: 1.7rem;
          min-height: 0;
          padding: 0;
          border: 0;
          border-radius: 0.45rem;
          background: transparent;
          color: var(--muted);
          font: inherit;
          font-size: 1rem;
          line-height: 1;
          cursor: pointer;
          transform: translateY(-50%);
        }
        .assign-menu-icon:hover { background: var(--a-50); color: var(--ink); }
        .assign-menu-chevron::before {
          content: "";
          display: block;
          width: 0.42rem;
          height: 0.42rem;
          border-right: 2px solid currentColor;
          border-bottom: 2px solid currentColor;
          transform: translateY(-0.12rem) rotate(45deg);
        }
        .assign-menu-chevron[aria-expanded="true"]::before {
          transform: translateY(0.1rem) rotate(225deg);
        }
        .assign-menu-panel {
          margin-top: 0.35rem;
          padding: 0.4rem;
          border: 1px solid #c5d8f2;
          border-radius: 0.75rem;
          background: #fff;
          box-shadow: 0 12px 32px rgb(23 32 51 / 0.12);
        }
        .assign-menu-count {
          margin: 0.15rem 0.4rem 0.35rem;
          color: var(--muted);
          font-size: 0.78rem;
        }
        .assign-menu .assign-menu-list {
          max-height: 16rem;
          margin: 0;
          overflow: auto;
        }
        .assign-menu .assign-menu-list li {
          min-height: 2.15rem;
          margin: 0;
          padding: 0.2rem 0.4rem;
          gap: 0.45rem;
          border-color: transparent;
          cursor: pointer;
        }
        .assign-menu .assign-menu-list li:hover {
          background: var(--a-50);
          border-color: transparent;
        }
        .assign-menu .assign-menu-list li:has(input:checked),
        .assign-menu .assign-menu-list li:has(input:checked):hover {
          background: var(--ok-bg);
          border-color: transparent;
        }
        .assign-menu .assign-menu-list input {
          width: 0.95rem;
          height: 0.95rem;
          min-height: 0;
          pointer-events: none;
        }
        .assign-menu-text {
          display: flex;
          flex: 1;
          align-items: baseline;
          gap: 0.35rem;
          min-width: 0;
        }
        .assign-menu-label,
        .assign-menu-detail {
          overflow: hidden;
          text-overflow: ellipsis;
          white-space: nowrap;
        }
        .assign-menu-label { flex: 1 1 auto; min-width: 0; }
        .assign-menu-detail {
          flex: 0 1 46%;
          min-width: 0;
          color: var(--muted);
          font-size: 0.78rem;
        }
        .assign-menu-list mark {
          background: color-mix(in oklab, var(--a-300) 75%, white);
          color: inherit;
          border-radius: 0.15rem;
        }
        .assign-menu .assign-menu-list li.assign-menu-active {
          outline: 2px solid var(--a-400);
          outline-offset: -2px;
        }
        .assign-menu-filter {
          flex: 0 0 auto;
          min-height: 0;
          margin-left: auto;
          padding: 0.12rem 0.5rem;
          border: 1px solid var(--a-200);
          border-radius: 999px;
          background: #fff;
          color: var(--teal-ink);
          font: inherit;
          font-size: 0.72rem;
          font-weight: 650;
          line-height: 1.35;
          cursor: pointer;
        }
        .assign-menu-filter:hover { background: var(--a-50); }
        .assign-menu-filter[aria-pressed="true"] {
          border-color: transparent;
          background: var(--a-600);
          color: white;
        }
      `}</style>
      <p className="assign-menu-chosen" title={summary || undefined}>
        {summary || "Nessuna selezione"}
      </p>
      <div className="assign-menu-field">
        <input
          ref={searchRef}
          id={`${path.replaceAll("/", "-")}-menu-search`}
          className="assign-menu-search"
          type="search"
          role="combobox"
          aria-label={`Cerca in ${title}`}
          aria-expanded={open}
          aria-controls={open ? listId : undefined}
          aria-autocomplete="list"
          aria-activedescendant={open ? activeId : undefined}
          placeholder="Cerca"
          value={query}
          autoComplete="off"
          spellCheck={false}
          onFocus={() => {
            if (!open) {
              reveal();
            }
          }}
          onChange={(event) => {
            const value = event.target.value;
            setQuery(value);
            if (!value.trim()) {
              setPinned(checked);
              setCursor(null);
            } else {
              setCursor(0);
            }
            if (!open) {
              setPinned(checked);
              setOpen(true);
            }
          }}
          onKeyDown={onSearchKeyDown}
        />
        {needle ? (
          <button
            type="button"
            className="assign-menu-icon"
            aria-label="Cancella ricerca"
            onMouseDown={(event) => event.preventDefault()}
            onClick={() => {
              setQuery("");
              setPinned(checked);
              setCursor(null);
              setOpen(true);
              searchRef.current?.focus();
            }}
          >
            ×
          </button>
        ) : (
          <button
            type="button"
            className="assign-menu-icon assign-menu-chevron"
            aria-label={open ? "Chiudi elenco" : "Apri elenco"}
            aria-expanded={open}
            onMouseDown={(event) => event.preventDefault()}
            onClick={() => {
              if (open) {
                closeMenu();
                return;
              }
              reveal();
            }}
          />
        )}
      </div>
      {open ? (
        <div className="assign-menu-panel">
          {needle ? (
            <p className="assign-menu-count">
              {visible.length === 0 ? "Nessun risultato" : visible.length === 1 ? "1 risultato" : `${visible.length} risultati`}
            </p>
          ) : null}
          {visible.length > 0 ? (
            <ul ref={listRef} id={listId} className="check-list assign-menu-list" role="listbox" aria-multiselectable="true">
              {visible.map((row, index) => {
                const isChecked = checked.includes(row.id);
                const filtering = selectedId === row.id;
                return (
                  <li
                    key={row.id}
                    id={`${listId}-option-${row.id}`}
                    role="option"
                    aria-selected={isChecked}
                    className={[filtering ? "row-selected" : "", index === current ? "assign-menu-active" : ""].filter(Boolean).join(" ") || undefined}
                    onMouseEnter={() => setCursor(index)}
                    onMouseDown={(event) => event.preventDefault()}
                    onClick={(event) => {
                      if ((event.target as HTMLElement).closest("[data-filter]")) {
                        return;
                      }
                      onToggle(row.id);
                    }}
                  >
                    <input type="checkbox" checked={isChecked} tabIndex={-1} aria-hidden="true" onChange={() => onToggle(row.id)} />
                    <span className="assign-menu-text">
                      <span className="assign-menu-label">{renderMatch(row.label, needle)}</span>
                      {row.detail ? <span className="assign-menu-detail">{renderMatch(row.detail, needle)}</span> : null}
                    </span>
                    {onFilter ? (
                      <button
                        type="button"
                        data-filter=""
                        className="assign-menu-filter"
                        aria-pressed={filtering}
                        title={filtering ? "Contesto attuale per attori e flussi" : "Usa come contesto per attori e flussi"}
                        onMouseDown={(event) => event.preventDefault()}
                        onClick={(event) => {
                          event.stopPropagation();
                          onFilter(row);
                          closeMenu();
                        }}
                      >
                        {filtering ? "Filtrato" : "Filtra"}
                      </button>
                    ) : null}
                  </li>
                );
              })}
            </ul>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}

function orderedAssignments(rows: AssignmentRow[], query: string, pinned: number[]) {
  const needle = query.trim().toLocaleLowerCase();
  const indexed = rows.map((row, index) => ({ row, index }));
  if (!needle) {
    const selected = new Set(pinned);
    return indexed
      .sort((a, b) => Number(selected.has(b.row.id)) - Number(selected.has(a.row.id)) || a.index - b.index)
      .map((item) => item.row);
  }
  return indexed
    .map((item) => ({ ...item, rank: matchRank(item.row, needle) }))
    .filter((item) => item.rank < 2)
    .sort((a, b) => a.rank - b.rank || a.index - b.index)
    .map((item) => item.row);
}

function matchRank(row: AssignmentRow, needle: string) {
  let best = 2;
  for (const part of [row.label, row.detail]) {
    if (!part) {
      continue;
    }
    const text = part.toLocaleLowerCase();
    const words = text.split(/[^\p{L}\p{N}]+/u).filter(Boolean);
    if (text.startsWith(needle) || words.some((word) => word.startsWith(needle))) {
      return 0;
    }
    if (text.includes(needle) || words.some((word) => word.includes(needle))) {
      best = 1;
    }
  }
  return best;
}

function renderMatch(text: string, needle: string) {
  const query = needle.trim().toLocaleLowerCase();
  if (!query) {
    return text;
  }
  const hay = text.toLocaleLowerCase();
  if (hay.length !== text.length) {
    return text;
  }
  const at = hay.indexOf(query);
  if (at < 0) {
    return text;
  }
  return (
    <>
      {text.slice(0, at)}
      <mark>{text.slice(at, at + query.length)}</mark>
      {text.slice(at + query.length)}
    </>
  );
}
