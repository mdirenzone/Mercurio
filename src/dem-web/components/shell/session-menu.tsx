"use client";

import { useAuth } from "@/components/shell/auth-gate";

export function SessionMenu() {
  const { logout } = useAuth();

  return (
    <div className="session-menu">
      <button type="button" onClick={logout}>
        Esci
      </button>
    </div>
  );
}
