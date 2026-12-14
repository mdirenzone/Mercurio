import type { Metadata } from "next";
import { CodeDescriptionScreen } from "@/components/anagrafiche/code-description-screen";

export const metadata: Metadata = { title: "Tipi documento" };

export default function DocumentTypesPage() {
  return (
    <CodeDescriptionScreen
      title="Tipi documento"
      intro="Codice, descrizione e stato. Il codice non si modifica dopo la creazione."
      endpoint="/api/document-types"
      createLabel="Nuovo tipo documento"
      editLabel="Modifica tipo documento"
      emptyMessage="Nessun tipo documento."
      maxCodeLength={50}
      maxDescriptionLength={255}
    />
  );
}
