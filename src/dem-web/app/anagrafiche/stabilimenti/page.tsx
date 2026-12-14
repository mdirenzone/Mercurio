import type { Metadata } from "next";
import { PlantsScreen } from "@/components/anagrafiche/plants-screen";

export const metadata: Metadata = { title: "Stabilimenti" };

export default function PlantsPage() {
  return <PlantsScreen />;
}
