import type { ReactNode } from "react";
import { SectionGate } from "@/components/shell/section-gate";
import { SectionNav } from "@/components/shell/section-nav";

export default function UtentiLayout({ children }: { children: ReactNode }) {
  return (
    <SectionGate section="users">
      <div className="workspace anagrafiche">
        <SectionNav />
        <div className="workspace-main">{children}</div>
      </div>
    </SectionGate>
  );
}
