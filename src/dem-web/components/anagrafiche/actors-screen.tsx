"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError, apiSend, resourcePath } from "@/lib/api";
import type { Actor, Company } from "@/lib/types";
import { useResource } from "@/lib/use-resource";
import { CheckField, matchesQuery, SearchField, selectableCompanies, SelectField, TextField, useUserInvalid } from "@/components/anagrafiche/fields";
import { ActiveBadge, RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { WarningDialog } from "@/components/anagrafiche/warning-dialog";

type Mode = { kind: "closed" } | { kind: "create" } | { kind: "edit"; record: Actor };

export function ActorsScreen() {
  const actors = useResource<Actor[]>("/api/actors");
  const companies = useResource<Company[]>("/api/companies");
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

  const editing = mode.kind === "edit" ? mode.record : null;
  const companyOptions = selectableCompanies(
    companies.state.status === "ready" ? companies.state.items : [],
    editing?.companyCode ?? "",
  );
  const visible = actors.state.status === "ready"
    ? actors.state.items.filter((actor) => matchesQuery(query, [actor.companyCode, actor.code, actor.description]))
    : [];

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
    const body = {
      companyCode: String(data.get("companyCode") ?? ""),
      description: String(data.get("description") ?? ""),
      active,
    };
    setPending(true);
    setServerError(null);
    setFieldErrors({});
    setWarning(null);

    try {
      if (mode.kind === "create") {
        await apiSend("/api/actors", {
          method: "POST",
          body: JSON.stringify({ ...body, code: String(data.get("code") ?? "") }),
        });
      } else {
        await apiSend(resourcePath("/api/actors", mode.record.code), {
          method: "PUT",
          body: JSON.stringify(body),
        });
      }
      dialogRef.current?.close();
      actors.reload();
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

  return (
    <section className="sheet" aria-busy={actors.state.status === "loading"}>
      <header className="sheet-head">
        <div>
          <h1>Attori</h1>
          <p>L&apos;azienda si sceglie dall&apos;elenco. Il codice non si modifica dopo la creazione.</p>
        </div>
        <button
          type="button"
          className="button"
          onClick={() => {
            setServerError(null);
            setFieldErrors({});
            setMode({ kind: "create" });
          }}
        >
          Nuovo attore
        </button>
      </header>

      {companies.state.status === "error" ? <RegistryStatus status="error" message={companies.state.message} /> : null}
      {actors.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {actors.state.status === "error" ? <RegistryStatus status="error" message={actors.state.message} /> : null}
      {actors.state.status === "ready" && actors.state.items.length === 0 ? (
        <RegistryStatus status="empty" message="Nessun attore." />
      ) : null}

      {actors.state.status === "ready" && actors.state.items.length > 0 ? (
        <SearchField id="actors-search" label="Cerca" value={query} onChange={setQuery} />
      ) : null}
      {actors.state.status === "ready" && actors.state.items.length > 0 && visible.length === 0 ? (
        <RegistryStatus status="empty" message="Nessun risultato." />
      ) : null}

      {visible.length > 0 ? (
        <RegistryTable
          caption="Attori"
          rows={visible}
          rowKey={(actor) => `${actor.companyCode}-${actor.code}`}
          actionsText={() => "Modifica"}
          actions={(actor) => (
            <RowAction
              label="Modifica"
              icon="edit"
              onClick={() => {
                setServerError(null);
                setFieldErrors({});
                setMode({ kind: "edit", record: actor });
              }}
            />
          )}
          columns={[
            { id: "company", label: "Azienda", mono: true, filterText: (actor) => actor.companyCode, cell: (actor) => actor.companyCode },
            { id: "code", label: "Codice", mono: true, filterText: (actor) => actor.code, cell: (actor) => actor.code },
            { id: "description", label: "Descrizione", filterText: (actor) => actor.description, cell: (actor) => actor.description },
            {
              id: "status",
              label: "Stato",
              filterText: (actor) => (actor.active ? "Attivo" : "Non attivo"),
              cell: (actor) => <ActiveBadge active={actor.active} />,
            },
          ]}
        />
      ) : null}

      <dialog ref={dialogRef} className="record-dialog" aria-labelledby="scheda-attore" onClose={() => setMode({ kind: "closed" })}>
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
              <h2 id="scheda-attore">{editing ? "Modifica attore" : "Nuovo attore"}</h2>
            </header>
            {serverError ? (
              <p className="status status-error" role="alert">
                {serverError}
              </p>
            ) : null}
            <SelectField
              id="companyCode"
              name="companyCode"
              label="Azienda"
              defaultValue={editing?.companyCode ?? ""}
              error={fieldErrors.companyCode?.[0]}
            >
              <option value="">Nessuna</option>
              {companyOptions.map((company) => (
                <option key={company.code} value={company.code}>
                  {company.code} · {company.description}
                </option>
              ))}
            </SelectField>
            <TextField
              id="code"
              name="code"
              label="Codice"
              required
              readOnly={Boolean(editing)}
              maxLength={10}
              defaultValue={editing?.code ?? ""}
              error={fieldErrors.code?.[0]}
            />
            <TextField
              id="description"
              name="description"
              label="Descrizione"
              required
              maxLength={255}
              defaultValue={editing?.description ?? ""}
              error={fieldErrors.description?.[0]}
            />
            <CheckField id="active" name="active" label="Attivo" defaultChecked={editing?.active ?? false} />
            <div className="dialog-actions">
              <button type="submit" className="button" disabled={pending}>
                Salva
              </button>
              {editing?.active ? (
                <button type="button" className="button button-quiet" disabled={pending} onClick={() => void save(false)}>
                  Disattiva
                </button>
              ) : null}
              <button type="button" className="button button-quiet" onClick={() => dialogRef.current?.close()}>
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
