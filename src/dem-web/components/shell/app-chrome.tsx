"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";
import { useAuth } from "@/components/shell/auth-gate";
import { SessionMenu } from "@/components/shell/session-menu";
import { canConfigure, canManageUsers, canReadMonitoring } from "@/lib/auth";

type OptionsStatus = {
  saved?: boolean;
  appTitle?: string | null;
};

export function AppChrome() {
  const pathname = usePathname();
  const { token, ready, user, mustChangePassword } = useAuth();
  const signedIn = ready && Boolean(token) && !mustChangePassword;
  const inRegistry = pathname.startsWith("/anagrafiche");
  const inCatalog = pathname.startsWith("/configurazione");
  const inUsers = pathname.startsWith("/utenti");
  const inMonitoring = pathname.startsWith("/monitoraggio");
  const label = user?.businessName || user?.userName;
  const [title, setTitle] = useState<string | null>(null);

  useEffect(() => {
    if (!signedIn) {
      return;
    }
    const controller = new AbortController();
    fetch("/api/options/status", { headers: { Accept: "application/json" }, signal: controller.signal })
      .then((response) => (response.ok ? (response.json() as Promise<OptionsStatus>) : null))
      .then((status) => {
        if (status?.saved && typeof status.appTitle === "string") {
          setTitle(status.appTitle);
        }
      })
      .catch(() => undefined);
    return () => controller.abort();
  }, [signedIn]);

  useEffect(() => {
    function onTitle(event: Event) {
      const next = (event as CustomEvent<string>).detail;
      if (typeof next === "string") {
        setTitle(next);
      }
    }
    window.addEventListener("dem-options-title", onTitle);
    return () => window.removeEventListener("dem-options-title", onTitle);
  }, []);

  return (
    <>
      <header className="app-header">
        <Link className="brand" href="/">
          {title === null ? (
            <>
              <strong>DEM</strong>
              <span>Management Console</span>
            </>
          ) : (
            <strong className="brand-title">{title}</strong>
          )}
        </Link>
        {signedIn && label ? (
          <p className="welcome">
            Benvenuto <strong>{label}</strong>
          </p>
        ) : null}
      </header>
      {signedIn ? (
        <div className="app-toolbar">
          <nav className="module-nav" aria-label="Moduli">
            <Link href="/" aria-current={pathname === "/" ? "page" : undefined}>
              Home
            </Link>
            {canConfigure() ? (
              <>
                <Link href="/anagrafiche/aziende" aria-current={inRegistry ? "page" : undefined}>
                  Anagrafiche
                </Link>
                <Link href="/configurazione/flussi" aria-current={inCatalog ? "page" : undefined}>
                  Configurazione
                </Link>
              </>
            ) : null}
            {canReadMonitoring() ? (
              <Link href="/monitoraggio" aria-current={inMonitoring ? "page" : undefined}>
                Data flows monitoring
              </Link>
            ) : null}
            {canManageUsers() ? (
              <Link href="/utenti" aria-current={inUsers ? "page" : undefined}>
                Utenti
              </Link>
            ) : null}
          </nav>
          <SessionMenu />
        </div>
      ) : null}
    </>
  );
}
