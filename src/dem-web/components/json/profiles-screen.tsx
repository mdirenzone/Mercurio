"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { ActiveBadge, RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { Dialog, StateBadge } from "@/components/json/shared";
import { ApiError, apiGet, apiSend } from "@/lib/api";
import type { ContractSummary, DraftResult, ProfileDetail, ProfileSummary, ProfileVersion } from "@/lib/json-types";
import { useResource } from "@/lib/use-resource";

const stateNames: Record<ProfileVersion["state"], string> = { B: "Bozza", A: "Attiva", S: "Archiviata" };
const when = (value: string | null) => (value ? new Date(value).toLocaleString("it-IT", { dateStyle: "short", timeStyle: "short" }) : "");

export function ProfilesScreen() {
  const router = useRouter();
  const list = useResource<ProfileSummary[]>("/api/json-profiles");
  const contracts = useResource<ContractSummary[]>("/api/json-contracts");
  const [query, setQuery] = useState("");
  const [versions, setVersions] = useState<ProfileDetail | null>(null);
  const [showContracts, setShowContracts] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function run(action: () => Promise<unknown>) {
    setBusy(true);
    setNotice(null);
    try {
      await action();
    } catch (error) {
      setNotice(error instanceof ApiError ? error.message : "L'operazione non è riuscita.");
    } finally {
      setBusy(false);
      list.reload();
    }
  }

  const refresh = async (id: number) => setVersions(await apiGet<ProfileDetail>(`/api/json-profiles/${id}`));
  const rows = list.state.status === "ready" ? list.state.items : [];
  const visible = rows.filter((row) => matchesQuery(query, [row.name, row.schema, String(row.id)]));
  const swaggers = contracts.state.status === "ready" ? contracts.state.items : [];

  return (
    <section className="sheet">
      <header className="sheet-head">
        <div>
          <h1>Profili JSON</h1>
          <p>Come si traducono i JSON dei clienti nei CSV dei servizi DEM, e viceversa. Un profilo per ogni tipo di documento.</p>
        </div>
        <div className="excel-toolbar">
          <Link className="button" href="/configurazione/json/profilo">
            Nuovo
          </Link>
          <button type="button" className="button button-quiet" onClick={() => setShowContracts(true)}>
            Swagger dei clienti ({swaggers.length})
          </button>
        </div>
      </header>
      {list.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {list.state.status === "error" ? <RegistryStatus status="error" message={list.state.message} /> : null}
      {list.state.status === "ready" && rows.length === 0 ? <RegistryStatus status="empty" message="Nessun profilo. Per crearne uno servono un file di esempio del cliente e, meglio, lo schema con i campi." /> : null}
      {notice ? <RegistryStatus status="error" message={notice} /> : null}
      {rows.length > 0 ? <SearchField id="json-profiles-search" label="Cerca nome o schema" value={query} onChange={setQuery} /> : null}
      {rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
      {visible.length > 0 ? (
        <RegistryTable
          caption="Profili JSON"
          rows={visible}
          rowKey={(row) => String(row.id)}
          actionsText={() => ""}
          actions={(row) => (
            <>
              <RowAction label="Modifica" icon="edit" onClick={() => router.push(`/configurazione/json/profilo?id=${row.id}`)} />
              <RowAction label="Da riportare nella console online" icon="open" onClick={() => router.push(`/configurazione/json/riepilogo?id=${row.id}`)} />
              <RowAction label="Versioni e stato" icon="opened" disabled={busy} onClick={() => void run(() => refresh(row.id))} />
              <RowAction
                label="Copia"
                icon="clone"
                disabled={busy}
                onClick={() => { if (window.confirm(`Copiare il profilo «${row.name}»? La copia nasce come bozza.`)) void run(() => apiSend<DraftResult>(`/api/json-profiles/${row.id}/clone`, { method: "POST", body: "{}" })); }}
              />
            </>
          )}
          columns={[
            { id: "id", label: "Id", mono: true, filterText: (row) => String(row.id), cell: (row) => row.id },
            { id: "name", label: "Nome", filterText: (row) => row.name, cell: (row) => row.name },
            { id: "direction", label: "Direzione", filterText: (row) => (row.direction === 1 ? "Ricezione" : "Invio"), cell: (row) => (row.direction === 1 ? "Ricezione" : "Invio") },
            { id: "schema", label: "Schema", filterText: (row) => row.schema ?? "", cell: (row) => (row.schemaId ? `${row.schemaId} ${row.schema ?? ""}` : "") },
            { id: "version", label: "Versioni", filterText: (row) => `${row.activeVersion ? "attiva" : ""} ${row.draftVersion ? "bozza" : ""}`, cell: (row) => [row.activeVersion ? `${row.activeVersion} attiva` : "", row.draftVersion ? `${row.draftVersion} bozza` : ""].filter(Boolean).join(", ") },
            { id: "enabled", label: "Stato", filterText: (row) => (row.enabled && row.activeVersion ? "Attivo" : "Non attivo"), cell: (row) => <ActiveBadge active={row.enabled && row.activeVersion !== null} /> },
          ]}
        />
      ) : null}

      {versions ? (
        <Dialog title={versions.name} wide onClose={() => setVersions(null)}>
          {notice ? <RegistryStatus status="error" message={notice} /> : null}
          <p className="mapping-hint">Si modifica solo la bozza. Per tornare a una versione precedente la si riprende come nuova bozza: quella attiva continua a funzionare finché la bozza non viene attivata.</p>
          <div className="mapping-scroll json-tall">
            <table className="mapping-table">
              <thead>
                <tr>
                  <th>Versione</th>
                  <th>Stato</th>
                  <th>Creata</th>
                  <th>Attivata</th>
                  <th>Nota</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {versions.versions.map((version) => (
                  <tr key={version.number}>
                    <td>{version.number}</td>
                    <td>
                      <StateBadge tone={version.state === "A" ? "ok" : version.state === "B" ? "todo" : "quiet"}>{stateNames[version.state]}</StateBadge>
                    </td>
                    <td>{[when(version.createdAt), version.createdBy].filter(Boolean).join(", ")}</td>
                    <td>{[when(version.activatedAt), version.activatedBy].filter(Boolean).join(", ")}</td>
                    <td>{version.note}</td>
                    <td className="json-pick-actions">
                      {version.state === "B" && versions.versions.length > 1 ? (
                        <button type="button" className="button button-quiet" disabled={busy} onClick={() => { if (window.confirm(`Eliminare la bozza ${version.number}?`)) void run(async () => { await apiSend(`/api/json-profiles/${versions.id}/draft?revision=${version.revision}`, { method: "DELETE" }); await refresh(versions.id); }); }}>
                          Elimina bozza
                        </button>
                      ) : null}
                      {version.state !== "B" ? (
                        <button type="button" className="button button-quiet" disabled={busy || versions.versions.some((item) => item.state === "B")} onClick={() => void run(async () => { await apiSend(`/api/json-profiles/${versions.id}/versions/${version.number}/restore`, { method: "POST" }); await refresh(versions.id); })}>
                          Riprendi come bozza
                        </button>
                      ) : null}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="dialog-actions">
            <button type="button" className="button button-quiet" disabled={busy} onClick={() => void run(async () => { await apiSend(`/api/json-profiles/${versions.id}/enabled`, { method: "POST", body: JSON.stringify({ enabled: !versions.enabled }) }); await refresh(versions.id); })}>
              {versions.enabled ? "Disattiva il profilo" : "Riattiva il profilo"}
            </button>
            <button type="button" className="button button-quiet" disabled={busy || (versions.enabled && versions.versions.some((item) => item.state === "A"))} onClick={() => { if (window.confirm(`Eliminare il profilo «${versions.name}» con tutte le sue versioni?`)) void run(async () => { await apiSend(`/api/json-profiles/${versions.id}`, { method: "DELETE" }); setVersions(null); }); }}>
              Elimina il profilo
            </button>
            {versions.enabled && versions.versions.some((item) => item.state === "A") ? <span className="mapping-hint">Per eliminarlo va prima disattivato.</span> : null}
          </div>
        </Dialog>
      ) : null}

      {showContracts ? (
        <Dialog title="Swagger dei clienti" onClose={() => setShowContracts(false)}>
          <p className="mapping-hint">Servono a controllare i messaggi prima dell&apos;invio. Si caricano dal passo 1 di un profilo in invio. Una nuova versione si aggiunge accanto alla vecchia, che resta collegata ai profili che la usano.</p>
          {notice ? <RegistryStatus status="error" message={notice} /> : null}
          <ul className="json-files">
            {swaggers.map((item) => (
              <li key={item.id}>
                <strong>{item.name}</strong>
                <span className="mapping-hint">{[item.version, when(item.createdAt), item.createdBy].filter(Boolean).join(", ")}</span>
                <button type="button" className="button button-quiet" disabled={busy} onClick={() => { if (window.confirm(`Eliminare lo swagger «${item.name}»?`)) void run(async () => { await apiSend(`/api/json-contracts/${item.id}`, { method: "DELETE" }); contracts.reload(); }); }}>
                  Elimina
                </button>
              </li>
            ))}
          </ul>
          {swaggers.length === 0 ? <p>Nessuno swagger caricato.</p> : null}
        </Dialog>
      ) : null}
    </section>
  );
}
