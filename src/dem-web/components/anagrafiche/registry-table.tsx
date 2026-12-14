"use client";

import { useEffect, useId, useState, type ButtonHTMLAttributes, type ReactNode } from "react";
import { createPortal } from "react-dom";

const PAGE_SIZE = 10;

export function ActiveBadge({ active }: { active: boolean }) {
  return <span className={active ? "badge badge-on" : "badge"}>{active ? "Attivo" : "Non attivo"}</span>;
}

export function RegistryStatus({
  status,
  message,
}: {
  status: "loading" | "error" | "empty" | "ready";
  message?: string;
}) {
  if (status === "loading") {
    return (
      <p className="status" aria-busy="true">
        Caricamento in corso.
      </p>
    );
  }
  if (status === "error") {
    return (
      <p className="status status-error" role="alert">
        {message}
      </p>
    );
  }
  if (status === "empty") {
    return <p className="status">{message}</p>;
  }
  return null;
}

export function PresenceMark({ value }: { value: boolean }) {
  const label = value ? "Presente" : "Assente";
  return (
    <span className={value ? "mark mark-yes" : "mark mark-no"} role="img" aria-label={label} title={label}>
      <svg viewBox="0 0 16 16" aria-hidden="true">
        {value ? <path d="M6.1 10.7 3.2 7.8l-1.1 1.1 4 4 7.6-7.6-1.1-1.1z" /> : <path d="M3.6 2.9 2.9 3.6 7.3 8l-4.4 4.4.7.7L8 8.7l4.4 4.4.7-.7L8.7 8l4.4-4.4-.7-.7L8 7.3z" />}
      </svg>
    </span>
  );
}

function ActionIcon({ icon }: { icon: "edit" | "connect" | "open" | "opened" | "delete" | "clone" }) {
  if (icon === "edit") {
    return (
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M12 20h9" />
        <path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L8 18l-4 1 1-4z" />
      </svg>
    );
  }
  if (icon === "connect") {
    return (
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M9 7v4" />
        <path d="M15 7v4" />
        <path d="M8 11h8v3a4 4 0 0 1-8 0z" />
        <path d="M12 18v3" />
      </svg>
    );
  }
  if (icon === "opened") {
    return (
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M2 12s3.5-6 10-6 10 6 10 6-3.5 6-10 6S2 12 2 12z" />
        <circle cx="12" cy="12" r="3" />
      </svg>
    );
  }
  if (icon === "delete") {
    return (
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M4 7h16" />
        <path d="M9 7V5h6v2" />
        <path d="M7 7l1 13h8l1-13" />
      </svg>
    );
  }
  if (icon === "clone") {
    return (
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <rect x="8" y="8" width="12" height="12" rx="2" />
        <path d="M4 16V4h12" />
      </svg>
    );
  }
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      <path d="M14 4h6v6" />
      <path d="M10 14 20 4" />
      <path d="M18 13v6a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h6" />
    </svg>
  );
}

export function RowAction({
  label,
  icon,
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & { label: string; icon: "edit" | "connect" | "open" | "opened" | "delete" | "clone" }) {
  return (
    <button type="button" className="row-action" aria-label={label} {...props}>
      <ActionIcon icon={icon} />
      <span className="row-tip" aria-hidden="true">
        {label}
      </span>
    </button>
  );
}

export type RegistryColumn<T> = {
  id: string;
  label: string;
  filterText: (row: T) => string;
  cell: (row: T) => ReactNode;
  mono?: boolean;
  mark?: boolean;
};

function FilterIcon() {
  return (
    <svg viewBox="0 0 16 16" aria-hidden="true">
      <path d="M1.5 2.5h13l-5 6.2V13l-3 1.2V8.7z" />
    </svg>
  );
}

export function RegistryTable<T>({
  caption,
  rows,
  rowKey,
  columns,
  actions,
  actionsText,
  rowClassName,
}: {
  caption: string;
  rows: T[];
  rowKey: (row: T) => string;
  columns: RegistryColumn<T>[];
  actions: (row: T) => ReactNode;
  actionsText: (row: T) => string;
  rowClassName?: (row: T) => string | undefined;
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
    { id: "actions", label: "Azioni", mark: false, filterable: false as const },
    ...columns.map((column) => ({ id: column.id, label: column.label, mark: Boolean(column.mark), filterable: true as const })),
  ];
  const filterableHeads = heads.filter((head) => head.filterable);

  const filtered = rows.filter((row) =>
    filterableHeads.every((head) => {
      if (!open[head.id]) {
        return true;
      }
      const needle = (values[head.id] ?? "").trim().toLocaleLowerCase();
      if (!needle) {
        return true;
      }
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

  function toggleAllFilters() {
    setPage(0);
    if (allOpen) {
      setValues({});
      setOpen({});
      return;
    }
    setOpen(Object.fromEntries(filterableHeads.map((head) => [head.id, true])));
  }

  const filtersVisible = filterableHeads.some((head) => open[head.id]);

  const filterButton = (
    <button
      type="button"
      className={allOpen ? "table-filters-toggle is-on" : "table-filters-toggle"}
      aria-pressed={allOpen}
      onClick={toggleAllFilters}
    >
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
                const filterActive = Boolean(open[head.id]);
                const headClass = [
                  filterActive || (!head.filterable && filtersVisible) ? "is-filtering" : "",
                  head.mark ? "cell-mark" : "",
                ]
                  .filter(Boolean)
                  .join(" ");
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
              pageRows.map((row) => (
                <tr key={rowKey(row)} className={rowClassName?.(row)}>
                  <td>{actions(row)}</td>
                  {columns.map((column) => (
                    <td key={column.id} className={[column.mono ? "cell-code" : "", column.mark ? "cell-mark" : ""].filter(Boolean).join(" ") || undefined}>
                      {column.cell(row)}
                    </td>
                  ))}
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
          {from}–{to} di {filtered.length}
        </span>
        <button type="button" className="pager-btn" disabled={safePage >= pageCount - 1} onClick={() => setPage(safePage + 1)}>
          Successiva
        </button>
      </nav>
    </div>
  );
}
