import type { ReactNode } from "react";
import { CatalogNav } from "@/components/catalogo/catalog-nav";
import { SectionGate } from "@/components/shell/section-gate";
import "./catalog.css";

export default function CatalogLayout({ children }: { children: ReactNode }) {
  return (
    <SectionGate section="configuration">
      <div className="workspace anagrafiche">
        <CatalogNav />
        <div className="workspace-main">{children}</div>
      </div>
    </SectionGate>
  );
}
