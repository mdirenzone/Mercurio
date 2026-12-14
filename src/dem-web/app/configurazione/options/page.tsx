import type { Metadata } from "next";
import { OptionsScreen } from "@/components/catalogo/options-screen";

export const metadata: Metadata = { title: "Options" };

export default function OptionsPage() {
  return <OptionsScreen />;
}
