"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError, apiSend, resourcePath } from "@/lib/api";
import type { ActorPlantIndexItem, ActorPlantLink, ActorPlantOverview } from "@/lib/types";
import { useResource } from "@/lib/use-resource";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { ActiveBadge, RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { WarningDialog } from "@/components/anagrafiche/warning-dialog";

function PlantChecklist({
  path,
  plants,
  onReload,
}: {
  path: string;
  plants: ActorPlantLink[];
  onReload: () => void;
}) {
  const [checked, setChecked] = useState(() => plants.filter((plant) => plant.assigned).map((plant) => plant.plantCode));
  const [serverError, setServerError] = useState<string | null>(null);
  const [warning, setWarning] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [saved, setSaved] = useState(false);

  function toggle(code: string) {
    setSaved(false);
    setChecked((current) => (current.includes(code) ? current.filter((item) => item !== code) : [...current, code]));
  }

  async function save() {
    setPending(true);
    setServerError(null);
    setWarning(null);
    setSaved(false);
    try {
      await apiSend(path, {
        method: "PUT",
        body: JSON.stringify({ plantCodes: checked }),
      });
      setSaved(true);
      onReload();
    } catch (error) {
      if (error instanceof ApiError && error.constraint) {
        setWarning(error.message);
      } else {
        setServerError(error instanceof ApiError ? error.message : "L'operazione non è riuscita.");
      }
    } finally {
      setPending(false);
    }
  }

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault();
        void save();
      }}
    >
      {serverError ? (
        <p className="status status-error" role="alert">
          {serverError}
        </p>
      ) : null}
      {saved ? (
        <p className="status" role="status">
          Associazione salvata.
        </p>
      ) : null}
      {plants.length === 0 ? (
        <RegistryStatus status="empty" message="Nessuno stabilimento attivo da associare." />
      ) : (
        <fieldset>
          <legend>Stabilimenti attivi</legend>
          <ul className="check-list">
            {plants.map((plant) => (
              <li key={plant.plantCode}>
                <input
                  id={`plant-${plant.plantCode}`}
                  type="checkbox"
                  checked={checked.includes(plant.plantCode)}
                  onChange={() => toggle(plant.plantCode)}
                />
                <label htmlFor={`plant-${plant.plantCode}`}>
                  {plant.plantCode} · {plant.description}
                  {plant.active ? "" : " · non attivo"}
                </label>
              </li>
            ))}
          </ul>
        </fieldset>
      )}
      <div className="dialog-actions">
        <button type="submit" className="button" disabled={pending}>
          Salva associazione
        </button>
      </div>
      <WarningDialog message={warning} onClose={() => setWarning(null)} />
    </form>
  );
}

export function AssociationsScreen() {
  const index = useResource<ActorPlantIndexItem[]>("/api/actor-plants");
  const actorsPane = useRef<HTMLDivElement>(null);
  const [query, setQuery] = useState("");
  const [actorCode, setActorCode] = useState("");
  const overviewPath = actorCode ? `${resourcePath("/api/actors", actorCode)}/plants` : null;
  const overview = useResource<ActorPlantOverview>(overviewPath);
  const rows = index.state.status === "ready" ? index.state.items : [];
  const visible = rows.filter((actor) =>
    matchesQuery(query, [actor.actorCode, actor.description, actor.companyCode, actor.plantCodes.join(" ")]),
  );

  useEffect(() => {
    const pane = actorsPane.current;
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
          <h1>Attori e stabilimenti</h1>
          <p>Gli attori mostrano gli stabilimenti già legati. In scheda compaiono gli stabilimenti attivi, più quelli non attivi già associati.</p>
        </div>
      </header>

      {index.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {index.state.status === "error" ? <RegistryStatus status="error" message={index.state.message} /> : null}

      {rows.length > 0 ? <SearchField id="association-search" label="Cerca" value={query} onChange={setQuery} /> : null}

      <div className="association">
        <div className="association-actors" ref={actorsPane}>
          {index.state.status === "ready" && rows.length === 0 ? (
            <RegistryStatus status="empty" message="Nessun attore." />
          ) : null}
          {rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
          {visible.length > 0 ? (
            <RegistryTable
              caption="Attori e stabilimenti già legati"
              rows={visible}
              rowKey={(actor) => actor.actorCode}
              rowClassName={(actor) => (actor.actorCode === actorCode ? "row-selected" : undefined)}
              actionsText={(actor) => (actor.actorCode === actorCode ? "Aperto" : "Apri")}
              actions={(actor) => (
                <RowAction
                  label={actor.actorCode === actorCode ? "Aperto" : "Apri"}
                  icon={actor.actorCode === actorCode ? "opened" : "open"}
                  onClick={() => setActorCode(actor.actorCode)}
                />
              )}
              columns={[
                { id: "code", label: "Codice", mono: true, filterText: (actor) => actor.actorCode, cell: (actor) => actor.actorCode },
                { id: "description", label: "Descrizione", filterText: (actor) => actor.description, cell: (actor) => actor.description },
                {
                  id: "plants",
                  label: "Stabilimenti",
                  filterText: (actor) => (actor.plantCodes.length > 0 ? actor.plantCodes.join(", ") : "—"),
                  cell: (actor) => (actor.plantCodes.length > 0 ? actor.plantCodes.join(", ") : "—"),
                },
                {
                  id: "status",
                  label: "Stato",
                  filterText: (actor) => (actor.active ? "Attivo" : "Non attivo"),
                  cell: (actor) => <ActiveBadge active={actor.active} />,
                },
              ]}
            />
          ) : null}
        </div>

        <div>
          {!actorCode ? <p className="status">Apri un attore per aggiornare gli stabilimenti.</p> : null}
          {actorCode && overview.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
          {overview.state.status === "error" ? <RegistryStatus status="error" message={overview.state.message} /> : null}
          {overview.state.status === "ready" && overviewPath ? (
            <PlantChecklist
              key={`${actorCode}:${overview.state.items.plants.map((plant) => `${plant.plantCode}:${plant.assigned}:${plant.active}`).join("|")}`}
              path={overviewPath}
              plants={overview.state.items.plants}
              onReload={() => {
                overview.reload();
                index.reload();
              }}
            />
          ) : null}
        </div>
      </div>
    </section>
  );
}
