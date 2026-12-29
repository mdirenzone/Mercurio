"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { ApiError, apiGet, apiSend } from "@/lib/api";
import { useResource } from "@/lib/use-resource";

const emailPattern = /^(\w+)([\-+.][\w]+)*@(\w[\-\w]*\.){1,5}([A-Za-z]){2,6}$/;
const emailInvalid = "Il campo deve essere un indirizzo e-mail nel formato \"nome@esempio.it\"";
const noLogToday = "Nessun log per oggi.";

type LogText = { text: string };

function todayName() {
  const now = new Date();
  return `FILE_LOG_${now.getDate()}_${now.getMonth() + 1}_${now.getFullYear()}.txt`;
}

function mailReason(message: string) {
  if (message === "Log file not found") return "File assente.";
  return message;
}

export function LogScreen() {
  const files = useResource<string[]>("/api/logs");
  const names = files.state.status === "ready" ? files.state.items : [];
  const [query, setQuery] = useState("");
  const [selected, setSelected] = useState<string | null>(null);
  const [ready, setReady] = useState(false);
  const [refreshToday, setRefreshToday] = useState(false);
  const [ticket, setTicket] = useState(0);
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(true);
  const [open, setOpen] = useState(false);
  const [highlight, setHighlight] = useState(0);
  const [notice, setNotice] = useState<string | null>(null);
  const [noticeTone, setNoticeTone] = useState<"info" | "error">("info");
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [mailOpen, setMailOpen] = useState(false);
  const [email, setEmail] = useState("");
  const [emailError, setEmailError] = useState<string | null>(null);
  const [mailError, setMailError] = useState<string | null>(null);
  const [sending, setSending] = useState(false);
  const viewRef = useRef<HTMLPreElement>(null);

  const options = useMemo(() => {
    const needle = query.trim().toLowerCase();
    if (!needle || needle === selected?.toLowerCase()) {
      return names;
    }
    return names.filter((name) => name.toLowerCase().includes(needle));
  }, [names, query, selected]);

  useEffect(() => {
    if (files.state.status === "error") {
      setText(files.state.message);
      setBusy(false);
      return;
    }
    if (files.state.status !== "ready" || ready) {
      return;
    }
    const today = todayName();
    if (files.state.items.includes(today)) {
      setSelected(today);
      setQuery(today);
    } else {
      setText(noLogToday);
      setBusy(false);
    }
    setReady(true);
  }, [files.state, ready]);

  useEffect(() => {
    if (!refreshToday || files.state.status !== "ready") {
      return;
    }
    const today = todayName();
    if (files.state.items.includes(today)) {
      setSelected(today);
      setQuery(today);
    } else {
      setSelected(null);
      setQuery("");
      setText(noLogToday);
      setBusy(false);
    }
    setRefreshToday(false);
  }, [files.state, refreshToday]);

  useEffect(() => {
    if (!selected) {
      return;
    }
    const controller = new AbortController();
    setBusy(true);
    apiGet<LogText>(`/api/logs/content?name=${encodeURIComponent(selected)}`, controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) {
          setText(result.text === "Log file not found" ? "File assente." : result.text);
          setBusy(false);
        }
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return;
        }
        setText(error instanceof ApiError ? mailReason(error.message) : "File assente.");
        setBusy(false);
      });
    return () => controller.abort();
  }, [selected, ticket]);

  useEffect(() => {
    if (viewRef.current) {
      viewRef.current.scrollTop = 0;
    }
  }, [text]);

  function choose(name: string) {
    setQuery(name);
    setSelected(name);
    setOpen(false);
    setNotice(null);
  }

  function reload() {
    setNotice(null);
    files.reload();
    if (selected) {
      setTicket((current) => current + 1);
      return;
    }
    setRefreshToday(true);
  }

  function openMail() {
    if (!selected) {
      return;
    }
    setEmail("");
    setEmailError(null);
    setMailError(null);
    setMailOpen(true);
  }

  async function remove() {
    if (!selected) {
      return;
    }
    setBusy(true);
    setConfirmDelete(false);
    try {
      await apiSend(`/api/logs?name=${encodeURIComponent(selected)}`, { method: "DELETE" });
      setSelected(null);
      setQuery("");
      setText("File eliminato.");
      setNotice(null);
      files.reload();
    } catch (error) {
      const message = error instanceof ApiError ? error.message : "File assente.";
      setNoticeTone("error");
      setNotice(message);
    } finally {
      setBusy(false);
    }
  }

  function checkEmail(value: string) {
    if (!value.trim()) {
      return "Campo obbligatorio";
    }
    if (!emailPattern.test(value.trim())) {
      return emailInvalid;
    }
    return null;
  }

  function onEmail(value: string) {
    setEmail(value);
    if (emailError) {
      setEmailError(checkEmail(value));
    }
  }

  async function sendMail() {
    const error = checkEmail(email);
    setEmailError(error);
    if (error || !selected) {
      return;
    }
    setSending(true);
    setMailError(null);
    try {
      await apiSend("/api/logs/mail", {
        method: "POST",
        body: JSON.stringify({ email: email.trim(), name: selected }),
      });
      setMailOpen(false);
      setNoticeTone("info");
      setNotice(`Log inviato a ${email.trim()}.`);
    } catch (failure) {
      const api = failure instanceof ApiError ? failure : null;
      setMailError(mailReason(api?.fieldErrors.email?.[0] || api?.fieldErrors.name?.[0] || api?.message || "L'invio della mail non è riuscito."));
    } finally {
      setSending(false);
    }
  }

  return (
    <section className="sheet log-sheet">
      <section className="log-files-panel" aria-labelledby="log-files-title">
        <h1 id="log-files-title">File log</h1>
        <div className="log-files-tools">
          <div className="log-picker">
            <input
              aria-label="Seleziona un file log"
              aria-expanded={open}
              aria-controls="log-file-options"
              aria-activedescendant={open && options[highlight] ? `log-option-${options[highlight]}` : undefined}
              role="combobox"
              placeholder="Seleziona un file log"
              autoComplete="off"
              spellCheck={false}
              value={query}
              onFocus={() => {
                setOpen(true);
                setHighlight(0);
              }}
              onBlur={() => setOpen(false)}
              onChange={(event) => {
                setQuery(event.target.value);
                setOpen(true);
                setHighlight(0);
              }}
              onKeyDown={(event) => {
                if (event.key === "ArrowDown") {
                  event.preventDefault();
                  setOpen(true);
                  setHighlight((current) => Math.min(current + 1, Math.max(options.length - 1, 0)));
                }
                if (event.key === "ArrowUp") {
                  event.preventDefault();
                  setHighlight((current) => Math.max(current - 1, 0));
                }
                if (event.key === "Enter" && open && options[highlight]) {
                  event.preventDefault();
                  choose(options[highlight]);
                }
                if (event.key === "Escape") {
                  setOpen(false);
                }
              }}
            />
            {open ? (
              <ul id="log-file-options" className="log-options" role="listbox" onMouseDown={(event) => event.preventDefault()}>
                {options.length === 0 ? (
                  <li className="log-empty">Nessun file corrispondente.</li>
                ) : (
                  options.map((name, index) => (
                    <li key={name} role="presentation">
                      <button
                        id={`log-option-${name}`}
                        type="button"
                        role="option"
                        aria-selected={index === highlight}
                        onMouseEnter={() => setHighlight(index)}
                        onClick={() => choose(name)}
                      >
                        {name}
                      </button>
                    </li>
                  ))
                )}
              </ul>
            ) : null}
          </div>
          <button type="button" className="button button-quiet" disabled={!selected} onClick={() => setConfirmDelete(true)}>
            Elimina file log corrente
          </button>
          <button type="button" className="button button-quiet" onClick={reload}>
            Ricarica
          </button>
          <button type="button" className="button button-quiet" disabled={!selected} onClick={openMail}>
            Invia log per mail
          </button>
        </div>
      </section>
      {notice ? (
        <p className={noticeTone === "error" ? "status status-error" : "status"} role={noticeTone === "error" ? "alert" : "status"}>
          {notice}
        </p>
      ) : null}
      <div className="log-view-wrap">
        <pre ref={viewRef} className="log-view" aria-busy={busy}>
          {text}
        </pre>
        {busy ? <span className="log-mask">Loading...</span> : null}
      </div>
      <MailDialog
        open={mailOpen}
        email={email}
        emailError={emailError}
        mailError={mailError}
        pending={sending}
        onEmail={onEmail}
        onBlur={() => setEmailError(checkEmail(email))}
        onSubmit={() => void sendMail()}
        onClose={() => setMailOpen(false)}
      />
      <DeleteDialog open={confirmDelete} name={selected} onCancel={() => setConfirmDelete(false)} onConfirm={() => void remove()} />
    </section>
  );
}

function DeleteDialog({
  open,
  name,
  onCancel,
  onConfirm,
}: {
  open: boolean;
  name: string | null;
  onCancel: () => void;
  onConfirm: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) {
      return;
    }
    if (open && !dialog.open) {
      dialog.showModal();
    }
    if (!open && dialog.open) {
      dialog.close();
    }
  }, [open]);

  return (
    <dialog ref={ref} className="record-dialog warning-dialog" aria-labelledby="log-delete-title" onClose={onCancel}>
      {open ? (
          <>
            <header className="dialog-head">
              <h2 id="log-delete-title">Conferma</h2>
            </header>
            <p>Eliminare il file {name}?</p>
            <div className="dialog-actions">
              <button type="button" className="button button-quiet" onClick={onCancel}>
                No
              </button>
              <button type="button" className="button" onClick={onConfirm}>
                Sì
              </button>
            </div>
          </>
        ) : null}
    </dialog>
  );
}

function MailDialog({
  open,
  email,
  emailError,
  mailError,
  pending,
  onEmail,
  onBlur,
  onSubmit,
  onClose,
}: {
  open: boolean;
  email: string;
  emailError: string | null;
  mailError: string | null;
  pending: boolean;
  onEmail: (value: string) => void;
  onBlur: () => void;
  onSubmit: () => void;
  onClose: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) {
      return;
    }
    if (open && !dialog.open) {
      dialog.showModal();
      queueMicrotask(() => inputRef.current?.focus());
    }
    if (!open && dialog.open) {
      dialog.close();
    }
  }, [open]);

  return (
    <dialog ref={ref} className="record-dialog log-mail" aria-labelledby="log-mail-title" onClose={onClose}>
      {open ? (
      <form
        onSubmit={(event) => {
          event.preventDefault();
          onSubmit();
        }}
      >
        <header className="dialog-head">
          <h2 id="log-mail-title">Send log by mail</h2>
          <button type="button" className="flow-dialog-close" aria-label="Chiudi" onClick={onClose}>
            <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
              <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
            </svg>
          </button>
        </header>
        {mailError ? (
          <p className="status status-error" role="alert">
            {mailError}
          </p>
        ) : null}
        <label>
          E-mail
          <input
            ref={inputRef}
            type="text"
            value={email}
            aria-invalid={emailError ? true : undefined}
            onChange={(event) => onEmail(event.target.value)}
            onBlur={onBlur}
          />
        </label>
        {emailError ? (
          <p className="status status-error" role="alert">
            {emailError}
          </p>
        ) : null}
        <div className="dialog-actions">
          <button className="button" type="submit" disabled={pending}>
            Send
          </button>
        </div>
      </form>
      ) : null}
    </dialog>
  );
}
