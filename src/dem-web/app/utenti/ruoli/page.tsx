import type { Metadata } from "next";
import { RulesScreen } from "@/components/utenti/rules-screen";

export const metadata: Metadata = { title: "Regole" };

export default function RulesPage() {
  return (
    <>
      <style>{`@container sheet (min-width: 58rem) {
  .association.association-pair {
    grid-template-columns: minmax(0, 1.25fr) minmax(14rem, 0.75fr);
  }
}
.association.association-pair .check-list li {
  align-items: center;
}
.association.association-pair .check-list label {
  min-width: 0;
  white-space: normal;
  overflow-wrap: break-word;
  line-height: 1.3;
}
.association.association-pair .check-list .check-detail {
  font-weight: 400;
}
.association.association-pair > div:first-child,
.association.association-pair > div:first-child .table-wrap {
  -ms-overflow-style: none;
  scrollbar-width: none;
}
.association.association-pair > div:first-child::-webkit-scrollbar,
.association.association-pair > div:first-child .table-wrap::-webkit-scrollbar {
  display: none;
}`}</style>
      <RulesScreen />
    </>
  );
}
