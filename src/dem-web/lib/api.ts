import { authStorage, notifyUnauthorized } from "@/lib/auth";

export class ApiError extends Error {
  readonly fieldErrors: Record<string, string[]>;
  readonly constraint: boolean;

  constructor(message: string, fieldErrors: Record<string, string[]> = {}, constraint = false) {
    super(message);
    this.name = "ApiError";
    this.fieldErrors = fieldErrors;
    this.constraint = constraint;
  }
}

type ProblemBody = {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
  constraint?: boolean;
};

export async function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  return apiSend<T>(path, { method: "GET", signal });
}

export function consoleHeaders(): Record<string, string> {
  if (typeof window === "undefined") {
    return {};
  }
  const key = "dem-console-session";
  let session = window.sessionStorage.getItem(key);
  if (!session) {
    const alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";
    const bytes = new Uint8Array(24);
    crypto.getRandomValues(bytes);
    session = Array.from(bytes, (value) => alphabet[value % alphabet.length]).join("");
    window.sessionStorage.setItem(key, session);
  }
  return {
    "X-Console-Session": session,
    "X-Console-Screen": `${window.screen.width}, ${window.screen.height}`,
  };
}

export async function apiSend<T>(path: string, init: RequestInit = {}): Promise<T> {
  const token = authStorage.getToken();
  let response: Response;
  try {
    response = await fetch(path, {
      ...init,
      cache: "no-store",
      headers: {
        Accept: "application/problem+json, application/json",
        ...(init.body ? { "Content-Type": "application/json" } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...consoleHeaders(),
        ...init.headers,
      },
    });
  } catch (error) {
    if (error instanceof DOMException && error.name === "AbortError") {
      throw error;
    }
    throw new ApiError("L'API non risponde. Avvia Dem.Api e ricarica la pagina.");
  }

  if (response.status === 401) {
    notifyUnauthorized();
    throw new ApiError("Sessione scaduta. Accedi di nuovo.");
  }

  if (response.ok) {
    if (response.status === 204) {
      return undefined as T;
    }
    return (await response.json()) as T;
  }

  const problem = (await response.json().catch(() => null)) as ProblemBody | null;
  const fieldErrors = problem?.errors ?? {};
  const constraint = problem?.constraint === true || response.status === 409;
  const firstField = Object.values(fieldErrors).flat()[0];
  const message = constraint
    ? problem?.detail || problem?.title || "L'operazione non è consentita."
    : firstField || problem?.detail || problem?.title || "L'operazione non è riuscita.";
  throw new ApiError(message, fieldErrors, constraint);
}

export function resourcePath(base: string, code: string): string {
  return `${base}/${encodeURIComponent(code)}`;
}
