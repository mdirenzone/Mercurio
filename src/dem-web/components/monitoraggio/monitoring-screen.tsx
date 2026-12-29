"use client";

import { useCallback, useState } from "react";
import { DetailPanel } from "@/components/monitoraggio/detail-panel";
import { MonitorPanel } from "@/components/monitoraggio/monitor-panel";
import { TreePanel, type SearchKind, type TreeFilters } from "@/components/monitoraggio/tree-panel";
import { canReadMonitoring } from "@/lib/auth";
import {
  addDays,
  formatDateTime,
  formatDay,
  formatHour,
  monitoringPath,
  scopeParams,
  todayIso,
  WINDOW_DAYS,
  type MonitorGrid,
  type MonitoringTree,
  type MonitoringView,
  type Scope,
  type SyncStatus,
  type TransmissionQuery,
  type TreeNode,
} from "@/lib/monitoring";
import { useResource } from "@/lib/use-resource";

const defaultFilters: TreeFilters = { activeOnly: true, todayOnly: false, companyId: null, plantId: null, actorId: null };
const noSearch = { docKey: "", masterInfo: "" };

export function MonitoringScreen() {
  if (!canReadMonitoring()) {
    return (
      <div className="workspace monitoring">
        <p className="status status-error" role="alert">
          Il tuo ruolo non può aprire questa sezione.
        </p>
      </div>
    );
  }
  return <MonitoringBoard />;
}

function MonitoringBoard() {
  const [view, setView] = useState<MonitoringView>("flows");
  const [filters, setFilters] = useState(defaultFilters);
  const [search, setSearch] = useState(noSearch);
  const [searchError, setSearchError] = useState<string | null>(null);
  const [lastDay, setLastDay] = useState(todayIso);
  const [scope, setScope] = useState<Scope | null>(null);
  const [query, setQuery] = useState<TransmissionQuery | null>(null);
  const [selectedId, setSelectedId] = useState<number | null>(null);

  const status = useResource<SyncStatus>("/api/monitoring/status");
  const tree = useResource<MonitoringTree>(monitoringPath("tree", { view, ...filters }));
  const grid = useResource<MonitorGrid>(scope ? monitoringPath("grid", { ...scopeParams(scope, view), lastDay }) : null);

  function clearDetail() {
    setQuery(null);
    setSelectedId(null);
  }

  function clearSelection() {
    setScope(null);
    clearDetail();
    setSearchError(null);
  }

  const selectNode = useCallback(
    (node: TreeNode, path: string) => {
      setScope({ node, path, activeOnly: filters.activeOnly });
      setQuery(null);
      setSelectedId(null);
      setSearchError(null);
    },
    [filters.activeOnly],
  );

  // Come online: gli interruttori aggiornano subito solo l'albero. Monitor li recepisce alla lettura successiva.
  function refreshMonitor(nextLastDay: string) {
    setLastDay(nextLastDay);
    if (scope) {
      setScope({ ...scope, activeOnly: filters.activeOnly });
    }
  }

  function changeCombo(next: Partial<TreeFilters>) {
    setFilters({ ...filters, ...next });
    clearSelection();
    setLastDay(todayIso());
  }

  function resetFilters() {
    setFilters(defaultFilters);
    setSearch(noSearch);
    clearSelection();
  }

  function changeView() {
    setView(view === "po" ? "flows" : "po");
    resetFilters();
  }

  function runSearch(kind: SearchKind) {
    const value = search[kind];
    const label = kind === "docKey" ? "Doc key" : "Master info";
    if (!value.trim()) {
      setSearchError(`Inserisci il valore da cercare in ${label}.`);
      return;
    }
    setSearch({ ...noSearch, [kind]: value });
    setSearchError(scope ? null : "Seleziona prima un nodo dell'albero: la ricerca vale solo al suo interno.");
    setSelectedId(null);
    setQuery({
      title: `Transmission ${kind === "docKey" ? "Doc Key" : "Master Info"} ${value}`,
      path: scope ? monitoringPath("transmissions", { ...scopeParams(scope, view), [kind]: value }) : null,
    });
  }

  function openCell(day: string, hour: number) {
    if (!scope) {
      return;
    }
    setSelectedId(null);
    setQuery({
      title: `Transmission ${formatDay(day)} ${formatHour(hour)}`,
      path: monitoringPath("transmissions", { ...scopeParams(scope, view), day, hour }),
      day,
      hour,
    });
  }

  return (
    <div className="workspace monitoring">
      <header className="mon-head">
        <h1>Data flows monitoring</h1>
        <SyncNotice state={status.state} />
        <p className="mon-readonly" id="mon-readonly">
          Sola consultazione. Reworks, Upload, Send, Unlock e le consegne manuali si usano dalla console online: i servizi RX/TX non leggono
          questa copia.
        </p>
      </header>
      <div className="mon-areas">
        <TreePanel
          view={view}
          state={tree.state}
          filters={filters}
          search={search}
          searchError={searchError}
          selectedId={scope?.node.id ?? null}
          onToggle={(next) => setFilters({ ...filters, ...next })}
          onCombo={changeCombo}
          onReset={resetFilters}
          onSearchText={(kind, value) => {
            setSearch({ ...search, [kind]: value });
            setSearchError(null);
          }}
          onSearch={runSearch}
          onChangeView={changeView}
          onSelect={selectNode}
        />
        <MonitorPanel
          state={grid.state}
          path={scope?.path ?? null}
          lastDay={lastDay}
          outdated={scope !== null && scope.activeOnly !== filters.activeOnly}
          query={query}
          onMove={(days) => refreshMonitor(addDays(lastDay, days))}
          onGoTo={(day) => refreshMonitor(addDays(day, WINDOW_DAYS - 1))}
          onReload={() => {
            refreshMonitor(lastDay);
            grid.reload();
            status.reload();
          }}
          onOpen={openCell}
        />
        <DetailPanel view={view} query={query} selectedId={selectedId} onSelect={setSelectedId} />
      </div>
    </div>
  );
}

function SyncNotice({ state }: { state: ReturnType<typeof useResource<SyncStatus>>["state"] }) {
  if (state.status === "error") {
    return (
      <p className="mon-sync is-stale" role="alert">
        {state.message}
      </p>
    );
  }
  if (state.status !== "ready") {
    return <p className="mon-sync">Lettura dello stato della copia.</p>;
  }
  if (!state.items.lastOk) {
    return <p className="mon-sync is-stale">La copia dalla console online non è mai stata completata.</p>;
  }
  return (
    <p className={state.items.stale ? "mon-sync is-stale" : "mon-sync"}>
      Dati aggiornati al <strong>{formatDateTime(state.items.lastOk).slice(0, 16)}</strong>
      {state.items.stale ? ". Le trasmissioni successive sono solo nella console online." : null}
    </p>
  );
}
