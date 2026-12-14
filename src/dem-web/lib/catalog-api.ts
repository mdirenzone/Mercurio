import { authStorage, notifyUnauthorized } from "@/lib/auth";
import { ApiError, consoleHeaders } from "@/lib/api";

export async function catalogForm<T>(path: string, body: FormData): Promise<T> {
  const token = authStorage.getToken();
  const response = await fetch(path, {
    method: "POST",
    body,
    cache: "no-store",
    headers: {
      Accept: "application/json",
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...consoleHeaders(),
    },
  });
  if (response.status === 401) {
    notifyUnauthorized();
    throw new ApiError("Sessione scaduta. Accedi di nuovo.");
  }
  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as { title?: string; detail?: string; errors?: Record<string, string[]> } | null;
    throw new ApiError(problem?.detail || problem?.title || "L'operazione non è riuscita.", problem?.errors ?? {});
  }
  return (await response.json()) as T;
}
