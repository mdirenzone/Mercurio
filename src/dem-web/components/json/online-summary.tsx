"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { RegistryStatus } from "@/components/anagrafiche/registry-table";
import { Card, Notes } from "@/components/json/shared";
import { apiGet } from "@/lib/api";
import type { CatalogLookups, SchemaDetail } from "@/lib/catalog-types";
import { columnsOf, encodingNames, matchesMask, newLineNames, quotingNames, rulesFromSchema, schemaDifferences, separatorNames, typeNames } from "@/lib/json-profile";
import type { CsvFormat, FieldRule, FlowUse, InboundProfile, OutboundProfile, ProfileContent, ProfileDetail } from "@/lib/json-types";
import { scheduleAbortable } from "@/lib/use-resource";

type Loaded = { detail: ProfileDetail; content: ProfileContent<InboundProfile | OutboundProfile>; flows: FlowUse[]; schema: SchemaDetail | null; lookups: CatalogLookups };

function formatRows(csv: CsvFormat): [string, string][] {
  return [
    ["Formato", "CSV"],
    ["Separatore", separatorNames[csv.separator] ?? csv.separator],
    ["Intestazione", csv.header ? "Sì, prima riga con i nomi delle colonne" : "No"],
    ["Terminatore CSV", csv.trailingSeparator ? "Sì, separatore anche a fine riga" : "No"],
    ["Separatore decimali", csv.decimalSeparator === "," ? "Virgola" : "Punto"],
    ["Separatore migliaia", "Nessuno"],
    ["Data", csv.dateFormat],
    ["Virgolette", quotingNames[csv.quoting]],
    ["Codifica", encodingNames[csv.encoding]],
    ["A capo", newLineNames[csv.newLine]],
  ];
}

/** Mercurio non scrive nel catalogo della console online: qui c'è tutto ciò che va riportato a mano. */
export function OnlineSummary({ id }: { id: number }) {
  const [loaded, setLoaded] = useState<Loaded | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);

  useEffect(
    () =>
      scheduleAbortable((signal) => {
        void (async () => {
          const detail = await apiGet<ProfileDetail>(`/api/json-profiles/${id}`, signal);
          const version = detail.versions.find((item) => item.state === "A") ?? detail.versions[0];
          const [content, flows, schema, lookups] = await Promise.all([
            apiGet<Loaded["content"]>(`/api/json-profiles/${id}/versions/${version.number}`, signal),
            apiGet<FlowUse[]>(`/api/json-profiles/${id}/flows`, signal),
            detail.schemaId === null ? null : apiGet<SchemaDetail>(`/api/schemas/${detail.schemaId}`, signal).catch(() => null),
            apiGet<CatalogLookups>("/api/schemas/lookups", signal),
          ]);
          if (!signal.aborted) setLoaded({ detail, content, flows, schema, lookups });
        })().catch((caught: unknown) => {
          if (!signal.aborted) setError(caught instanceof Error ? caught.message : "Errore imprevisto.");
        });
      }),
    [id],
  );

  if (error) return <section className="sheet json-sheet"><RegistryStatus status="error" message={error} /></section>;
  if (!loaded) return <section className="sheet json-sheet"><RegistryStatus status="loading" /></section>;

  const { detail, content, flows, schema, lookups } = loaded;
  const inbound = detail.direction === 1;
  const { csv } = content.profile;
  const schemaRules = schema ? rulesFromSchema(schema, lookups) : null;
  const rules: FieldRule[] = inbound
    ? (content.profile as InboundProfile).fields
    : ((content.profile as OutboundProfile).columns ?? schemaRules?.rules.map((rule) => rule.name) ?? columnsOf((content.profile as OutboundProfile).root)).map((name) => schemaRules?.rules.find((rule) => rule.name === name) ?? { name });
  // Senza le colonne del CSV né uno schema si conoscono solo quelle lette, nell'ordine del messaggio.
  const partial = !inbound && !schemaRules && !(content.profile as OutboundProfile).columns;
  const fileName = inbound ? (content.profile as InboundProfile).fileName : null;
  const mask = fileName?.replace("[key]", "*") ?? null;
  const differences = schemaRules && inbound ? schemaDifferences(rules, csv, schemaRules) : [];
  const warnings = [
    ...(content.version.state === "A" ? [] : ["Il profilo non ha ancora una versione attiva: i valori possono cambiare."]),
    ...(schemaRules && !schemaRules.linkable ? ["Lo schema collegato non è in formato CSV."] : []),
    ...(schemaRules?.linkable ? schemaRules.notes : []),
    ...differences,
    ...flows.filter((flow) => flow.append).map((flow) => `Il flusso ${flow.flowId} accoda i file con lo stesso nome ("Append"): due documenti finirebbero mescolati.`),
    ...flows.filter((flow) => fileName && flow.fileMask && !matchesMask(fileName, flow.fileMask)).map((flow) => `Il flusso ${flow.flowId} cerca i file ${flow.fileMask}, ma il profilo li chiama ${mask}: non verrebbero presi.`),
  ];
  const table = [["Pos.", "Colonna", "Tipo", "Obbligatorio", "Lunghezza", "Decimali", "Formato data"], ...rules.map((rule, index) => [String(index + 1), rule.name, rule.type ? typeNames[rule.type] : "", rule.type ? (rule.required ? "Sì" : "No") : "", rule.maxLength ? String(rule.maxLength) : "", rule.type === "number" ? (rule.decimals != null ? String(rule.decimals) : "come nel file") : "", rule.type === "date" ? (rule.outputDateFormat ?? csv.dateFormat) : ""])];

  return (
    <section className="sheet json-sheet json-summary">
      <header className="sheet-head">
        <div>
          <h1>Da riportare nella console online</h1>
          <p>
            Profilo {detail.id}, «{detail.name}», versione {content.version.number}. I servizi DEM leggono la configurazione della console online: finché non è uguale a questa, il file non viene elaborato correttamente.
          </p>
        </div>
        <div className="excel-toolbar json-noprint">
          <Link className="button button-quiet" href={`/configurazione/json/profilo?id=${detail.id}`}>
            Apri il profilo
          </Link>
          <button type="button" className="button" onClick={() => window.print()}>
            Stampa
          </button>
        </div>
      </header>
      <div className="json-body">
        <Notes title="Da controllare" items={warnings} />
        <Card kicker="1" title="Flusso" hint={inbound ? "Il convertitore scrive qui il CSV, e RX_GATEWAY lo preleva." : "TX_SENDER deposita qui il CSV, e il convertitore lo trasforma e lo invia."}>
          <table className="mapping-table json-pairs">
            <tbody>
              <tr>
                <th scope="row">Direzione</th>
                <td>{inbound ? "RX, ricezione" : "TX, trasmissione"}</td>
              </tr>
              <tr>
                <th scope="row">Cartella</th>
                <td>Una cartella di rete interna, solo per questo flusso: ____________________</td>
              </tr>
              <tr>
                <th scope="row">Nome dei file</th>
                <td>{inbound ? (mask ?? "Non ancora indicato nel profilo") : "Con una chiave diversa per ogni documento, per esempio distinta_[key].csv"}</td>
              </tr>
              <tr>
                <th scope="row">Accodamento</th>
                <td>Non &quot;Append&quot;: ogni documento deve restare in un file suo</td>
              </tr>
            </tbody>
          </table>
          {flows.length > 0 ? (
            <>
              <p className="mapping-hint">In Mercurio lo schema è usato da questi flussi. Gli id della console online possono essere diversi: valgono cartella e nome del file.</p>
              <table className="mapping-table">
                <thead>
                  <tr>
                    <th>Flusso</th>
                    <th>Cartella attuale</th>
                    <th>File</th>
                    <th>Stato</th>
                  </tr>
                </thead>
                <tbody>
                  {flows.map((flow, index) => (
                    <tr key={index}>
                      <td>
                        {flow.flowId} {flow.flow}
                      </td>
                      <td>{flow.folder}</td>
                      <td>{flow.fileMask}</td>
                      <td>{flow.active ? "Attivo" : "Non attivo"}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
              <p className="mapping-hint">Se oggi la cartella è quella del cliente, va cambiata: il convertitore e i servizi si contenderebbero gli stessi file.</p>
            </>
          ) : null}
        </Card>
        <Card kicker="2" title="Schema">
          <table className="mapping-table json-pairs">
            <tbody>
              {schema ? (
                <tr>
                  <th scope="row">Schema in Mercurio</th>
                  <td>
                    {schema.id} {schema.description}
                  </td>
                </tr>
              ) : null}
              {formatRows(csv).map(([label, value]) => (
                <tr key={label}>
                  <th scope="row">{label}</th>
                  <td>{value}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
        <Card
          kicker="3"
          title={partial ? `Colonne lette dal profilo (${rules.length})` : `Colonne, in quest'ordine (${rules.length})`}
          actions={
            <button
              type="button"
              className="button button-quiet json-noprint"
              onClick={() => {
                void navigator.clipboard.writeText(table.map((row) => row.join("\t")).join("\r\n")).then(() => setCopied(true));
              }}
            >
              {copied ? "Copiate" : "Copia per Excel"}
            </button>
          }
        >
          <table className="mapping-table">
            <thead>
              <tr>
                {table[0].map((label) => (
                  <th key={label}>{label}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {table.slice(1).map((row) => (
                <tr key={row[0]}>
                  {row.map((cell, index) => (
                    <td key={index}>{cell}</td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
          {partial ? <p className="mapping-hint">L&apos;ordine non è quello del CSV, che può avere anche altre colonne: carica un CSV di esempio nel profilo per averlo qui.</p> : null}
          {!inbound && !schemaRules ? <p className="mapping-hint">Tipi e lunghezze si vedono solo se il profilo è collegato a uno schema.</p> : null}
        </Card>
        <Card kicker="4" title="Prova prima dell'attivazione">
          <ol className="json-checklist">
            {inbound ? (
              <>
                <li>Nell&apos;ultimo passo del profilo, scarica il CSV campione.</li>
                <li>Copialo nella cartella del flusso e attendi l&apos;elaborazione.</li>
                <li>Controlla che i valori arrivati siano gli stessi, soprattutto date, decimali e lettere accentate.</li>
              </>
            ) : (
              <>
                <li>Fai produrre un documento al flusso e prendi il CSV dalla cartella.</li>
                <li>Caricalo nel primo passo del profilo, al posto di quello scritto a mano.</li>
                <li>Controlla che il messaggio ottenuto sia corretto.</li>
              </>
            )}
            <li>Ripeti la prova dopo ogni modifica allo schema online.</li>
          </ol>
        </Card>
      </div>
    </section>
  );
}
