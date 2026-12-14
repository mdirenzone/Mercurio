"use client";

import { useEffect, useRef, useState } from "react";
import type { UserListItem, UserRules } from "@/lib/user-types";
import { userStatus } from "@/lib/user-types";
import { useResource } from "@/lib/use-resource";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { AssignmentList } from "@/components/utenti/assignment-list";

export function RulesScreen() {
  const users = useResource<UserListItem[]>("/api/users");
  const usersPane = useRef<HTMLDivElement>(null);
  const [query, setQuery] = useState("");
  const [userId, setUserId] = useState<number | null>(null);
  const detail = useResource<UserRules>(userId ? `/api/users/${userId}/rules` : null);
  const rows = users.state.status === "ready" ? users.state.items : [];
  const visible = rows.filter((user) => matchesQuery(query, [user.userId, user.username, user.email]));

  useEffect(() => {
    const pane = usersPane.current;
    if (!pane) return;
    const root = pane;

    function onWheel(event: WheelEvent) {
      const nodes = [root, ...root.querySelectorAll<HTMLElement>(".table-wrap")].filter((el): el is HTMLElement => el !== null);
      const scroller = nodes.reduce<HTMLElement | null>((best, el) => {
        const room = el.scrollHeight - el.clientHeight;
        if (room <= 1) return best;
        if (!best || room > best.scrollHeight - best.clientHeight) return el;
        return best;
      }, null);
      if (!scroller || event.deltaY === 0) return;
      const delta = event.deltaMode === 1 ? event.deltaY * 16 : event.deltaMode === 2 ? event.deltaY * scroller.clientHeight : event.deltaY;
      const max = scroller.scrollHeight - scroller.clientHeight;
      const next = Math.max(0, Math.min(max, scroller.scrollTop + delta));
      if (next === scroller.scrollTop) return;
      scroller.scrollTop = next;
      event.preventDefault();
    }

    root.addEventListener("wheel", onWheel, { passive: false });
    return () => root.removeEventListener("wheel", onWheel);
  }, []);

  return (
    <section className="sheet">
      <header className="sheet-head">
        <div>
          <h1>Regole</h1>
          <p>Le quattro regole sono indipendenti. Lo stato attivo si legge qui e si cambia nella scheda utente.</p>
        </div>
        <button type="button" className="button button-quiet" onClick={users.reload}>
          Ricarica
        </button>
      </header>
      {users.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {users.state.status === "error" ? <RegistryStatus status="error" message={users.state.message} /> : null}
      {rows.length > 0 ? <SearchField id="rules-search" label="Cerca" value={query} onChange={setQuery} /> : null}
      <div className="association association-pair">
        <div ref={usersPane}>
          {users.state.status === "ready" && rows.length === 0 ? <RegistryStatus status="empty" message="Nessun utente." /> : null}
          {rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
          {visible.length > 0 ? (
            <RegistryTable
              caption="Utenti e regole"
              rows={visible}
              rowKey={(user) => String(user.id)}
              rowClassName={(user) => (user.id === userId ? "row-selected" : undefined)}
              actionsText={(user) => (user.id === userId ? "Aperto" : "Apri")}
              actions={(user) => (
                <RowAction
                  label={user.id === userId ? "Aperto" : "Apri"}
                  icon={user.id === userId ? "opened" : "open"}
                  onClick={() => setUserId(user.id)}
                />
              )}
              columns={[
                { id: "userId", label: "UserID", mono: true, filterText: (user) => user.userId, cell: (user) => user.userId },
                { id: "username", label: "Nome", filterText: (user) => user.username, cell: (user) => user.username },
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
        </div>
        <div>
          {!userId ? <p className="status">Apri un utente per aggiornare le regole.</p> : null}
          {userId && detail.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
          {detail.state.status === "error" ? <RegistryStatus status="error" message={detail.state.message} /> : null}
          {detail.state.status === "ready" ? (
            <AssignmentList
              key={`${detail.state.items.id}:${detail.state.items.rules.map((rule) => `${rule.id}:${rule.assigned}`).join("|")}`}
              title={detail.state.items.username}
              path={`/api/users/${detail.state.items.id}/rules`}
              rows={detail.state.items.rules.map((rule) => ({
                id: rule.id,
                label: rule.title,
                detail: rule.description,
                assigned: rule.assigned,
              }))}
              empty="Nessuna regola."
              saveLabel="Salva regole"
              savedMessage="Regole salvate."
              onSaved={() => {
                detail.reload();
                users.reload();
              }}
            />
          ) : null}
        </div>
      </div>
    </section>
  );
}
