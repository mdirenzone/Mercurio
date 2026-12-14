import type { Metadata } from "next";
import { FlowsScreen } from "@/components/catalogo/flows-screen";

export const metadata: Metadata = { title: "Flussi" };

export default function FlowsPage() {
  return (
    <>
      <style>{`.flows-sheet .table-wrap {
  overflow-inline: auto;
}
.flows-sheet .table-wrap > table {
  inline-size: max-content;
  min-inline-size: 100%;
  max-inline-size: none;
  table-layout: auto;
}
.flows-sheet .table-wrap th,
.flows-sheet .table-wrap td {
  white-space: nowrap;
  overflow-wrap: normal;
}
.flows-sheet .table-wrap th,
.flows-sheet .table-wrap th .col-label {
  overflow: visible;
  text-overflow: clip;
}
.flows-sheet .table-wrap th:first-child,
.flows-sheet .table-wrap td:first-child {
  inline-size: 7.6rem;
  min-inline-size: 7.6rem;
}
.flows-sheet .table-wrap th.is-filtering .col-filter {
  min-inline-size: 8rem;
}`}</style>
      <FlowsScreen />
    </>
  );
}