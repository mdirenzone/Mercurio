import type { Metadata } from "next";
import { ConfigurationsScreen } from "@/components/catalogo/configurations-screen";

export const metadata: Metadata = { title: "Configuration" };

export default function ConfigurationPage() {
  return <ConfigurationsScreen />;
}
