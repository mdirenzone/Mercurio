"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { FirstPasswordForm } from "@/components/shell/first-password-form";
import { LoginForm } from "@/components/shell/login-form";
import { authEvents, authStorage, notifyUnauthorized, type AuthUser } from "@/lib/auth";

type AuthState = {
  token: string | null;
  user: AuthUser | null;
  ready: boolean;
  mustChangePassword: boolean;
  login: (token: string, user?: AuthUser) => void;
  logout: () => void;
  finishPasswordSetup: () => void;
};

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [token, setToken] = useState<string | null>(null);
  const [user, setUser] = useState<AuthUser | null>(null);
  const [mustChangePassword, setMustChangePassword] = useState(false);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    const stored = authStorage.getToken();
    setToken(stored);
    setUser(stored ? authStorage.getUser() : null);
    setMustChangePassword(stored ? authStorage.mustChangePassword() : false);
    setReady(true);

    const onCleared = () => {
      setToken(null);
      setUser(null);
      setMustChangePassword(false);
    };
    authEvents.addEventListener("session-cleared", onCleared);
    return () => authEvents.removeEventListener("session-cleared", onCleared);
  }, []);

  const login = useCallback((nextToken: string, nextUser?: AuthUser) => {
    setToken(nextToken);
    setUser(nextUser ?? authStorage.getUser());
    setMustChangePassword(authStorage.mustChangePassword());
  }, []);

  const logout = useCallback(() => {
    notifyUnauthorized();
  }, []);

  const finishPasswordSetup = useCallback(() => {
    setMustChangePassword(false);
  }, []);

  const value = useMemo(
    () => ({ token, user, ready, mustChangePassword, login, logout, finishPasswordSetup }),
    [token, user, ready, mustChangePassword, login, logout, finishPasswordSetup],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const state = useContext(AuthContext);
  if (!state) {
    throw new Error("AuthProvider mancante.");
  }
  return state;
}

export function AuthGate({ children }: { children: ReactNode }) {
  const { token, ready, login, mustChangePassword, finishPasswordSetup } = useAuth();

  if (!ready) {
    return null;
  }

  if (!token) {
    return (
      <main className="login-screen" id="contenuto">
        <LoginForm onLoginSuccess={login} />
      </main>
    );
  }

  if (mustChangePassword) {
    return (
      <main className="login-screen" id="contenuto">
        <FirstPasswordForm onDone={finishPasswordSetup} />
      </main>
    );
  }

  return children;
}
