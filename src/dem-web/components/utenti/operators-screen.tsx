"use client";

import { useEffect, useRef, useState } from "react";
import type { RuleListItem, UserActors, UserFlows, UserListItem, UserPlants } from "@/lib/user-types";
import { useResource, type ResourceState } from "@/lib/use-resource";
import { matchesQuery, SearchField } from "@/components/anagrafiche/fields";
import { RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { AssignmentList } from "@/components/utenti/assignment-list";

type Step = "overview" | "plants" | "actors" | "flows";

const STEP_TITLE: Record<Step, string> = {
  overview: "Scheda operatore",
  plants: "Stabilimenti",
  actors: "Attori",
  flows: "Flussi",
};

export function OperatorsScreen() {
  const users = useResource<UserListItem[]>("/api/users");
  const rules = useResource<RuleListItem[]>("/api/rules");
  const [query, setQuery] = useState("");
  const [userId, setUserId] = useState<number | null>(null);
  const [plantId, setPlantId] = useState<number | null>(null);
  const [step, setStep] = useState<Step>("overview");
  const dialogRef = useRef<HTMLDialogElement>(null);
  const titleRef = useRef<HTMLHeadingElement>(null);
  const plants = useResource<UserPlants>(userId ? `/api/users/${userId}/plants` : null);
  const actors = useResource<UserActors>(userId ? `/api/users/${userId}/actors` : null);
  const flows = useResource<UserFlows>(userId ? `/api/users/${userId}/flows` : null);
  const operatorId = rules.state.status === "ready" ? rules.state.items.find((rule) => rule.key === "OPERATOR")?.id : undefined;
  const rows = users.state.status === "ready" ? users.state.items.filter((user) => operatorId != null && user.ruleIds.includes(operatorId)) : [];
  const visible = rows.filter((user) => matchesQuery(query, [user.userId, user.username]));
  const selected = rows.find((user) => user.id === userId);
  const plantData = useReadySnapshot(plants.state, userId);
  const actorData = useReadySnapshot(actors.state, userId);
  const flowData = useReadySnapshot(flows.state, userId);
  const plantRows = plantData?.plants ?? [];
  const actorRows = actorData?.actors ?? [];
  const flowRows = flowData?.flows ?? [];
  const selectedPlant = plantRows.find((plant) => plant.id === plantId);
  const assignedPlants = plantRows.filter((plant) => plant.assigned);
  const actorsInContext = actorRows.filter((actor) => plantId == null || actor.plantIds.includes(plantId));
  const flowsInContext = flowRows.filter((flow) => plantId == null || flow.plantId == null || flow.plantId === plantId);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) {
      return;
    }
    if (userId != null) {
      if (!dialog.open) {
        dialog.showModal();
      }
      return;
    }
    if (dialog.open) {
      dialog.close();
    }
  }, [userId]);

  useEffect(() => {
    if (userId == null) {
      return;
    }
    titleRef.current?.focus();
  }, [userId, step]);

  function chooseUser(id: number) {
    setUserId(id);
    setPlantId(null);
    setStep("overview");
  }

  function closeOperator() {
    setUserId(null);
    setPlantId(null);
    setStep("overview");
  }

  return (
    <section className="sheet">
      <style>{`
        dialog.record-dialog.operator-level-dialog {
          padding: 1.15rem 1.2rem 1.2rem;
        }
        dialog.record-dialog.operator-level-dialog[open] {
          display: flex;
          flex-direction: column;
          overflow: hidden;
        }
        dialog.record-dialog.operator-level-dialog:modal {
          overscroll-behavior: contain;
        }
        dialog.record-dialog.operator-level-dialog .operator-dialog-scroll {
          flex: 1 1 auto;
          min-height: 0;
          overflow: auto;
          overscroll-behavior: contain;
        }
        dialog.record-dialog.operator-level-dialog .assign-menu-panel {
          position: relative;
          z-index: 2;
        }
        dialog.record-dialog.operator-level-dialog .assign-menu .assign-menu-list {
          max-height: min(16rem, 38vh);
          overscroll-behavior: contain;
        }
        dialog.record-dialog.operator-level-dialog .operator-level {
          grid-template-columns: minmax(0, 1fr) auto;
          align-items: center;
          gap: 0.1rem 0.75rem;
          margin-top: 0.45rem;
          padding: 0.4rem 0.7rem;
        }
        dialog.record-dialog.operator-level-dialog .operator-level legend,
        dialog.record-dialog.operator-level-dialog .operator-level .field-hint,
        dialog.record-dialog.operator-level-dialog .operator-level .status {
          grid-column: 1;
          margin: 0;
        }
        dialog.record-dialog.operator-level-dialog .operator-level .dialog-actions {
          grid-column: 2;
          grid-row: 1 / span 4;
          align-self: center;
          margin: 0;
        }
        dialog.record-dialog.operator-level-dialog::backdrop {
          overflow: hidden;
          overscroll-behavior: contain;
        }
        dialog.record-dialog.operator-level-dialog .dialog-head {
          display: grid;
          grid-template-columns: minmax(0, 1fr) auto;
          grid-template-areas:
            "kicker kicker"
            "title tools"
            "hint hint";
          align-items: center;
          column-gap: 1rem;
          row-gap: 0.15rem;
        }
        dialog.record-dialog.operator-level-dialog .dialog-head .nav-kicker {
          grid-area: kicker;
          margin: 0;
        }
        dialog.record-dialog.operator-level-dialog .dialog-head h2 {
          grid-area: title;
        }
        dialog.record-dialog.operator-level-dialog .dialog-head .field-hint {
          grid-area: hint;
          margin: 0;
        }
        .operator-dialog-tools {
          grid-area: tools;
          display: flex;
          align-items: center;
          justify-content: flex-end;
          gap: 0.5rem;
          min-width: 0;
        }
        .operator-context {
          display: flex;
          align-items: center;
          gap: 0.45rem;
          min-width: 0;
          max-width: min(28rem, 46vw);
          margin: 0;
          padding: 0.28rem 0.7rem;
          border: 1px solid var(--a-300);
          border-radius: 999px;
          background: linear-gradient(180deg, #f7faff, var(--ok-bg));
          box-shadow: inset 0 1px 0 rgb(255 255 255 / 0.85);
        }
        .operator-context-kicker {
          flex: 0 0 auto;
          color: var(--teal-ink);
          font-size: 0.72rem;
          font-weight: 750;
          letter-spacing: 0.06em;
          text-transform: uppercase;
        }
        .operator-context-code {
          display: inline-flex;
          flex: 0 0 auto;
          align-items: center;
          min-height: 1.4rem;
          padding: 0 0.5rem;
          border-radius: 999px;
          background: var(--a-600);
          color: white;
          font-size: 0.8rem;
          font-weight: 700;
          letter-spacing: 0.03em;
        }
        .operator-context-name {
          flex: 0 1 auto;
          min-width: 0;
          overflow: hidden;
          color: var(--ink);
          font-weight: 640;
          text-overflow: ellipsis;
          white-space: nowrap;
        }
        .operator-close {
          display: grid;
          flex: 0 0 auto;
          place-items: center;
          width: 2.75rem;
          height: 2.75rem;
          padding: 0;
          border: 1px solid var(--a-200);
          border-radius: 0.75rem;
          background: #fff;
          color: var(--teal-ink);
          cursor: pointer;
        }
        .operator-close:hover {
          background: var(--a-50);
        }
      `}</style>
      <header className="sheet-head">
        <div>
          <h1>Ruoli operatore</h1>
          <p>Apri un operatore e prosegui un passo alla volta: stabilimenti, poi attori e flussi.</p>
        </div>
        <button
          type="button"
          className="button button-quiet"
          onClick={() => {
            users.reload();
            rules.reload();
          }}
        >
          Ricarica
        </button>
      </header>
      {users.state.status === "loading" || rules.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {users.state.status === "error" ? <RegistryStatus status="error" message={users.state.message} /> : null}
      {rules.state.status === "error" ? <RegistryStatus status="error" message={rules.state.message} /> : null}
      {rows.length > 0 ? <SearchField id="operators-search" label="Cerca" value={query} onChange={setQuery} /> : null}
      {users.state.status === "ready" && rules.state.status === "ready" && rows.length === 0 ? (
        <RegistryStatus status="empty" message="Nessun operatore." />
      ) : null}
      {rows.length > 0 && visible.length === 0 ? <RegistryStatus status="empty" message="Nessun risultato." /> : null}
      {visible.length > 0 ? (
        <RegistryTable
          caption="Operatori"
          rows={visible}
          rowKey={(user) => String(user.id)}
          rowClassName={(user) => (user.id === userId ? "row-selected" : undefined)}
          actionsText={(user) => (user.id === userId ? "Aperto" : "Gestisci")}
          actions={(user) => (
            <RowAction
              label={user.id === userId ? "Aperto" : "Gestisci"}
              icon={user.id === userId ? "opened" : "open"}
              onClick={() => chooseUser(user.id)}
            />
          )}
          columns={[
            { id: "userId", label: "UserID", mono: true, filterText: (user) => user.userId, cell: (user) => user.userId },
            { id: "username", label: "Nome", filterText: (user) => user.username, cell: (user) => user.username },
          ]}
        />
      ) : null}

      <dialog
        ref={dialogRef}
        className="record-dialog record-dialog-wide operator-level-dialog"
        aria-labelledby="operatore-titolo"
        onClose={closeOperator}
        onCancel={(event) => {
          if (dialogRef.current?.querySelector(".assign-menu-panel")) {
            event.preventDefault();
          }
        }}
      >
        {userId == null ? null : (
          <>
            <header className="dialog-head">
              <p className="nav-kicker">{step === "overview" ? "Livello 1" : "Livello 2"}</p>
              <h2 id="operatore-titolo" ref={titleRef} tabIndex={-1}>
                {STEP_TITLE[step]}
              </h2>
              <p className="field-hint">{selected ? `${selected.userId} · ${selected.username}` : "Operatore"}</p>
              <div className="operator-dialog-tools">
                {selectedPlant ? (
                  <div className="operator-context" role="status">
                    <span className="operator-context-kicker">Contesto</span>
                    <span className="operator-context-code">{selectedPlant.code}</span>
                    <span className="operator-context-name">{selectedPlant.description}</span>
                  </div>
                ) : null}
                {selectedPlant ? (
                  <button type="button" className="button button-quiet" onClick={() => setPlantId(null)}>
                    Azzera contesto
                  </button>
                ) : null}
                <button type="button" className="operator-close" aria-label="Chiudi" onClick={() => dialogRef.current?.close()}>
                  <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
                    <path d="M3.2 3.2 12.8 12.8M12.8 3.2 3.2 12.8" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" />
                  </svg>
                </button>
              </div>
            </header>
            <div className="operator-dialog-scroll">
            {step === "overview" ? (
              <>
                <p className="field-hint">
                  Ogni passo ha il suo salvataggio. Uno stabilimento scelto come contesto restringe attori e flussi, e al salvataggio restano anche le assegnazioni nascoste dal filtro.
                </p>
                <LevelSummary
                  title="Stabilimenti"
                  hint="Dove può operare."
                  detail={summaryDetail(plants.state.status, assignedPlants.length, plantRows.length)}
                  extra={assignedPlants.length > 0 ? assignedPlants.map((plant) => plant.code).join(" · ") : "Nessuno stabilimento assegnato."}
                  onOpen={() => setStep("plants")}
                />
                <LevelSummary
                  title="Attori"
                  hint={selectedPlant ? `Visibili per ${selectedPlant.code}.` : "Elenco completo, finché non scegli uno stabilimento."}
                  detail={summaryDetail(
                    actors.state.status,
                    actorsInContext.filter((actor) => actor.assigned).length,
                    actorsInContext.length,
                    actorRows.filter((actor) => actor.assigned).length,
                  )}
                  onOpen={() => setStep("actors")}
                />
                <LevelSummary
                  title="Flussi"
                  hint={selectedPlant ? `Visibili per ${selectedPlant.code}.` : "Elenco completo, finché non scegli uno stabilimento."}
                  detail={summaryDetail(
                    flows.state.status,
                    flowsInContext.filter((flow) => flow.assigned).length,
                    flowsInContext.length,
                    flowRows.filter((flow) => flow.assigned).length,
                  )}
                  onOpen={() => setStep("flows")}
                />
                {plants.state.status === "error" ? <RegistryStatus status="error" message={plants.state.message} /> : null}
                {actors.state.status === "error" ? <RegistryStatus status="error" message={actors.state.message} /> : null}
                {flows.state.status === "error" ? <RegistryStatus status="error" message={flows.state.message} /> : null}
              </>
            ) : null}

            {step !== "overview" ? (
              <div className="dialog-actions">
                <button type="button" className="button button-quiet" onClick={() => setStep("overview")}>
                  Torna alla scheda
                </button>
                {step !== "plants" ? (
                  <button type="button" className="button button-quiet" onClick={() => setStep("plants")}>
                    {selectedPlant ? "Cambia stabilimento" : "Scegli uno stabilimento"}
                  </button>
                ) : null}
              </div>
            ) : null}

            {step === "plants" && !plantData && plants.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
            {step === "plants" && plants.state.status === "error" ? <RegistryStatus status="error" message={plants.state.message} /> : null}
            {step === "plants" && plantData ? (
              <>
                <p className="field-hint">
                  {assignedPlants.length} assegnati su {plantRows.length}. Filtra uno stabilimento per usarlo come contesto di attori e flussi.
                  {selectedPlant ? ` Contesto attuale: ${selectedPlant.code} · ${selectedPlant.description}.` : ""}
                </p>
                {selectedPlant ? (
                  <div className="dialog-actions">
                    <button type="button" className="button" onClick={() => setStep("actors")}>
                      Attori di {selectedPlant.code}
                    </button>
                    <button type="button" className="button" onClick={() => setStep("flows")}>
                      Flussi di {selectedPlant.code}
                    </button>
                  </div>
                ) : null}
                <AssignmentList
                  key={`plants:${userId}:${plantRows.map((plant) => `${plant.id}:${plant.assigned}`).join("|")}`}
                  title="Stabilimenti assegnabili"
                  path={`/api/users/${userId}/plants`}
                  rows={plantRows.map((plant) => ({
                    id: plant.id,
                    label: `${plant.code} · ${plant.description}`,
                    assigned: plant.assigned,
                  }))}
                  empty="Nessuno stabilimento attivo."
                  saveLabel="Salva stabilimenti"
                  searchMenu
                  selectedId={plantId}
                  onFilter={(row) => setPlantId(row.id)}
                  onSaved={plants.reload}
                />
              </>
            ) : null}

            {step === "actors" && !actorData && actors.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
            {step === "actors" && actors.state.status === "error" ? <RegistryStatus status="error" message={actors.state.message} /> : null}
            {step === "actors" && actorData ? (
              <>
                <p className="field-hint">{contextHint(selectedPlant, actorsInContext.filter((actor) => actor.assigned).length, actorRows.filter((actor) => actor.assigned).length)}</p>
                <AssignmentList
                  key={`actors:${userId}:${actorRows.map((actor) => `${actor.id}:${actor.assigned}`).join("|")}`}
                  title="Attori assegnabili"
                  path={`/api/users/${userId}/actors`}
                  rows={actorRows.map((actor) => ({
                    id: actor.id,
                    label: `${actor.code} · ${actor.description}`,
                    detail: actor.active ? undefined : "non attivo",
                    assigned: actor.assigned,
                    plantIds: actor.plantIds,
                  }))}
                  include={(row) => plantId == null || (row.plantIds ?? []).includes(plantId)}
                  empty="Nessun attore."
                  saveLabel="Salva attori"
                  searchMenu
                  onSaved={actors.reload}
                />
              </>
            ) : null}

            {step === "flows" && !flowData && flows.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
            {step === "flows" && flows.state.status === "error" ? <RegistryStatus status="error" message={flows.state.message} /> : null}
            {step === "flows" && flowData ? (
              <>
                <p className="field-hint">{contextHint(selectedPlant, flowsInContext.filter((flow) => flow.assigned).length, flowRows.filter((flow) => flow.assigned).length)}</p>
                <AssignmentList
                  key={`flows:${userId}:${flowRows.map((flow) => `${flow.id}:${flow.assigned}`).join("|")}`}
                  title="Flussi assegnabili"
                  path={`/api/users/${userId}/flows`}
                  rows={flowRows.map((flow) => ({
                    id: flow.id,
                    label: flow.description,
                    detail: [flow.active ? "Schema attivo" : "Schema non attivo", flow.delivery, flow.plant, flow.documentType].filter(Boolean).join(" · "),
                    assigned: flow.assigned,
                    plantId: flow.plantId,
                  }))}
                  include={(row) => plantId == null || row.plantId == null || row.plantId === plantId}
                  empty="Nessun flusso in anagrafica."
                  saveLabel="Salva flussi"
                  searchMenu
                  onSaved={flows.reload}
                />
              </>
            ) : null}
            </div>
          </>
        )}
      </dialog>
    </section>
  );
}

function useReadySnapshot<T>(state: ResourceState<T>, scope: number | null) {
  const [snapshot, setSnapshot] = useState<{ scope: number | null; items: T } | null>(null);
  if (snapshot && snapshot.scope !== scope) {
    setSnapshot(state.status === "ready" ? { scope, items: state.items } : null);
  } else if (state.status === "ready" && snapshot?.items !== state.items) {
    setSnapshot({ scope, items: state.items });
  }
  return snapshot && snapshot.scope === scope ? snapshot.items : null;
}

function summaryDetail(status: ResourceState<unknown>["status"], visibleAssigned: number, visibleTotal: number, assignedTotal?: number) {
  if (status === "loading" || status === "idle") {
    return "Caricamento in corso.";
  }
  if (status === "error") {
    return "Dato non disponibile.";
  }
  if (assignedTotal != null && assignedTotal !== visibleAssigned) {
    return `${visibleAssigned} assegnati su ${visibleTotal} visibili. ${assignedTotal} assegnati in tutto.`;
  }
  return `${visibleAssigned} assegnati su ${visibleTotal}.`;
}

function contextHint(plant: { code: string; description: string } | undefined, visibleAssigned: number, assignedTotal: number) {
  if (!plant) {
    return `Elenco completo: ${assignedTotal} assegnati. Scegli uno stabilimento per restringere le righe. Il salvataggio di questo passo è separato.`;
  }
  return `Contesto ${plant.code} · ${plant.description}: ${visibleAssigned} assegnati visibili, ${assignedTotal} in tutto. Le assegnazioni fuori elenco restano al salvataggio.`;
}

function LevelSummary({
  title,
  hint,
  detail,
  extra,
  onOpen,
}: {
  title: string;
  hint: string;
  detail: string;
  extra?: string;
  onOpen: () => void;
}) {
  return (
    <fieldset className="operator-level">
      <legend>{title}</legend>
      <p className="field-hint">{hint}</p>
      <p className="status">{detail}</p>
      {extra ? <p className="field-hint">{extra}</p> : null}
      <div className="dialog-actions">
        <button type="button" className="button" onClick={onOpen}>
          Apri {title.toLowerCase()}
        </button>
      </div>
    </fieldset>
  );
}
