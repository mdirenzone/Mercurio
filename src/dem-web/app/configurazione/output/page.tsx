import type { Metadata } from "next";
import { OutputsScreen } from "@/components/catalogo/outputs-screen";

export const metadata: Metadata = { title: "Output" };

export default function OutputsPage() {
  return <OutputsScreen />;
}
