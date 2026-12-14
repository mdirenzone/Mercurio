"use client";

import { FormEvent, useEffect, useState } from "react";
import { ApiError, apiSend } from "@/lib/api";
import { authStorage } from "@/lib/auth";

type FirstPasswordFormProps = {
  onDone: () => void;
};

function passwordError(value: string): string | null {
  if (value.length < 8 || value.length > 22) {
    return "La password deve avere da 8 a 22 caratteri.";
  }

  let hasDigit = false;
  let hasUpper = false;
  let hasSpecial = false;
  for (const character of value) {
    if (/\d/u.test(character)) {
      hasDigit = true;
    } else if (character.toUpperCase() !== character.toLowerCase() && character === character.toUpperCase()) {
      hasUpper = true;
    } else if (!/\p{L}/u.test(character)) {
      hasSpecial = true;
    }
  }

  if (!hasDigit || !hasUpper || !hasSpecial) {
    return "La password deve contenere almeno un numero, una maiuscola e un carattere speciale.";
  }

  return null;
}

export function FirstPasswordForm({ onDone }: FirstPasswordFormProps) {
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);

  useEffect(() => {
    if (!done) {
      return;
    }

    const timer = window.setTimeout(onDone, 1400);
    return () => window.clearTimeout(timer);
  }, [done, onDone]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const invalid = passwordError(password);
    if (invalid) {
      setError(invalid);
      return;
    }

    setPending(true);
    setError(null);
    try {
      await apiSend("/api/auth/password", {
        method: "POST",
        body: JSON.stringify({ password }),
      });
      authStorage.clearMustChangePassword();
      setDone(true);
    } catch (requestError) {
      setError(requestError instanceof ApiError ? requestError.message : "L'operazione non è riuscita.");
    } finally {
      setPending(false);
    }
  }

  return (
    <section className="login-card">
      <p className="nav-kicker">Primo accesso</p>
      <h1>Imposta la password</h1>
      <p>Prima di entrare scegli una password personale. Da 8 a 22 caratteri, con almeno un numero, una maiuscola e un carattere speciale.</p>
      {done ? (
        <p className="status" role="status">
          Password impostata. Apertura dell&apos;applicativo.
        </p>
      ) : (
        <form onSubmit={(event) => void submit(event)}>
          <div className="field">
            <label htmlFor="new-password">Nuova password</label>
            <div className="password-row">
              <input
                id="new-password"
                name="password"
                type={showPassword ? "text" : "password"}
                value={password}
                maxLength={22}
                onChange={(event) => setPassword(event.target.value)}
                autoComplete="new-password"
                required
                aria-invalid={error ? true : undefined}
              />
              <button
                type="button"
                className="button button-quiet"
                aria-pressed={showPassword}
                aria-controls="new-password"
                onClick={() => setShowPassword((current) => !current)}
              >
                {showPassword ? "Nascondi" : "Mostra"}
              </button>
            </div>
          </div>
          {error ? (
            <p className="status status-error" role="alert">
              {error}
            </p>
          ) : null}
          <button type="submit" className="button" disabled={pending}>
            {pending ? "Salvataggio..." : "Imposta password"}
          </button>
        </form>
      )}
    </section>
  );
}
