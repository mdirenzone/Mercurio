import type { ReactNode } from "react";
import { formatDateTime, formatDay } from "@/lib/monitoring";

export type CellValue = string | number | null;

export type TableColumn<T> = {
  id: string;
  label: string;
  cell: (row: T) => ReactNode;
  /** Il dato dietro la cella: serve a ordinare e a esportare. Senza, la colonna contiene solo comandi. */
  value?: (row: T) => CellValue;
  /** Le date restano ISO in `value`, così l'ordine è cronologico anche tra giorni e mesi diversi. */
  kind?: "dateTime" | "day";
  /** Colonne che online non si possono ordinare. */
  unsortable?: boolean;
};

export type Sort = { id: string; direction: "asc" | "desc" };

const texts = new Intl.Collator("it", { sensitivity: "base", numeric: true });

/** Come online: una sola colonna per volta, e il secondo clic inverte. */
export function nextSort(current: Sort | null, id: string): Sort {
  return { id, direction: current?.id === id && current.direction === "asc" ? "desc" : "asc" };
}

/** Le righe uguali restano nell'ordine ricevuto dall'API. Una colonna non visibile non ordina. */
export function sortRows<T>(rows: T[], visibleColumns: TableColumn<T>[], sort: Sort | null): T[] {
  const column = sort ? visibleColumns.find((item) => item.id === sort.id) : undefined;
  const value = column?.value;
  if (!sort || !column || !value) {
    return rows;
  }
  const key = (row: T) => (column.kind ? dateKey(value(row)) : value(row));
  return rows.slice().sort((left, right) => {
    const result = compare(key(left), key(right));
    return sort.direction === "asc" ? result : -result;
  });
}

// L'origine scrive 01/01/0001 al posto di una data mancante: a video è vuota e si ordina come vuota.
function dateKey(value: CellValue): CellValue {
  return typeof value === "string" && value.startsWith("0001-") ? null : value;
}

// I valori vuoti sono i più piccoli, come online.
function compare(left: CellValue, right: CellValue): number {
  const leftEmpty = left === null || left === "";
  const rightEmpty = right === null || right === "";
  if (leftEmpty || rightEmpty) {
    return Number(rightEmpty) - Number(leftEmpty);
  }
  if (typeof left === "number" && typeof right === "number") {
    return left - right;
  }
  return texts.compare(String(left), String(right));
}

/** Esporta le righe già filtrate e ordinate, con lo stesso formato di Contatori. */
export function exportExcel<T>(name: string, columns: TableColumn<T>[], rows: T[]) {
  const exported = columns.filter((column) => column.value);
  const head = exported.map((column) => `<th>${escapeText(column.label)}</th>`).join("");
  const body = rows.map((row) => `<tr>${exported.map((column) => excelCell(column, row)).join("")}</tr>`).join("");
  // Il formato testo evita che Excel legga come data, numero o formula un valore come 2916/b, 00123 o =A1.
  const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><style>.text{mso-number-format:"\\@"}br{mso-data-placement:same-cell}</style></head><body><table><thead><tr>${head}</tr></thead><tbody>${body}</tbody></table></body></html>`;

  const url = URL.createObjectURL(new Blob([html], { type: "application/vnd.ms-excel;charset=utf-8" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = `${name}.xls`;
  link.click();
  URL.revokeObjectURL(url);
}

function excelCell<T>(column: TableColumn<T>, row: T): string {
  const value = column.value?.(row) ?? null;
  if (typeof value === "number") {
    return `<td>${value}</td>`;
  }
  const text = column.kind === "dateTime" ? formatDateTime(value) : column.kind === "day" ? formatDay(value) : (value ?? "");
  return `<td class="text">${escapeText(text)}</td>`;
}

function escapeText(value: string): string {
  return value
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/\r\n?|\n/g, "<br>")
    .replace(/\u0018/g, " | ") // separatore dei campi nelle righe dell'host
    .replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f]/g, "");
}
