"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { InboundWizard } from "@/components/json/inbound-wizard";
import { OutboundWizard } from "@/components/json/outbound-wizard";
import { RegistryStatus } from "@/components/anagrafiche/registry-table";
import { apiGet } from "@/lib/api";
import type { CatalogLookups, SchemaDetail } from "@/lib/catalog-types";
import type { InboundProfile, OutboundProfile, ProfileContent, ProfileDetail } from "@/lib/json-types";
import { scheduleAbortable } from "@/lib/use-resource";

type Loaded = { lookups: CatalogLookups; detail: ProfileDetail | null; content: ProfileContent<InboundProfile | OutboundProfile> | null; schema: SchemaDetail | null };

/** Carica tutto prima di aprire la procedura, così lo stato iniziale è già completo. */
export function ProfileLoader({ id, schemaId, direction }: { id: number | null; schemaId: number | null; direction: 1 | 2 | null }) {
  const [loaded, setLoaded] = useState<Loaded | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(
    () =>
      scheduleAbortable((signal) => {
        void (async () => {
          const [lookups, detail] = await Promise.all([apiGet<CatalogLookups>("/api/schemas/lookups", signal), id === null ? null : apiGet<ProfileDetail>(`/api/json-profiles/${id}`, signal)]);
          // Si riprende la bozza, se c'è; altrimenti le modifiche partono dalla versione attiva.
          const version = detail?.versions.find((item) => item.state === "B") ?? detail?.versions.find((item) => item.state === "A");
          const wanted = detail?.schemaId ?? schemaId;
          const [content, schema] = await Promise.all([
            detail && version ? apiGet<ProfileContent<InboundProfile | OutboundProfile>>(`/api/json-profiles/${detail.id}/versions/${version.number}`, signal) : null,
            // Lo schema può essere stato eliminato: il profilo si apre lo stesso.
            wanted === null || wanted === undefined ? null : apiGet<SchemaDetail>(`/api/schemas/${wanted}`, signal).catch(() => null),
          ]);
          if (!signal.aborted) setLoaded({ lookups, detail, content, schema });
        })().catch((caught: unknown) => {
          if (!signal.aborted) setError(caught instanceof Error ? caught.message : "Errore imprevisto.");
        });
      }),
    [id, schemaId],
  );

  if (error) return <section className="sheet json-sheet"><RegistryStatus status="error" message={error} /></section>;
  if (!loaded) return <section className="sheet json-sheet"><RegistryStatus status="loading" /></section>;
  const wanted = loaded.detail?.direction ?? direction;
  if (wanted === null) return <Direction schemaId={schemaId} schema={loaded.schema?.description ?? null} />;
  return wanted === 1 ? (
    <InboundWizard detail={loaded.detail} content={loaded.content as ProfileContent<InboundProfile> | null} initialSchema={loaded.schema} lookups={loaded.lookups} />
  ) : (
    <OutboundWizard detail={loaded.detail} content={loaded.content as ProfileContent<OutboundProfile> | null} initialSchema={loaded.schema} lookups={loaded.lookups} />
  );
}

function Direction({ schemaId, schema }: { schemaId: number | null; schema: string | null }) {
  const link = (direction: number) => `/configurazione/json/profilo?direzione=${direction}${schemaId === null ? "" : `&schema=${schemaId}`}`;
  return (
    <section className="sheet json-sheet">
      <header className="sheet-head">
        <div>
          <h1>Nuovo profilo JSON</h1>
          <p>{schema ? `Per lo schema «${schema}». ` : ""}Il cliente scambia file JSON: quale documento vuoi configurare?</p>
        </div>
      </header>
      <div className="json-direction">
        <Link href={link(1)}>
          <strong>Documento ricevuto</strong>
          <span>Il cliente manda un JSON, per esempio una bolla. Mercurio lo trasforma nel CSV letto dai servizi DEM.</span>
        </Link>
        <Link href={link(2)}>
          <strong>Documento inviato</strong>
          <span>I servizi DEM producono un CSV, per esempio una conta. Mercurio lo trasforma nel JSON che il cliente si aspetta.</span>
        </Link>
      </div>
    </section>
  );
}
