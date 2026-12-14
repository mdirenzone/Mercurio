import type { Metadata } from "next";
import { OperatorsScreen } from "@/components/utenti/operators-screen";

export const metadata: Metadata = { title: "Ruoli operatore" };

export default function OperatorsPage() {
  return <OperatorsScreen />;
}
