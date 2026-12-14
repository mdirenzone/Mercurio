import type { Metadata } from "next";
import { SchemasScreen } from "@/components/catalogo/schemas-screen";

export const metadata: Metadata = { title: "Schemi" };

export default function SchemasPage() {
  return <SchemasScreen />;
}
