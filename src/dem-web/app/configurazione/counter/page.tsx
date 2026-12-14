import type { Metadata } from "next";
import { CountersScreen } from "@/components/catalogo/counters-screen";

export const metadata: Metadata = { title: "Counter" };

export default function CounterPage() {
  return <CountersScreen />;
}
