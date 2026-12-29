"use client";

import { memo, useCallback, useState } from "react";
import { UnavailableButton } from "@/components/monitoraggio/unavailable-button";
import { canFilterByPlant } from "@/lib/auth";
import type { MonitoringTree, MonitoringView, Option, TreeNode } from "@/lib/monitoring";
import type { ResourceState } from "@/lib/use-resource";

export type TreeFilters = {
  activeOnly: boolean;
  todayOnly: boolean;
  companyId: number | null;
  plantId: number | null;
  actorId: number | null;
};

export type SearchKind = "docKey" | "masterInfo";

const nothingCollapsed: ReadonlySet<string> = new Set();

export function TreePanel({
  view,
  state,
  filters,
  search,
  searchError,
  selectedId,
  onToggle,
  onCombo,
  onReset,
  onSearchText,
  onSearch,
  onChangeView,
  onSelect,
}: {
  view: MonitoringView;
  state: ResourceState<MonitoringTree>;
  filters: TreeFilters;
  search: Record<SearchKind, string>;
  searchError: string | null;
  selectedId: string | null;
  onToggle: (next: Partial<TreeFilters>) => void;
  onCombo: (next: Partial<TreeFilters>) => void;
  onReset: () => void;
  onSearchText: (kind: SearchKind, value: string) => void;
  onSearch: (kind: SearchKind) => void;
  onChangeView: () => void;
  onSelect: (node: TreeNode, path: string) => void;
}) {
  const [collapsed, setCollapsed] = useState(nothingCollapsed);
  const tree = state.status === "ready" ? state.items : null;
  const po = view === "po";
  const allFilters = canFilterByPlant();

  const toggle = useCallback((id: string) => {
    setCollapsed((current) => {
      const next = new Set(current);
      if (!next.delete(id)) {
        next.add(id);
      }
      return next;
    });
  }, []);

  return (
    <section className="mon-panel mon-tree" aria-labelledby="mon-tree-title">
      <header className="mon-panel-head">
        <h2 id="mon-tree-title">Company/Plant/Actor</h2>
        <div className="mon-tools">
          <button
            type="button"
            className="mon-button"
            title="Collapse all rows"
            disabled={!tree}
            onClick={() => setCollapsed(new Set(tree ? parentIds(tree.nodes) : []))}
          >
            Collapse all
          </button>
          <button type="button" className="mon-button" title="Expand all rows" disabled={!tree} onClick={() => setCollapsed(nothingCollapsed)}>
            Expand all
          </button>
        </div>
      </header>
      <div className="mon-filters">
        <div className="mon-switches">
          <label className="mon-check">
            <input type="checkbox" checked={filters.todayOnly} onChange={(event) => onToggle({ todayOnly: event.target.checked })} />
            Current day only
          </label>
          <label className="mon-check">
            <input type="checkbox" checked={filters.activeOnly} onChange={(event) => onToggle({ activeOnly: event.target.checked })} />
            Flow active only
          </label>
        </div>
        {allFilters ? (
          <>
            <Combo
              label="Company"
              options={tree?.companies}
              value={filters.companyId}
              onChange={(companyId) => onCombo({ companyId, plantId: null, actorId: null })}
            />
            <Combo label="Plant" options={tree?.plants} value={filters.plantId} onChange={(plantId) => onCombo({ plantId, actorId: null })} />
          </>
        ) : null}
        <Combo label="Actor" options={tree?.actors} value={filters.actorId} onChange={(actorId) => onCombo({ actorId })} />
        {po ? null : (
          <>
            <SearchField kind="masterInfo" label="Master info" value={search.masterInfo} onText={onSearchText} onSearch={onSearch} />
            <SearchField kind="docKey" label="Doc key" value={search.docKey} onText={onSearchText} onSearch={onSearch} />
          </>
        )}
        {searchError ? (
          <p className="mon-warning" role="alert">
            {searchError}
          </p>
        ) : null}
        <div className="mon-tools">
          {allFilters ? (
            <button type="button" className="mon-button" onClick={onReset}>
              Reset All Filter
            </button>
          ) : null}
          <button type="button" className="mon-button" title="Change view" aria-pressed={po} onClick={onChangeView}>
            {po ? "RX/TX view" : "PO view"}
          </button>
          <UnavailableButton label="Send document Code" />
          {po ? null : <UnavailableButton label="Management manual Delivery" />}
        </div>
      </div>
      <div className="mon-scroll mon-tree-list" aria-busy={state.status === "loading"}>
        {state.status === "error" ? (
          <p className="status status-error" role="alert">
            {state.message}
          </p>
        ) : tree === null ? (
          <p className="mon-empty">Caricamento in corso.</p>
        ) : tree.nodes.length === 0 ? (
          <p className="mon-empty">Nessun flusso con questi filtri.</p>
        ) : (
          <Branch nodes={tree.nodes} parentPath="" collapsed={collapsed} selectedId={selectedId} onToggle={toggle} onSelect={onSelect} />
        )}
      </div>
    </section>
  );
}

function parentIds(nodes: TreeNode[]): string[] {
  return nodes.flatMap((node) => (node.children.length > 0 ? [node.id, ...parentIds(node.children)] : []));
}

const Branch = memo(function Branch({
  nodes,
  parentPath,
  collapsed,
  selectedId,
  onToggle,
  onSelect,
}: {
  nodes: TreeNode[];
  parentPath: string;
  collapsed: ReadonlySet<string>;
  selectedId: string | null;
  onToggle: (id: string) => void;
  onSelect: (node: TreeNode, path: string) => void;
}) {
  return (
    <ul>
      {nodes.map((node) => {
        const path = parentPath ? `${parentPath} / ${node.text}` : node.text;
        const open = !collapsed.has(node.id);
        return (
          <li key={`${node.id}#${node.flowId ?? ""}`}>
            <div className={node.id === selectedId ? "mon-node is-selected" : "mon-node"}>
              {node.children.length > 0 ? (
                <button
                  type="button"
                  className="mon-twist"
                  aria-expanded={open}
                  aria-label={`${open ? "Riduci" : "Espandi"} ${node.text}`}
                  onClick={() => onToggle(node.id)}
                >
                  <svg viewBox="0 0 16 16" aria-hidden="true">
                    <path d="M6 4l4 4-4 4" />
                  </svg>
                </button>
              ) : (
                <span className="mon-twist" aria-hidden="true" />
              )}
              <button
                type="button"
                className={`mon-node-label mon-node-${node.type}`}
                aria-current={node.id === selectedId ? "true" : undefined}
                onClick={() => onSelect(node, path)}
              >
                {node.text}
              </button>
            </div>
            {open && node.children.length > 0 ? (
              <Branch
                nodes={node.children}
                parentPath={path}
                collapsed={collapsed}
                selectedId={selectedId}
                onToggle={onToggle}
                onSelect={onSelect}
              />
            ) : null}
          </li>
        );
      })}
    </ul>
  );
});

function Combo({
  label,
  options,
  value,
  onChange,
}: {
  label: string;
  options: Option[] | undefined;
  value: number | null;
  onChange: (value: number | null) => void;
}) {
  return (
    <label className="mon-field">
      <span>{label}</span>
      <select value={value ?? ""} disabled={!options} onChange={(event) => onChange(event.target.value ? Number(event.target.value) : null)}>
        <option value="">{options ? "" : "..."}</option>
        {options?.map((option) => (
          <option key={option.id} value={option.id}>
            {option.label}
          </option>
        ))}
      </select>
    </label>
  );
}

function SearchField({
  kind,
  label,
  value,
  onText,
  onSearch,
}: {
  kind: SearchKind;
  label: string;
  value: string;
  onText: (kind: SearchKind, value: string) => void;
  onSearch: (kind: SearchKind) => void;
}) {
  return (
    <form
      className="mon-field"
      onSubmit={(event) => {
        event.preventDefault();
        onSearch(kind);
      }}
    >
      <label htmlFor={`mon-${kind}`}>{label}</label>
      <input id={`mon-${kind}`} type="text" autoComplete="off" spellCheck={false} value={value} onChange={(event) => onText(kind, event.target.value)} />
      <button type="submit" className="mon-button" title={`Filter by ${label}`} aria-label={`Cerca per ${label}`}>
        <svg viewBox="0 0 16 16" aria-hidden="true">
          <path d="M3 8h9M8.5 4.5 12 8l-3.5 3.5" />
        </svg>
      </button>
    </form>
  );
}
