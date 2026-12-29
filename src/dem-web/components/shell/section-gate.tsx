"use client";

import type { ReactNode } from "react";
import { canConfigure, canManageUsers } from "@/lib/auth";

const sections = {
  configuration: { allowed: canConfigure, who: "Administrator e LocalAdmin" },
  users: { allowed: canManageUsers, who: "Administrator" },
};

/** Il controllo vero è nel server: qui si evita di mostrare una pagina che non potrebbe leggere nulla. */
export function SectionGate({ section, children }: { section: keyof typeof sections; children: ReactNode }) {
  const { allowed, who } = sections[section];
  if (!allowed()) {
    return (
      <div className="workspace-main">
        <p className="status status-error" role="alert">
          Il tuo ruolo non può aprire questa sezione. È riservata a {who}.
        </p>
      </div>
    );
  }
  return children;
}
