"use client";

import { useState } from "react";
import type { RuleListItem, UserActorPlants, UserListItem } from "@/lib/user-types";
import { useResource } from "@/lib/use-resource";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { AssignmentList } from "@/components/utenti/assignment-list";

export function CustomersScreen() {
  const users = useResource<UserListItem[]>("/api/users");
  const rules = useResource<RuleListItem[]>("/api/rules");
  const [query, setQuery] = useState("");
  const [userId, setUserId] = useState<number | null>(null);
  const detail = useResource<UserActorPlants>(userId ? `/api/users/${userId}/actor-plants` : null);
  const customerId = rules.state.status === "ready" ? rules.state.items.find((rule) => rule.key === "CUSTOMER")?.id : undefined;
  const rows = users.state.status === "ready" ? users.state.items.filter((user) => customerId != null && user.ruleIds.includes(customerId)) : [];
  const visible = rows.filter((user) => matchesQuery(query, [user.userId, user.username]));

  return (
    <section className="sheet">
      <header className="sheet-head">
        <div>
          <h1>Ruoli cliente</h1>
          <p>Ogni riga è una coppia attore-stabilimento già presente in anagrafica. Due plant dello stesso attore si decidono separatamente.</p>
        </div>
        <button type="button" className="button button-quiet" onClick={() => { users.reload(); rules.reload(); }}>
          Ricarica
        </button>
      </header>
      {users.state.status === "loading" || rules.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {users.state.status === "error" ? <RegistryStatus status="error" message={users.state.message} /> : null}
      {rules.state.status === "error" ? <RegistryStatus status="error" message={rules.state.message} /> : null}
      {rows.length > 0 ? <SearchField id="customers-search" label="Cerca" value={query} onChange={setQuery} /> : null}
      <div className="association association-pair">
        <div>
          <h2 className="panel-title">Utenti</h2>
          {users.state.status === "ready" && rules.state.status === "ready" && rows.length === 0 ? (
            <RegistryStatus status="empty" message="Nessun cliente." />
          ) : null}
          {rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
          {visible.length > 0 ? (
            <RegistryTable
              caption="Clienti"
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
              ]}
            />
          ) : null}
        </div>
        <div>
          {!userId ? <p className="status">Apri un cliente per aggiornare le coppie attore-stabilimento.</p> : null}
          {detail.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
          {detail.state.status === "error" ? <RegistryStatus status="error" message={detail.state.message} /> : null}
          {detail.state.status === "ready" && userId ? (
            <AssignmentList
              key={`${userId}:${detail.state.items.actorPlants.map((row) => `${row.id}:${row.assigned}`).join("|")}`}
              title="Attori per stabilimento"
              path={`/api/users/${userId}/actor-plants`}
              rows={detail.state.items.actorPlants.map((row) => ({
                id: row.id,
                label: `${row.plantCode} · ${row.plant}`,
                detail: `${row.actorCode} · ${row.description}`,
                assigned: row.assigned,
              }))}
              empty="Nessuna coppia attore-stabilimento."
              saveLabel="Salva associazione"
              onSaved={detail.reload}
            />
          ) : null}
        </div>
      </div>
    </section>
  );
}
