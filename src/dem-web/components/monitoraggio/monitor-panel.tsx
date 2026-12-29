"use client";

import { useState } from "react";
import {
  formatDay,
  formatHour,
  windowDays,
  type CellState,
  type MonitorCell,
  type MonitorGrid,
  type TransmissionQuery,
} from "@/lib/monitoring";
import type { ResourceState } from "@/lib/use-resource";

const stateLabels: Record<CellState, string> = {
  A: "nessuna trasmissione",
  P: "almeno una Pending",
  O: "tutte OK",
  K: "nessuna OK",
  E: "esiti misti",
};

const hours = Array.from({ length: 24 }, (_, hour) => hour);
const emptyCell: MonitorCell = { count: 0, state: "A", excluded: 0 };

export function MonitorPanel({
  state,
  path,
  lastDay,
  outdated,
  query,
  onMove,
  onGoTo,
  onReload,
  onOpen,
}: {
  state: ResourceState<MonitorGrid>;
  path: string | null;
  lastDay: string;
  outdated: boolean;
  query: TransmissionQuery | null;
  onMove: (days: number) => void;
  onGoTo: (day: string) => void;
  onReload: () => void;
  onOpen: (day: string, hour: number) => void;
}) {
  const [target, setTarget] = useState("");
  const loading = state.status === "loading";
  const grid = state.status === "ready" ? state.items : null;

  return (
    <section className="mon-panel mon-monitor" aria-labelledby="mon-monitor-title">
      <header className="mon-panel-head">
        <h2 id="mon-monitor-title">{path ? `Monitor - ${path}` : "Monitor"}</h2>
        <div className="mon-tools">
          <button type="button" className="mon-button" title="Go to the previous seven days" onClick={() => onMove(-7)}>
            Last week
          </button>
          <button type="button" className="mon-button" title="Go to the previous one day" onClick={() => onMove(-1)}>
            Last day
          </button>
          <button type="button" className="mon-button" title="Go the next day" onClick={() => onMove(1)}>
            Next day
          </button>
          <button type="button" className="mon-button" title="Go to the seven days later" onClick={() => onMove(7)}>
            Next week
          </button>
          <form
            className="mon-goto"
            onSubmit={(event) => {
              event.preventDefault();
              if (target) {
                onGoTo(target);
              }
            }}
          >
            <input
              type="date"
              aria-label="Giorno da mostrare come prima colonna"
              min="2000-01-01"
              max="2099-12-31"
              required
              value={target}
              onChange={(event) => setTarget(event.target.value)}
            />
            <button type="submit" className="mon-button" title="Go to day select">
              Go to day
            </button>
          </form>
          <button type="button" className="mon-button" title="Reload grid" onClick={onReload}>
            Reload
          </button>
        </div>
        {outdated ? (
          <p className="mon-warning" role="status">
            Flow active only è cambiato: premi Reload per aggiornare i conteggi.
          </p>
        ) : null}
        {state.status === "error" ? (
          <p className="status status-error" role="alert">
            {state.message}
          </p>
        ) : null}
      </header>
      <div className="mon-scroll" aria-busy={loading}>
        <table className="mon-grid">
          <caption className="visually-hidden">Trasmissioni per ora e giorno di ricezione</caption>
          <thead>
            <tr>
              <th scope="col">Hours</th>
              {windowDays(lastDay).map((day) => (
                <th key={day} scope="col">
                  {formatDay(day)}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {hours.map((hour) => (
              <tr key={hour}>
                <th scope="row">{formatHour(hour)}</th>
                {windowDays(lastDay).map((day, index) => (
                  <GridCell
                    key={day}
                    day={day}
                    hour={hour}
                    cell={grid?.hours[hour]?.cells[index] ?? emptyCell}
                    // Senza un nodo la griglia è tutta a zero, ma non c'è un perimetro da aprire.
                    disabled={grid === null}
                    loading={loading}
                    selected={query?.day === day && query.hour === hour}
                    onOpen={onOpen}
                  />
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <footer className="mon-legend">
        {(["O", "E", "K", "P"] as const).map((key) => (
          <span key={key} className={`mon-key mon-state-${key}`}>
            {stateLabels[key]}
          </span>
        ))}
        <span>+n: codice 90 (RX GATEWAY - Completed), fuori dal conteggio e visibile nel dettaglio</span>
      </footer>
    </section>
  );
}

function GridCell({
  day,
  hour,
  cell,
  disabled,
  loading,
  selected,
  onOpen,
}: {
  day: string;
  hour: number;
  cell: MonitorCell;
  disabled: boolean;
  loading: boolean;
  selected: boolean;
  onOpen: (day: string, hour: number) => void;
}) {
  const blank = cell.count === 0 && cell.excluded === 0;
  const excluded = cell.excluded > 0 ? `, più ${cell.excluded} con codice 90 solo nel dettaglio` : "";
  const label = `${formatDay(day)} ${formatHour(hour)}: ${cell.count} trasmissioni, ${stateLabels[cell.state]}${excluded}`;
  return (
    <td className={`mon-state-${cell.state}${selected ? " is-selected" : ""}`}>
      <button
        type="button"
        disabled={disabled}
        // Le celle vuote restano cliccabili, ma non allungano il giro con il tasto Tab.
        tabIndex={blank ? -1 : 0}
        title={label}
        aria-label={label}
        aria-pressed={selected}
        onClick={() => onOpen(day, hour)}
      >
        {loading ? "" : cell.count}
        {cell.excluded > 0 ? <small>+{cell.excluded}</small> : null}
      </button>
    </td>
  );
}
