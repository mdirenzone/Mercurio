"use client";

import { useEffect, useRef, type ReactNode } from "react";
import { encodingNames, newLineNames, quotingNames, separatorNames } from "@/lib/json-profile";
import type { ConversionError, CsvFormat } from "@/lib/json-types";

export function Card({ kicker, title, hint, actions, children }: { kicker?: string; title: string; hint?: ReactNode; actions?: ReactNode; children?: ReactNode }) {
  return (
    <section className="mapping-card" aria-label={title}>
      <div className="mapping-card-head">
        <div className="mapping-card-title">
          {kicker ? <p>{kicker}</p> : null}
          <h3>{title}</h3>
        </div>
        {actions ? <div className="mapping-card-actions">{actions}</div> : null}
      </div>
      {hint ? <p className="mapping-hint">{hint}</p> : null}
      {children}
    </section>
  );
}

export function Steps({ steps, current, enabled, onSelect }: { steps: string[]; current: number; enabled: (index: number) => boolean; onSelect: (index: number) => void }) {
  return (
    <ol className="json-steps" aria-label="Passi">
      {steps.map((label, index) => (
        <li key={label}>
          <button type="button" className={index === current ? "is-current" : index < current ? "is-done" : undefined} aria-current={index === current ? "step" : undefined} disabled={!enabled(index)} onClick={() => onSelect(index)}>
            <span aria-hidden="true">{index + 1}</span>
            {label}
          </button>
        </li>
      ))}
    </ol>
  );
}

export function Notes({ items, tone = "warn", title }: { items: string[]; tone?: "warn" | "error" | "ok"; title?: string }) {
  if (items.length === 0) return null;
  return (
    <div className={`json-notes is-${tone}`} role={tone === "error" ? "alert" : "note"}>
      {title ? <strong>{title}</strong> : null}
      <ul>
        {items.map((item) => (
          <li key={item}>{item}</li>
        ))}
      </ul>
    </div>
  );
}

export function errorText(error: ConversionError): string {
  const place = error.row ? `Riga ${error.row}` : "Documento";
  return `${error.field ? `${place}, ${error.field}` : place}: ${error.message}${error.location ? ` (${error.location})` : ""}`;
}

export function StateBadge({ tone, children }: { tone: "ok" | "todo" | "missing" | "quiet"; children: ReactNode }) {
  return <span className={`json-state is-${tone}`}>{children}</span>;
}

/** Finestra modale: si apre quando è montata e si chiude con Esc o con il pulsante. */
export function Dialog({ title, wide = false, onClose, children }: { title: string; wide?: boolean; onClose: () => void; children: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const dialog = ref.current;
    if (dialog && !dialog.open) dialog.showModal();
  }, []);
  return (
    <dialog ref={ref} className={wide ? "record-dialog catalog-dialog" : "record-dialog record-dialog-wide"} aria-label={title} onClose={onClose}>
      <div className="json-dialog">
        <header className="dialog-head flow-dialog-head">
          <h2>{title}</h2>
          <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={() => ref.current?.close()}>
            <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
              <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
            </svg>
          </button>
        </header>
        {children}
      </div>
    </dialog>
  );
}

export function CsvFormatForm({ csv, locked, onChange }: { csv: CsvFormat; locked: boolean; onChange: (csv: CsvFormat) => void }) {
  const set = (patch: Partial<CsvFormat>) => onChange({ ...csv, ...patch });
  return (
    <>
      {locked ? <p className="mapping-hint">Separatore, intestazione e separatore finale arrivano dallo schema collegato: si cambiano lì.</p> : null}
      <div className="json-fields">
        <label>
          Separatore
          <select value={csv.separator} disabled={locked} onChange={(event) => set({ separator: event.target.value })}>
            {Object.entries(separatorNames).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
        <label>
          Decimali
          <select value={csv.decimalSeparator} onChange={(event) => set({ decimalSeparator: event.target.value })}>
            <option value=",">Virgola</option>
            <option value=".">Punto</option>
          </select>
        </label>
        <label>
          Data
          <input value={csv.dateFormat} onChange={(event) => set({ dateFormat: event.target.value })} />
        </label>
        <label>
          Virgolette
          <select value={csv.quoting} onChange={(event) => set({ quoting: event.target.value as CsvFormat["quoting"] })}>
            {Object.entries(quotingNames).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
        <label>
          Codifica
          <select value={csv.encoding} onChange={(event) => set({ encoding: event.target.value as CsvFormat["encoding"] })}>
            {Object.entries(encodingNames).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
        <label>
          A capo
          <select value={csv.newLine} onChange={(event) => set({ newLine: event.target.value as CsvFormat["newLine"] })}>
            {Object.entries(newLineNames).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
      </div>
      <div className="json-checks">
        <label>
          <input type="checkbox" disabled={locked} checked={csv.header} onChange={(event) => set({ header: event.target.checked })} />
          Prima riga con i nomi delle colonne
        </label>
        <label>
          <input type="checkbox" disabled={locked} checked={csv.trailingSeparator} onChange={(event) => set({ trailingSeparator: event.target.checked })} />
          Separatore anche a fine riga
        </label>
      </div>
    </>
  );
}
