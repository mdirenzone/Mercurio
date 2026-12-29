"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { ApiError, apiSend } from "@/lib/api";
import { canManageUsers } from "@/lib/auth";
import { useResource } from "@/lib/use-resource";
import { RegistryStatus } from "@/components/anagrafiche/registry-table";

type ConsoleOptions = {
  appTitle: string;
  logFolder: string;
  documentsFolder: string;
  attachmentsFolder: string;
  maintenance: boolean;
  maintenanceMessage: string;
  taskRepeatSeconds: number;
  testMailTo: string;
};

type Ask = "cookies" | "mail" | "user";

const emailPattern = /^(\w+)([\-+.][\w]+)*@(\w[\-\w]*\.){1,5}([A-Za-z]){2,6}$/;
const emailInvalid = "Il campo deve essere un indirizzo e-mail nel formato \"nome@esempio.it\"";

const asks: Record<Ask, { title: string }> = {
  cookies: { title: "Richiesta di conferma" },
  mail: { title: "Conferma" },
  user: { title: "Conferma" },
};

const authKeys = ["dem.auth.token", "dem.auth.user", "dem.auth.expiration", "dem.auth.mustChangePassword"];

export function OptionsScreen() {
  const list = useResource<ConsoleOptions>("/api/options");
  const fetched = list.state.status === "ready" ? list.state.items : null;
  const [synced, setSynced] = useState<ConsoleOptions | null>(null);
  const [appTitle, setAppTitle] = useState("");
  const [logFolder, setLogFolder] = useState("");
  const [documentsFolder, setDocumentsFolder] = useState("");
  const [attachmentsFolder, setAttachmentsFolder] = useState("");
  const [maintenance, setMaintenance] = useState(false);
  const [maintenanceMessage, setMaintenanceMessage] = useState("");
  const [repeat, setRepeat] = useState("0");
  const [repeatError, setRepeatError] = useState<string | null>(null);
  const [testMailTo, setTestMailTo] = useState("");
  const [mailError, setMailError] = useState<string | null>(null);
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [userError, setUserError] = useState<string | null>(null);
  const [passwordError, setPasswordError] = useState<string | null>(null);
  const [note, setNote] = useState<string | null>(null);
  const [noteTone, setNoteTone] = useState<"info" | "error">("info");
  const [saving, setSaving] = useState(false);
  const [pending, setPending] = useState(false);
  const [ask, setAsk] = useState<Ask | null>(null);
  const [showPassword, setShowPassword] = useState(false);
  const [createdUser, setCreatedUser] = useState<string | null>(null);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const noRef = useRef<HTMLButtonElement>(null);

  if (fetched && fetched !== synced) {
    setSynced(fetched);
    setAppTitle(fetched.appTitle);
    setLogFolder(fetched.logFolder);
    setDocumentsFolder(fetched.documentsFolder);
    setAttachmentsFolder(fetched.attachmentsFolder);
    setMaintenance(fetched.maintenance);
    setMaintenanceMessage(fetched.maintenanceMessage);
    setRepeat(formatRepeat(fetched.taskRepeatSeconds));
    setTestMailTo(fetched.testMailTo);
    setRepeatError(null);
    setMailError(null);
  }

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) {
      return;
    }
    if (ask) {
      if (!dialog.open) {
        dialog.showModal();
      }
      noRef.current?.focus();
      return;
    }
    if (dialog.open) {
      dialog.close();
    }
  }, [ask]);

  function tell(text: string, tone: "info" | "error") {
    setNote(text);
    setNoteTone(tone);
  }

  function spin(direction: 1 | -1) {
    const current = parseRepeat(repeat);
    const base = current.ok ? current.value : 0;
    const next = Math.max(0, Math.round((base + direction) * 100) / 100);
    setRepeat(formatRepeat(next));
    setRepeatError(null);
  }

  async function save() {
    const parsed = parseRepeat(repeat);
    setRepeatError(parsed.ok ? null : parsed.error);
    if (!parsed.ok) {
      return;
    }
    setSaving(true);
    setNote(null);
    const started = Date.now();
    try {
      await apiSend("/api/options", {
        method: "PUT",
        body: JSON.stringify({
          appTitle,
          logFolder,
          documentsFolder,
          attachmentsFolder,
          maintenance,
          maintenanceMessage,
          taskRepeatSeconds: parsed.value,
          testMailTo,
        }),
      });
      const wait = 500 - (Date.now() - started);
      if (wait > 0) {
        await new Promise((resolve) => window.setTimeout(resolve, wait));
      }
      setRepeat(formatRepeat(parsed.value));
      setCreatedUser(null);
      tell("Configurazione salvata.", "info");
      window.dispatchEvent(new CustomEvent("dem-options-title", { detail: appTitle }));
    } catch (error) {
      const api = error instanceof ApiError ? error : null;
      const field = api?.fieldErrors.taskRepeatSeconds?.[0];
      if (field) {
        setRepeatError(field);
      } else {
        tell(api?.message || "Salvataggio non riuscito.", "error");
      }
    } finally {
      setSaving(false);
    }
  }

  function mailProblem(value: string) {
    if (!value.trim()) {
      return "Campo obbligatorio";
    }
    if (!emailPattern.test(value.trim())) {
      return emailInvalid;
    }
    return null;
  }

  function userProblems() {
    const nameErrors: string[] = [];
    const passwordErrors: string[] = [];
    const name = username.trim();
    if (!name) {
      nameErrors.push("Lo username è obbligatorio.");
    } else if (name.length > 25) {
      nameErrors.push("Lo username può avere al massimo 25 caratteri.");
    }
    if (!password) {
      passwordErrors.push("La password è obbligatoria.");
    } else {
      if (password.length < 8 || password.length > 22) {
        passwordErrors.push("La password deve avere da 8 a 22 caratteri.");
      }
      const hasDigit = /\d/.test(password);
      const hasUpper = /\p{Lu}/u.test(password);
      const hasSpecial = [...password].some((character) => !/\p{L}/u.test(character) && !/\d/.test(character));
      if (!hasDigit || !hasUpper || !hasSpecial) {
        passwordErrors.push("La password deve contenere almeno un numero, una maiuscola e un carattere speciale.");
      }
    }
    return { nameErrors, passwordErrors };
  }

  function requestMail() {
    const error = mailProblem(testMailTo);
    setMailError(error);
    if (error) {
      return;
    }
    setAsk("mail");
  }

  function requestUser() {
    const problems = userProblems();
    setUserError(problems.nameErrors[0] ?? null);
    setPasswordError(problems.passwordErrors.join(" "));
    if (problems.nameErrors.length > 0 || problems.passwordErrors.length > 0) {
      return;
    }
    setAsk("user");
  }

  function clearCookies() {
    for (const part of document.cookie.split(";")) {
      const name = part.split("=")[0]?.trim();
      if (!name) {
        continue;
      }
      document.cookie = `${name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/`;
    }
  }

  function clearStorage() {
    const kept = new Map(authKeys.map((key) => [key, window.localStorage.getItem(key)]));
    window.localStorage.clear();
    for (const [key, value] of kept) {
      if (value !== null) {
        window.localStorage.setItem(key, value);
      }
    }
    window.alert("Cancellazione impostazioni eseguita.");
  }

  async function sendMail() {
    setPending(true);
    setMailError(null);
    try {
      const address = testMailTo.trim();
      await apiSend("/api/options/test-mail", { method: "POST", body: JSON.stringify({ to: address }) });
      setAsk(null);
      setCreatedUser(null);
      tell(`Mail di test inviata a ${address}.`, "info");
    } catch (error) {
      const api = error instanceof ApiError ? error : null;
      setAsk(null);
      tell(api?.fieldErrors.testMailTo?.[0] || api?.message || "L'invio della mail non è riuscito.", "error");
    } finally {
      setPending(false);
    }
  }

  async function createUser() {
    setPending(true);
    setUserError(null);
    setPasswordError(null);
    try {
      const name = username.trim();
      await apiSend("/api/options/users", { method: "POST", body: JSON.stringify({ username: name, password }) });
      setUsername("");
      setPassword("");
      setAsk(null);
      setCreatedUser(name);
      setNote(null);
    } catch (error) {
      const api = error instanceof ApiError ? error : null;
      setUserError(api?.fieldErrors.username?.[0] ?? null);
      setPasswordError(api?.fieldErrors.password?.[0] ?? null);
      if (!api?.fieldErrors.username && !api?.fieldErrors.password) {
        tell(api?.message || "Creazione dell'utente non riuscita.", "error");
      }
      setAsk(null);
    } finally {
      setPending(false);
    }
  }

  function confirm() {
    if (ask === "cookies") {
      clearCookies();
      setAsk(null);
      setCreatedUser(null);
      tell("Cookie eliminati.", "info");
      return;
    }
    if (ask === "mail") {
      void sendMail();
      return;
    }
    if (ask === "user") {
      void createUser();
    }
  }

  return (
    <section className="sheet options-sheet" aria-busy={saving}>
      <h1 style={{ marginBottom: "1.25rem" }}>Strumenti di configurazione e manutenzione dell&apos;applicazione WEB</h1>
      <RegistryStatus
        status={list.state.status === "ready" ? "ready" : list.state.status === "error" ? "error" : "loading"}
        message={list.state.status === "error" ? list.state.message : undefined}
      />
      {fetched ? (
        <>
          <div className="options-body" style={{ marginTop: "0.5rem" }}>
            <div className="options-row">
              <label htmlFor="txtAppTitle">Titolo applicazione</label>
              <div className="options-control">
                <input id="txtAppTitle" value={appTitle} onChange={(event) => setAppTitle(event.target.value)} />
              </div>
            </div>
            <div className="options-row">
              <label htmlFor="TextFieldLogFolderPath">Percorso cartella log</label>
              <div className="options-control">
                <input id="TextFieldLogFolderPath" value={logFolder} onChange={(event) => setLogFolder(event.target.value)} />
              </div>
            </div>
            <div className="options-row">
              <label htmlFor="TextFieldDocumentsFolderPath">Percorso cartella documenti</label>
              <div className="options-control">
                <input id="TextFieldDocumentsFolderPath" value={documentsFolder} onChange={(event) => setDocumentsFolder(event.target.value)} />
              </div>
            </div>
            <div className="options-row">
              <label htmlFor="TextFieldAllegatiFolderPath">Percorso cartella allegati</label>
              <div className="options-control">
                <input id="TextFieldAllegatiFolderPath" value={attachmentsFolder} onChange={(event) => setAttachmentsFolder(event.target.value)} />
              </div>
            </div>
            <div className="options-row">
              <span id="chkMaintenance-label">Modalità manutenzione</span>
              <div className="options-control">
                <input
                  id="chkMaintenance"
                  type="checkbox"
                  aria-labelledby="chkMaintenance-label"
                  checked={maintenance}
                  onChange={(event) => setMaintenance(event.target.checked)}
                />
              </div>
            </div>
            <div className="options-row">
              <label htmlFor="txtMaintenanceMessage">Messaggio di manutenzione</label>
              <div className="options-control">
                <input id="txtMaintenanceMessage" value={maintenanceMessage} onChange={(event) => setMaintenanceMessage(event.target.value)} />
              </div>
            </div>
            <div className="options-row">
              <label htmlFor="txtTimeToRepeatTasks">Ripeti le attività pianificate ogni (0 = disabilitato)</label>
              <div className="options-control">
                <input
                  id="txtTimeToRepeatTasks"
                  className="options-repeat"
                  inputMode="decimal"
                  aria-invalid={repeatError ? true : undefined}
                  value={repeat}
                  onChange={(event) => {
                    setRepeat(event.target.value);
                    setRepeatError(null);
                  }}
                  onBlur={() => {
                    const parsed = parseRepeat(repeat);
                    if (!parsed.ok) {
                      setRepeatError(parsed.error);
                      return;
                    }
                    if (parsed.value < 0) {
                      setRepeat("0");
                      setRepeatError("Il valore minimo è 0.");
                      return;
                    }
                    setRepeatError(null);
                    setRepeat(formatRepeat(parsed.value));
                  }}
                  onKeyDown={(event) => {
                    if (event.key === "ArrowUp") {
                      event.preventDefault();
                      spin(1);
                    }
                    if (event.key === "ArrowDown") {
                      event.preventDefault();
                      spin(-1);
                    }
                  }}
                  onWheel={(event) => {
                    event.preventDefault();
                    spin(event.deltaY < 0 ? 1 : -1);
                  }}
                />
                <button type="button" className="button button-quiet options-spin" aria-label="Aumenta" onClick={() => spin(1)}>
                  +
                </button>
                <button type="button" className="button button-quiet options-spin" aria-label="Diminuisci" onClick={() => spin(-1)}>
                  −
                </button>
                <span className="options-unit">sec. (richiede il riavvio del servizio IIS)</span>
                {repeatError ? (
                  <p className="field-error options-error" role="alert">
                    {repeatError}
                  </p>
                ) : null}
              </div>
            </div>
            <div className="options-actions">
              <button type="button" className="button button-quiet" onClick={() => setAsk("cookies")}>
                Clear all Cookies
              </button>
              <button type="button" className="button button-quiet" onClick={clearStorage}>
                Clear Local Storage
              </button>
              <div className="options-inline">
                <button type="button" className="button button-quiet" onClick={requestMail}>
                  Send test mail
                </button>
                <label htmlFor="txtTargetMail">
                  A
                  <input id="txtTargetMail" className="options-mail" aria-invalid={mailError ? true : undefined} value={testMailTo} onChange={(event) => { setTestMailTo(event.target.value); setMailError(null); }} />
                </label>
                {mailError ? (
                  <p className="field-error options-error" role="alert">
                    {mailError}
                  </p>
                ) : null}
              </div>
            </div>
            {canManageUsers() ? (
              <div className="options-actions">
                <button type="button" className="button button-quiet" onClick={requestUser}>
                  Create new user
                </button>
                <div className="options-inline">
                  <label htmlFor="txtNewUserName">
                    Nome utente
                    <input id="txtNewUserName" className="options-user" autoComplete="off" aria-invalid={userError ? true : undefined} value={username} onChange={(event) => { setUsername(event.target.value); setUserError(null); }} />
                  </label>
                  <label htmlFor="txtNewPassword">
                    Password
                    <input id="txtNewPassword" className="options-password" type={showPassword ? "text" : "password"} autoComplete="off" aria-invalid={passwordError ? true : undefined} value={password} onChange={(event) => { setPassword(event.target.value); setPasswordError(null); }} />
                    <button type="button" className="button button-quiet" aria-pressed={showPassword} onClick={() => setShowPassword((current) => !current)}>
                      {showPassword ? "Nascondi" : "Mostra"}
                    </button>
                  </label>
                </div>
                {userError ? (
                  <p className="field-error options-error" role="alert">
                    {userError}
                  </p>
                ) : null}
                {passwordError ? (
                  <p className="field-error options-error" role="alert">
                    {passwordError}
                  </p>
                ) : null}
              </div>
            ) : null}
            {createdUser ? (
              <p className="status" role="status">
                Utente {createdUser} creato. Non ha regole: assegnalle da <Link href="/utenti">Utenti</Link>.
              </p>
            ) : null}
            {note ? (
              <p className={noteTone === "error" ? "status status-error" : "status"} role={noteTone === "error" ? "alert" : "status"}>
                {note}
              </p>
            ) : null}
          </div>
          <footer className="options-footer">
            <button type="button" className="button" disabled={saving} onClick={() => void save()}>
              Save
            </button>
          </footer>
        </>
      ) : null}
      {saving ? <p className="options-mask">Saving configuration...</p> : null}
      <dialog ref={dialogRef} className="record-dialog warning-dialog" aria-labelledby="options-confirm-title" onClose={() => setAsk(null)}>
        <header className="dialog-head">
          <h2 id="options-confirm-title">{ask ? asks[ask].title : ""}</h2>
        </header>
        <p>
          {ask === "cookies"
            ? "Saranno eliminati i cookie di questo sito su questo PC. La sessione di accesso resta aperta. Proseguire?"
            : ask === "mail"
              ? `Inviare una mail di test a ${testMailTo.trim()}?`
              : ask === "user"
                ? `Creare l'utente ${username.trim()}?`
                : ""}
        </p>
        <div className="dialog-actions">
          <button ref={noRef} type="button" className="button button-quiet" onClick={() => setAsk(null)}>
            No
          </button>
          <button type="button" className="button" disabled={pending} onClick={confirm}>
            Sì
          </button>
        </div>
      </dialog>
    </section>
  );
}

function parseRepeat(raw: string): { ok: true; value: number } | { ok: false; error: string } {
  const text = raw.trim();
  if (!text) {
    return { ok: false, error: "Campo obbligatorio" };
  }
  const normalized = text.replace(",", ".");
  if (!/^[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?$/.test(normalized)) {
    return { ok: false, error: `${text} non è un valore numerico valido` };
  }
  const value = Number(normalized);
  if (!Number.isFinite(value)) {
    return { ok: false, error: `${text} non è un valore numerico valido` };
  }
  const rounded = Math.round(value * 100) / 100;
  if (rounded < 0) {
    return { ok: false, error: "Il valore minimo è 0." };
  }
  return { ok: true, value: rounded };
}

function formatRepeat(value: number) {
  const rounded = Math.round(value * 100) / 100;
  const [whole, fraction = ""] = rounded.toFixed(2).split(".");
  const trimmed = fraction.replace(/0+$/, "");
  return trimmed ? `${whole},${trimmed}` : whole;
}
