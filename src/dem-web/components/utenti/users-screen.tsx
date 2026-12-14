"use client";

import { useEffect, useRef, useState, type ReactNode } from "react";
import { ApiError, apiSend } from "@/lib/api";
import type { UserListItem } from "@/lib/user-types";
import { userStatus } from "@/lib/user-types";
import { useResource } from "@/lib/use-resource";
import { CheckField, matchesQuery, SearchField, TextField, useUserInvalid } from "@/components/anagrafiche/fields";
import { RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { WarningDialog } from "@/components/anagrafiche/warning-dialog";
import { ConfirmDialog } from "@/components/utenti/confirm-dialog";

type Mode =
  | { kind: "closed" }
  | { kind: "create" }
  | { kind: "edit"; user: UserListItem }
  | { kind: "reset"; user: UserListItem };

const emptyDraft = {
  userId: "",
  username: "",
  email: "",
  password: "",
  neverExpires: false,
  active: false,
  send: false,
};

function generatePassword() {
  const letters = "abcdefghijklmnopqrstuvwxyz";
  const digits = "1234567890";
  const draw = (alphabet: string, count: number) => {
    const values = crypto.getRandomValues(new Uint32Array(count));
    return Array.from(values, (value) => alphabet[value % alphabet.length]);
  };
  const chars = [...draw(letters, 6), ...draw(digits, 2)];
  const mix = crypto.getRandomValues(new Uint32Array(chars.length));
  for (let index = chars.length - 1; index > 0; index -= 1) {
    const swap = mix[index] % (index + 1);
    const current = chars[index];
    chars[index] = chars[swap];
    chars[swap] = current;
  }
  return chars.join("");
}

function IconButton({ label, children, onClick }: { label: string; children: ReactNode; onClick: () => void }) {
  return (
    <button type="button" className="row-action" aria-label={label} onClick={onClick}>
      {children}
      <span className="row-tip" aria-hidden="true">
        {label}
      </span>
    </button>
  );
}

export function UsersScreen() {
  const { state, reload } = useResource<UserListItem[]>("/api/users");
  const [mode, setMode] = useState<Mode>({ kind: "closed" });
  const [draft, setDraft] = useState(emptyDraft);
  const [query, setQuery] = useState("");
  const [serverError, setServerError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const [warning, setWarning] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState<UserListItem | null>(null);
  const [confirmReset, setConfirmReset] = useState(false);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const formRef = useRef<HTMLFormElement>(null);
  const formKey = mode.kind === "closed" ? "closed" : mode.kind === "create" ? "create" : `${mode.kind}-${mode.user.id}`;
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

  function open(next: Mode, nextDraft = emptyDraft) {
    setServerError(null);
    setFieldErrors({});
    setConfirmReset(false);
    setDraft(nextDraft);
    setMode(next);
  }

  function close() {
    dialogRef.current?.close();
    setMode({ kind: "closed" });
    setConfirmReset(false);
  }

  async function save(active = draft.active) {
    const form = formRef.current;
    if (!form || mode.kind === "closed") {
      return;
    }
    if (!form.checkValidity()) {
      form.reportValidity();
      return;
    }
    if (mode.kind === "create" && !draft.email.trim()) {
      setFieldErrors({ email: ["L'email è obbligatoria."] });
      return;
    }
    if (mode.kind === "reset" && draft.password.trim() && !draft.email.trim()) {
      setFieldErrors({ email: ["La mail è obbligatoria nel caso in cui il campo password sia compilato."] });
      return;
    }
    if (mode.kind === "reset" && !confirmReset) {
      setConfirmReset(true);
      return;
    }

    const sendCredentials = draft.password.trim() ? true : draft.send;
    setPending(true);
    setServerError(null);
    setFieldErrors({});
    setWarning(null);
    try {
      if (mode.kind === "create") {
        await apiSend("/api/users", {
          method: "POST",
          body: JSON.stringify({
            userId: draft.userId,
            username: draft.username,
            email: draft.email,
            passwordNeverExpires: draft.neverExpires,
            active,
            sendCredentials: true,
          }),
        });
      } else if (mode.kind === "edit") {
        await apiSend(`/api/users/${mode.user.id}`, {
          method: "PUT",
          body: JSON.stringify({
            username: draft.username,
            email: draft.email,
            passwordNeverExpires: draft.neverExpires,
            active,
          }),
        });
      } else {
        await apiSend(`/api/users/${mode.user.id}/password`, {
          method: "PUT",
          body: JSON.stringify({ password: draft.password, sendCredentials }),
        });
      }
      close();
      reload();
    } catch (error) {
      setConfirmReset(false);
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

  async function remove() {
    if (!confirmDelete) {
      return;
    }
    setPending(true);
    setWarning(null);
    try {
      await apiSend(`/api/users/${confirmDelete.id}`, { method: "DELETE" });
      setConfirmDelete(null);
      reload();
    } catch (error) {
      setConfirmDelete(null);
      setWarning(error instanceof ApiError ? error.message : "L'operazione non è riuscita.");
    } finally {
      setPending(false);
    }
  }

  const rows = state.status === "ready" ? state.items : [];
  const visible = rows.filter((user) => matchesQuery(query, [user.userId, user.username, user.email, user.ruleTitles.join(" ")]));
  const emailReady = draft.email.trim().length > 0;
  const passwordSet = draft.password.trim().length > 0;
  const title = mode.kind === "create" ? "Nuovo utente" : mode.kind === "edit" ? "Modifica utente" : mode.kind === "reset" ? "Reimposta password" : "";

  return (
    <section className="sheet users-sheet" aria-busy={state.status === "loading"}>
      <header className="sheet-head">
        <div>
          <h1>Utenti</h1>
          <p>UserID, nome, email e stato. La password non compare in elenco.</p>
        </div>
        <div className="dialog-actions">
          <button type="button" className="button button-quiet" onClick={reload}>
            Ricarica
          </button>
          <button type="button" className="button" onClick={() => open({ kind: "create" }, { ...emptyDraft, active: true })}>
            Aggiungi
          </button>
        </div>
      </header>

      {state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {state.status === "error" ? <RegistryStatus status="error" message={state.message} /> : null}
      {state.status === "ready" && rows.length === 0 ? <RegistryStatus status="empty" message="Nessun utente." /> : null}
      {rows.length > 0 ? <SearchField id="users-search" label="Cerca" value={query} onChange={setQuery} /> : null}
      {rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
      {visible.length > 0 ? (
        <RegistryTable
          caption="Utenti"
          rows={visible}
          rowKey={(user) => String(user.id)}
          actionsText={() => "Modifica Reimposta Elimina"}
          actions={(user) => (
            <div className="row-actions">
              <RowAction
                label="Modifica"
                icon="edit"
                onClick={() =>
                  open({ kind: "edit", user }, {
                    ...emptyDraft,
                    userId: user.userId,
                    username: user.username,
                    email: user.email ?? "",
                    neverExpires: user.passwordNeverExpires,
                    active: user.active,
                  })
                }
              />
              <IconButton
                label="Reimposta password"
                onClick={() => open({ kind: "reset", user }, { ...emptyDraft, email: user.email ?? "" })}
              >
                <svg viewBox="0 0 24 24" aria-hidden="true">
                  <circle cx="7.5" cy="15.5" r="4.5" />
                  <path d="M11.1 13.2 20.5 4.2" />
                  <path d="M16.4 8.2 18.6 10.4" />
                  <path d="M18.7 5.9 20.9 8.1" />
                </svg>
              </IconButton>
              <IconButton label="Elimina" onClick={() => setConfirmDelete(user)}>
                <svg viewBox="0 0 24 24" aria-hidden="true">
                  <path d="M4 7h16" />
                  <path d="M9.2 7V5.2A1.2 1.2 0 0 1 10.4 4h3.2a1.2 1.2 0 0 1 1.2 1.2V7" />
                  <path d="M6.4 7.2 7.2 18.4A1.8 1.8 0 0 0 9 20h6a1.8 1.8 0 0 0 1.8-1.6l.8-11.2" />
                  <path d="M10 11v5.5" />
                  <path d="M14 11v5.5" />
                </svg>
              </IconButton>
            </div>
          )}
          columns={[
            { id: "userId", label: "UserID", mono: true, filterText: (user) => user.userId, cell: (user) => user.userId },
            { id: "username", label: "Nome", filterText: (user) => user.username, cell: (user) => user.username },
            { id: "email", label: "Email", filterText: (user) => user.email ?? "", cell: (user) => user.email || "—" },
            {
              id: "expires",
              label: "Scadenza",
              filterText: (user) => (user.passwordNeverExpires ? "Non scade" : "Scade"),
              cell: (user) => (user.passwordNeverExpires ? "Non scade" : "Scade"),
            },
            { id: "status", label: "Stato", filterText: (user) => userStatus(user), cell: (user) => userStatus(user) },
            {
              id: "rules",
              label: "Regole",
              filterText: (user) => (user.ruleTitles.length > 0 ? user.ruleTitles.join(", ") : "Nessuna"),
              cell: (user) => (user.ruleTitles.length > 0 ? user.ruleTitles.join(", ") : "—"),
            },
          ]}
        />
      ) : null}

      <dialog ref={dialogRef} className="record-dialog" aria-labelledby="utente-titolo" onClose={() => setMode({ kind: "closed" })}>
        {mode.kind === "closed" ? null : (
          <form
            key={formKey}
            ref={formRef}
            onSubmit={(event) => {
              event.preventDefault();
              void save();
            }}
          >
            <header className="dialog-head">
              <h2 id="utente-titolo">{confirmReset ? "Conferma reset" : title}</h2>
            </header>
            {confirmReset ? (
              <p>L&apos;utente selezionato sarà resettato. Al prossimo accesso sarà richiesto di inserire una nuova password. Proseguire?</p>
            ) : (
              <>
                {mode.kind === "create" ? (
                  <p className="field-hint">
                    La password viene generata e inviata, insieme allo UserID, all&apos;indirizzo email indicato.
                  </p>
                ) : null}
                {mode.kind === "reset" ? (
                  <p className="field-hint">
                    Per il reset è possibile lasciare la password vuota o generarne una casuale. Se è compilata, l&apos;invio della mail è obbligatorio. Senza email la password resta vuota.
                  </p>
                ) : null}
                {serverError ? (
                  <p className="status status-error" role="alert">
                    {serverError}
                  </p>
                ) : null}
                {mode.kind !== "reset" ? (
                  <TextField
                    id="userId"
                    name="userId"
                    label="UserID"
                    required
                    readOnly={mode.kind === "edit"}
                    maxLength={25}
                    value={draft.userId}
                    onChange={(value) => setDraft((current) => ({ ...current, userId: value }))}
                    error={fieldErrors.userId?.[0]}
                  />
                ) : null}
              </>
            )}
            {mode.kind !== "reset" && !confirmReset ? (
              <TextField
                id="username"
                name="username"
                label="Nome"
                required
                maxLength={100}
                value={draft.username}
                onChange={(value) => setDraft((current) => ({ ...current, username: value }))}
                error={fieldErrors.username?.[0]}
              />
            ) : null}
            {confirmReset ? null : mode.kind === "reset" ? null : (
              <TextField
                id="email"
                name="email"
                label="Email"
                type="email"
                required={mode.kind === "create"}
                maxLength={200}
                value={draft.email}
                onChange={(value) =>
                  setDraft((current) => ({
                    ...current,
                    email: value,
                    send: value.trim() ? current.send || current.password.trim().length > 0 : false,
                  }))
                }
                error={fieldErrors.email?.[0]}
              />
            )}
            {confirmReset || mode.kind === "edit" || mode.kind === "create" ? null : (
              <div className="field">
                <label htmlFor="password">Password</label>
                <input
                  id="password"
                  name="password"
                  type="password"
                  autoComplete="new-password"
                  maxLength={255}
                  value={draft.password}
                  aria-invalid={fieldErrors.password?.[0] ? true : undefined}
                  onChange={(event) => {
                    const password = event.target.value;
                    setDraft((current) => ({
                      ...current,
                      password,
                      send: password.trim() && current.email.trim() ? true : current.send,
                    }));
                  }}
                />
                <p className="field-error">
                  <span aria-hidden="true">!</span> {fieldErrors.password?.[0] ?? "Campo obbligatorio."}
                </p>
                <button
                  type="button"
                  className="button button-quiet"
                  onClick={() => {
                    const password = generatePassword();
                    setDraft((current) => ({ ...current, password, send: current.email.trim().length > 0 ? true : current.send }));
                  }}
                >
                  Genera password
                </button>
              </div>
            )}
            {confirmReset || mode.kind === "edit" || mode.kind === "create" ? null : (
              <div className="field check-field">
                <input
                  id="send"
                  name="send"
                  type="checkbox"
                  checked={passwordSet ? emailReady : draft.send}
                  disabled={!emailReady || passwordSet}
                  onChange={(event) => setDraft((current) => ({ ...current, send: event.target.checked }))}
                />
                <label htmlFor="send">Invia credenziali a email</label>
                {fieldErrors.sendCredentials?.[0] ? (
                  <p className="field-error" style={{ display: "flex" }}>
                    <span aria-hidden="true">!</span> {fieldErrors.sendCredentials[0]}
                  </p>
                ) : null}
              </div>
            )}
            {confirmReset || mode.kind === "reset" ? null : (
              <>
                <CheckField
                  id="never"
                  name="never"
                  label="La password non scade"
                  checked={draft.neverExpires}
                  onChange={(checked) => setDraft((current) => ({ ...current, neverExpires: checked }))}
                />
                <CheckField
                  id="active"
                  name="active"
                  label="Attivo"
                  checked={draft.active}
                  onChange={(checked) => setDraft((current) => ({ ...current, active: checked }))}
                />
              </>
            )}
            <div className="dialog-actions">
              <button type="submit" className="button" disabled={pending}>
                {confirmReset ? "Prosegui" : "Salva"}
              </button>
              {mode.kind === "edit" && draft.active && !confirmReset ? (
                <button type="button" className="button button-quiet" disabled={pending} onClick={() => void save(false)}>
                  Disattiva
                </button>
              ) : null}
              <button type="button" className="button button-quiet" onClick={confirmReset ? () => setConfirmReset(false) : close}>
                Annulla
              </button>
            </div>
          </form>
        )}
      </dialog>
      <ConfirmDialog
        title="Eliminare l'utente selezionato?"
        message={confirmDelete ? `Eliminare l'utente ${confirmDelete.userId}? La disattivazione è un'altra azione.` : null}
        confirmLabel="Elimina"
        pending={pending}
        onConfirm={() => void remove()}
        onClose={() => setConfirmDelete(null)}
      />
      <WarningDialog message={warning} onClose={() => setWarning(null)} />
    </section>
  );
}
