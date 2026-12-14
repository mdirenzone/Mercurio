import type { Metadata } from "next";
import { ActorsScreen } from "@/components/anagrafiche/actors-screen";

export const metadata: Metadata = { title: "Attori" };

export default function ActorsPage() {
  return <ActorsScreen />;
}
