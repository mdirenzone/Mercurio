export type MonitoringView = "flows" | "po";

export type TreeNode = {
  id: string;
  type: "C" | "P" | "A" | "D";
  text: string;
  companyId: number;
  plantId: number | null;
  actorId: number | null;
  docTypeId: number | null;
  flowId: number | null;
  children: TreeNode[];
};

export type Option = { id: number; label: string };

export type MonitoringTree = {
  nodes: TreeNode[];
  companies: Option[];
  plants: Option[];
  actors: Option[];
};

/** A vuota, P pending, O tutte OK, K nessuna OK, E esiti misti. */
export type CellState = "A" | "P" | "O" | "K" | "E";

export type MonitorCell = { count: number; state: CellState; excluded: number };

export type MonitorGrid = {
  days: string[];
  hours: { hour: number; cells: MonitorCell[] }[];
};

export type TransmissionStatus = "OK" | "KO" | "Pending" | "ErrGiallo";

export type Transmission = {
  id: number;
  status: TransmissionStatus;
  processedAt: string | null;
  docKey: string | null;
  masterInfo: string | null;
  deliveryType: string | null;
  receivedAt: string | null;
  flowId: number | null;
  eventType: number;
  eventTypeDescription: string | null;
  company: string;
  plant: string;
  actor: string;
  docType: string | null;
};

export type Transmissions = { rows: Transmission[]; truncated: boolean };

export type LogEvent = {
  id: number;
  transmissionId: number;
  date: string | null;
  type: string | null;
  description: string | null;
  source: string | null;
  sourceDetail: string | null;
  userId: number;
  sourceCode: number | null;
  resultCode: number | null;
  errorCode: number | null;
  errorDescription: string | null;
  hostError: string | null;
};

export type TransmissionDetail = {
  id: number;
  flowDescription: string | null;
  files: { id: number; flowData: string | null; fileName: string | null }[];
  events: LogEvent[];
};

export type HostError = { id: number; date: string | null; text: string | null; log: string | null };

export type SyncStatus = { lastOk: string | null; stale: boolean };

/** Nodo su cui lavora Monitor, con il filtro attivi in vigore quando è stato letto. */
export type Scope = { node: TreeNode; path: string; activeOnly: boolean };

export type TransmissionQuery = { title: string; path: string | null; day?: string; hour?: number };

export const WINDOW_DAYS = 7;

export const unavailableAction =
  "Non disponibile: i servizi RX/TX leggono il database online, non questa copia. Usa la console online.";

export function monitoringPath(resource: string, params: Record<string, string | number | boolean | null | undefined>): string {
  const query = new URLSearchParams();
  for (const [name, value] of Object.entries(params)) {
    if (value !== null && value !== undefined) {
      query.set(name, String(value));
    }
  }
  return `/api/monitoring/${resource}?${query}`;
}

export function scopeParams(scope: Scope, view: MonitoringView) {
  const { companyId, plantId, actorId, docTypeId } = scope.node;
  return { view, companyId, plantId, actorId, docTypeId, activeOnly: scope.activeOnly };
}

function pad(value: number): string {
  return String(value).padStart(2, "0");
}

export function todayIso(): string {
  const now = new Date();
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
}

export function addDays(iso: string, days: number): string {
  const [year, month, day] = iso.split("-").map(Number);
  return new Date(Date.UTC(year, month - 1, day + days)).toISOString().slice(0, 10);
}

export function windowDays(lastDay: string): string[] {
  return Array.from({ length: WINDOW_DAYS }, (_, index) => addDays(lastDay, index + 1 - WINDOW_DAYS));
}

/** Le date arrivano come ora locale dell'origine, senza fuso: si riscrivono, non si convertono. */
export function formatDay(iso: string | null): string {
  if (!iso || iso.startsWith("0001-")) {
    return "";
  }
  const [year, month, day] = iso.slice(0, 10).split("-");
  return `${day}/${month}/${year}`;
}

export function formatDateTime(iso: string | null): string {
  const day = formatDay(iso);
  return day && iso ? `${day} ${iso.slice(11, 19)}` : "";
}

export function formatHour(hour: number): string {
  return `${pad(hour)}:00`;
}
