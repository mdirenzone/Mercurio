import type { ReactNode } from "react";
import { CatalogNav } from "@/components/catalogo/catalog-nav";
import "./catalog.css";

export default function CatalogLayout({ children }: { children: ReactNode }) {
  return (
    <div className="workspace anagrafiche">
      <CatalogNav />
      <div className="workspace-main">{children}</div>
    </div>
  );
}
