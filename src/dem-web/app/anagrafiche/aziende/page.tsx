import type { Metadata } from "next";
import { CodeDescriptionScreen } from "@/components/anagrafiche/code-description-screen";

export const metadata: Metadata = { title: "Aziende" };

export default function CompaniesPage() {
  return (
    <CodeDescriptionScreen
      title="Aziende"
      intro="Codice, descrizione e stato. Il codice non si modifica dopo la creazione."
      endpoint="/api/companies"
      createLabel="Nuova azienda"
      editLabel="Modifica azienda"
      emptyMessage="Nessuna azienda."
      maxCodeLength={50}
      maxDescriptionLength={50}
    />
  );
}
