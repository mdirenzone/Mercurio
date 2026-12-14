import type { ReactNode } from "react";
import { SectionNav } from "@/components/shell/section-nav";

export default function AnagraficheLayout({ children }: { children: ReactNode }) {
  return (
    <div className="workspace anagrafiche">
      <SectionNav />
      <div className="workspace-main">{children}</div>
    </div>
  );
}
