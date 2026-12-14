"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError, apiSend } from "@/lib/api";
import type { Company } from "@/lib/types";
import { useResource } from "@/lib/use-resource";
import { CheckField, matchesQuery, SearchField, TextField, useUserInvalid } from "@/components/anagrafiche/fields";
import { ActiveBadge, RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { WarningDialog } from "@/components/anagrafiche/warning-dialog";

type Mode =
  | { kind: "closed" }
  | { kind: "create" }
  | { kind: "edit"; record: Company };

export function CodeDescriptionScreen({
  title,
  intro,
  endpoint,
  createLabel,
  editLabel,
  emptyMessage,
  maxCodeLength,
  maxDescriptionLength,
}: {
  title: string;
  intro: string;
  endpoint: string;
  createLabel: string;
  editLabel: string;
  emptyMessage: string;
  maxCodeLength: number;
  maxDescriptionLength: number;
}) {
  const { state, reload } = useResource<Company[]>(endpoint);
  const [mode, setMode] = useState<Mode>({ kind: "closed" });
  const [serverError, setServerError] = useState<string | null>(null);
  const [warning, setWarning] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const [pending, setPending] = useState(false);
  const [query, setQuery] = useState("");
  const dialogRef = useRef<HTMLDialogElement>(null);
  const formRef = useRef<HTMLFormElement>(null);
  const formKey = mode.kind === "edit" ? mode.record.code : mode.kind;
  useUserInvalid(formRef, formKey);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) {
      return;
    }
    if (mode.kind === "closed") {
      if (dialog.open) {
        dialog.close();
      }
      return;
    }
    if (!dialog.open) {
      dialog.showModal();
    }
  }, [mode]);

  function open(next: Mode) {
    setServerError(null);
    setFieldErrors({});
    setMode(next);
  }

  function close() {
    dialogRef.current?.close();
    setMode({ kind: "closed" });
  }

  async function save(active: boolean) {
    const form = formRef.current;
    if (!form || mode.kind === "closed") {
      return;
    }
    if (!form.checkValidity()) {
      form.reportValidity();
      return;
    }

    const data = new FormData(form);
    const description = String(data.get("description") ?? "");
    setPending(true);
    setServerError(null);
    setFieldErrors({});
    setWarning(null);

    try {
      if (mode.kind === "create") {
        await apiSend(endpoint, {
          method: "POST",
          body: JSON.stringify({
            code: String(data.get("code") ?? ""),
            description,
            active,
          }),
        });
      } else {
        await apiSend(`${endpoint}/${encodeURIComponent(mode.record.code)}`, {
          method: "PUT",
          body: JSON.stringify({ description, active }),
        });
      }
      close();
      reload();
    } catch (error) {
      if (error instanceof ApiError && error.constraint) {
        setWarning(error.message);
      } else if (error instanceof ApiError) {
        setServerError(error.message);
        setFieldErrors(error.fieldErrors);
      } else {
        setServerError("L'operazione non è riuscita.");
      }
    } finally {
      setPending(false);
    }
  }

  const editing = mode.kind === "edit" ? mode.record : null;
  const visible = state.status === "ready" ? state.items.filter((item) => matchesQuery(query, [item.code, item.description])) : [];

  return (
    <section className="sheet" aria-busy={state.status === "loading"}>
      <header className="sheet-head">
        <div>
          <h1>{title}</h1>
          <p>{intro}</p>
        </div>
        <button type="button" className="button" onClick={() => open({ kind: "create" })}>
          {createLabel}
        </button>
      </header>

      {state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {state.status === "error" ? <RegistryStatus status="error" message={state.message} /> : null}
      {state.status === "ready" && state.items.length === 0 ? (
        <RegistryStatus status="empty" message={emptyMessage} />
      ) : null}

      {state.status === "ready" && state.items.length > 0 ? (
        <SearchField id={`${endpoint}-search`} label="Cerca" value={query} onChange={setQuery} />
      ) : null}

      {state.status === "ready" && state.items.length > 0 && visible.length === 0 ? (
        <RegistryStatus status="empty" message="Nessun risultato." />
      ) : null}

      {visible.length > 0 ? (
        <RegistryTable
          caption={title}
          rows={visible}
          rowKey={(item) => item.code}
          actionsText={() => "Modifica"}
          actions={(item) => <RowAction label="Modifica" icon="edit" onClick={() => open({ kind: "edit", record: item })} />}
          columns={[
            { id: "code", label: "Codice", mono: true, filterText: (item) => item.code, cell: (item) => item.code },
            { id: "description", label: "Descrizione", filterText: (item) => item.description, cell: (item) => item.description },
            {
              id: "status",
              label: "Stato",
              filterText: (item) => (item.active ? "Attivo" : "Non attivo"),
              cell: (item) => <ActiveBadge active={item.active} />,
            },
          ]}
        />
      ) : null}

      <dialog ref={dialogRef} className="record-dialog" aria-labelledby="scheda-titolo" onClose={() => setMode({ kind: "closed" })}>
        {mode.kind === "closed" ? null : (
          <form
            key={formKey}
            ref={formRef}
            onSubmit={(event) => {
              event.preventDefault();
              const data = new FormData(event.currentTarget);
              void save(data.get("active") === "on");
            }}
          >
            <header className="dialog-head">
              <h2 id="scheda-titolo">{editing ? editLabel : createLabel}</h2>
            </header>
            {serverError ? (
              <p className="status status-error" role="alert">
                {serverError}
              </p>
            ) : null}
            <TextField
              id="code"
              name="code"
              label="Codice"
              required
              readOnly={Boolean(editing)}
              maxLength={maxCodeLength}
              defaultValue={editing?.code ?? ""}
              error={fieldErrors.code?.[0]}
            />
            <TextField
              id="description"
              name="description"
              label="Descrizione"
              required
              maxLength={maxDescriptionLength}
              defaultValue={editing?.description ?? ""}
              error={fieldErrors.description?.[0]}
            />
            <CheckField id="active" name="active" label="Attivo" defaultChecked={editing?.active ?? false} />
            <div className="dialog-actions">
              <button type="submit" className="button" disabled={pending}>
                Salva
              </button>
              {editing?.active ? (
                <button
                  type="button"
                  className="button button-quiet"
                  disabled={pending}
                  onClick={() => void save(false)}
                >
                  Disattiva
                </button>
              ) : null}
              <button type="button" className="button button-quiet" onClick={close}>
                Annulla
              </button>
            </div>
          </form>
        )}
      </dialog>
      <WarningDialog message={warning} onClose={() => setWarning(null)} />
    </section>
  );
}
