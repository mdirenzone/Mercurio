"use client";

import { FormEvent, useEffect, useState } from "react";
import { authStorage, type AuthUser, type LoginRequest, type LoginResponse } from "@/lib/auth";

type LoginFormProps = {
  onLoginSuccess: (token: string, user?: AuthUser) => void;
};

export function LoginForm({ onLoginSuccess }: LoginFormProps) {
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [rememberMe, setRememberMe] = useState(true);
  const [showPassword, setShowPassword] = useState(false);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [maintenance, setMaintenance] = useState<string | null>(null);
  const [heading, setHeading] = useState("DEM Management Console");

  useEffect(() => {
    const controller = new AbortController();
    fetch("/api/options/status", { headers: { Accept: "application/json" }, signal: controller.signal })
      .then((response) => (response.ok ? response.json() : null))
      .then((status: { saved?: boolean; appTitle?: string | null; maintenance?: boolean; maintenanceMessage?: string } | null) => {
        if (!status) {
          return;
        }
        if (status.saved && status.appTitle) {
          setHeading(status.appTitle);
        }
        if (status.maintenance) {
          setMaintenance(status.maintenanceMessage ?? "");
        }
      })
      .catch(() => undefined);
    return () => controller.abort();
  }, []);

  async function submitLogin(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    setIsLoading(true);
    try {
      const status = await fetch("/api/options/status", {
        headers: { Accept: "application/json" },
        signal: AbortSignal.timeout(4000),
      });
      if (status.ok) {
        const body = (await status.json()) as { maintenance?: boolean; maintenanceMessage?: string };
        if (body.maintenance) {
          setMaintenance(body.maintenanceMessage ?? "");
          setIsLoading(false);
          return;
        }
      }
    } catch {
      // Se lo stato non risponde, l'accesso resta quello già in uso.
    }

    try {
      const payload: LoginRequest = {
        userName: username.trim(),
        password,
        remember: rememberMe,
      };

      const response = await fetch("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify(payload),
      });

      let data: LoginResponse;
      try {
        data = JSON.parse(await response.text()) as LoginResponse;
      } catch {
        throw new Error("Risposta login non valida.");
      }

      if (!response.ok || !data.success) {
        throw new Error(data.message ?? "Accesso non riuscito. Verifica le credenziali.");
      }

      if (!data.token) {
        throw new Error("Risposta login senza token.");
      }

      if (!data.expiration) {
        throw new Error("Risposta login senza scadenza token.");
      }

      const user: AuthUser = {
        userName: data.userName,
        businessName: data.businessName,
      };

      authStorage.setSession({
        token: data.token,
        user,
        expiration: data.expiration,
        remember: rememberMe,
        mustChangePassword: data.mustChangePassword === true,
      });
      onLoginSuccess(data.token, user);
    } catch (requestError) {
      const raw = requestError instanceof Error ? requestError.message : "";
      const message =
        raw === "Failed to fetch" || raw.includes("NetworkError")
          ? "L'API non risponde. Avvia Dem.Api e ricarica la pagina."
          : raw || "Errore imprevisto durante l'accesso.";
      setError(message);
    } finally {
      setIsLoading(false);
    }
  }

  return (
    <section className="login-card">
      <p className="nav-kicker">Accesso</p>
      <h1>{heading}</h1>
      <p>Usa le credenziali Codetex per aprire le anagrafiche.</p>
      {maintenance !== null ? <p role="status">{maintenance}</p> : null}

      {maintenance === null ? <form onSubmit={submitLogin}>
        <div className="field">
          <label htmlFor="username">Username</label>
          <input
            id="username"
            name="username"
            type="text"
            value={username}
            onChange={(event) => setUsername(event.target.value)}
            autoComplete="username"
            autoCapitalize="none"
            autoCorrect="off"
            spellCheck={false}
            enterKeyHint="next"
            required
            aria-invalid={error ? true : undefined}
          />
        </div>

        <div className="field">
          <label htmlFor="current-password">Password</label>
          <div className="password-row">
            <input
              id="current-password"
              name="password"
              type={showPassword ? "text" : "password"}
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              autoComplete="current-password"
              enterKeyHint="done"
              required
              aria-invalid={error ? true : undefined}
            />
            <button
              type="button"
              className="button button-quiet"
              aria-pressed={showPassword}
              aria-controls="current-password"
              onClick={() => setShowPassword((current) => !current)}
            >
              {showPassword ? "Nascondi" : "Mostra"}
            </button>
          </div>
        </div>

        <label className="check-field" htmlFor="remember">
          <input
            id="remember"
            name="remember"
            type="checkbox"
            checked={rememberMe}
            onChange={(event) => setRememberMe(event.target.checked)}
          />
          <span>Ricordati di me</span>
        </label>

        {error ? (
          <p className="status status-error" role="alert">
            {error}
          </p>
        ) : null}

        <button type="submit" className="button" disabled={isLoading}>
          {isLoading ? "Accesso in corso..." : "Entra"}
        </button>
      </form> : null}
    </section>
  );
}
