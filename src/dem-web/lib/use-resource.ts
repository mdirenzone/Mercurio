"use client";

import { useCallback, useEffect, useState } from "react";
import { apiGet } from "@/lib/api";

export type ResourceState<T> =
  | { status: "idle" }
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; items: T };

type FetchResult<T> = {
  path: string;
  request: number;
  state: Extract<ResourceState<T>, { status: "error" | "ready" }>;
};

// React, in sviluppo, esegue l'effetto e lo smonta subito. La fetch parte al tick
// successivo, così quello smontaggio non annulla la query Oracle già in corso.
export function scheduleAbortable(start: (signal: AbortSignal) => void) {
  const controller = new AbortController();
  const handle = window.setTimeout(() => start(controller.signal), 0);
  return () => {
    window.clearTimeout(handle);
    controller.abort();
  };
}

export function useResource<T>(path: string | null) {
  const [request, setRequest] = useState(0);
  const [result, setResult] = useState<FetchResult<T> | null>(null);
  const reload = useCallback(() => setRequest((value) => value + 1), []);

  useEffect(() => {
    if (!path) {
      return;
    }

    const currentPath = path;
    const currentRequest = request;

    return scheduleAbortable((signal) => {
      apiGet<T>(path, signal)
        .then((items) => {
          if (!signal.aborted) {
            setResult({ path: currentPath, request: currentRequest, state: { status: "ready", items } });
          }
        })
        .catch((error: unknown) => {
          if (signal.aborted) {
            return;
          }
          const message = error instanceof Error ? error.message : "Errore imprevisto.";
          setResult({ path: currentPath, request: currentRequest, state: { status: "error", message } });
        });
    });
  }, [path, request]);

  const state: ResourceState<T> = !path
    ? { status: "idle" }
    : result && result.path === path && result.request === request
      ? result.state
      : { status: "loading" };

  return { state, reload };
}
