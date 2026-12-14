import type { Metadata } from "next";
import { ExcelTemplatesScreen } from "@/components/catalogo/excel-templates-screen";

export const metadata: Metadata = { title: "Template Excel" };

export default function ExcelTemplatesPage() {
  return <ExcelTemplatesScreen />;
}
