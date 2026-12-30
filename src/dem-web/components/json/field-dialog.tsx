"use client";

import { useState } from "react";
import { Dialog, Notes } from "@/components/json/shared";
import { describeSource, findCandidate, sourceKey, typeNames, withSource } from "@/lib/json-profile";
import type { FieldRule, FieldType, RowLevel, SourceCandidate } from "@/lib/json-types";

const SHOWN = 60;

/** Da dove arriva un campo. Si cerca per valore o per nome: l'operatore non scrive percorsi. */
export function FieldDialog({
  rule,
  suggested,
  candidates,
  rows,
  locked,
  mustHave,
  onSave,
  onRemove,
  onClose,
}: {
  rule: FieldRule;
  suggested: SourceCandidate[];
  candidates: SourceCandidate[];
  rows: RowLevel[];
  /** Nome, tipo e vincoli arrivano dallo schema. */
  locked: boolean;
  /** Lo schema lo vuole obbligatorio: il profilo può essere più severo, non meno. */
  mustHave: boolean;
  onSave: (rule: FieldRule) => void;
  onRemove?: () => void;
  onClose: () => void;
}) {
  const [draft, setDraft] = useState(rule);
  const [query, setQuery] = useState("");
  const [origin, setOrigin] = useState<"file" | "fixed" | "empty">(rule.sources?.length || candidates.length > 0 ? (rule.sources?.length || rule.default == null ? "file" : "fixed") : rule.default != null ? "fixed" : "empty");
  const sources = draft.sources ?? [];
  const type = draft.type ?? "text";
  const main = findCandidate(sources[0], candidates);
  const used = new Set(sources.map(sourceKey));
  const needle = query.trim().toLocaleLowerCase();
  const order = new Set(suggested.map((candidate) => sourceKey(candidate.source)));
  const usable = [...suggested, ...candidates.filter((candidate) => !order.has(sourceKey(candidate.source)))].filter(
    (candidate) => !needle || candidate.samples.some((sample) => sample.toLocaleLowerCase().includes(needle)) || describeSource(candidate.source, rows).toLocaleLowerCase().includes(needle),
  );

  const problems: string[] = [];
  if (origin === "file" && sources.length === 0) problems.push("Scegli un dato dal file, oppure indica un valore fisso o lascia vuoto.");
  if (origin === "fixed" && !draft.default) problems.push("Scrivi il valore fisso.");
  if (origin === "file" && type === "date" && sources.length > 0 && !draft.inputDateFormats?.length) problems.push("Indica come sono scritte le date nel file.");
  if (origin === "file" && type === "number" && main && main.kind !== "number" && main.numbers.ambiguous && !draft.inputDecimalSeparator && !draft.valueMap) problems.push("Indica come sono scritti i numeri nel file.");
  if (origin === "empty" && draft.required) problems.push("Il campo è obbligatorio: non può restare vuoto.");
  if (!draft.name.trim()) problems.push("Il nome della colonna è obbligatorio.");

  function choose(candidate: SourceCandidate) {
    setDraft((current) => ({ ...withSource(current, candidate), sources: [candidate.source, ...(current.sources ?? []).slice(1).filter((item) => sourceKey(item) !== sourceKey(candidate.source))] }));
  }

  function changeType(next: FieldType) {
    const changed: FieldRule = { ...draft, type: next, inputDateFormats: null, inputDecimalSeparator: null, inputThousandSeparator: null, outputDateFormat: null, decimals: null };
    setDraft(main ? { ...withSource(changed, main), sources } : changed);
  }

  function save() {
    if (origin === "empty") onSave({ ...draft, sources: null, default: null, inputDateFormats: null, valueMap: null });
    else if (origin === "fixed") onSave({ ...draft, sources: null, inputDateFormats: null, valueMap: null });
    else onSave({ ...draft, default: draft.default || null });
  }

  return (
    <Dialog title={rule.name || "Nuova colonna"} wide onClose={onClose}>
      <div className="json-fields">
        <label>
          Colonna
          <input value={draft.name} disabled={locked} maxLength={50} onChange={(event) => setDraft({ ...draft, name: event.target.value })} />
        </label>
        <label>
          Tipo
          <select value={type} disabled={locked} onChange={(event) => changeType(event.target.value as FieldType)}>
            {Object.entries(typeNames).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
        <label>
          Lunghezza massima
          <input type="number" min={1} disabled={locked} value={draft.maxLength ?? ""} onChange={(event) => setDraft({ ...draft, maxLength: event.target.value ? Number(event.target.value) : null })} />
        </label>
        {type === "number" ? (
          <label>
            Decimali da scrivere
            <input type="number" min={0} max={28} placeholder="come nel file" value={draft.decimals ?? ""} onChange={(event) => setDraft({ ...draft, decimals: event.target.value ? Number(event.target.value) : null })} />
          </label>
        ) : null}
      </div>
      <div className="json-checks">
        <label>
          <input type="checkbox" disabled={mustHave} checked={draft.required ?? false} onChange={(event) => setDraft({ ...draft, required: event.target.checked })} />
          Obbligatorio
        </label>
        {locked ? <span className="mapping-hint">Nome, tipo e lunghezza arrivano dallo schema.</span> : null}
      </div>
      <div className="json-choice" role="radiogroup" aria-label="Origine del valore">
        {(
          [
            ["file", "Dal file"],
            ["fixed", "Valore fisso"],
            ["empty", "Lascia vuoto"],
          ] as const
        ).map(([value, label]) => (
          <label key={value}>
            <input type="radio" name="origin" checked={origin === value} onChange={() => setOrigin(value)} />
            {label}
          </label>
        ))}
      </div>

      {origin === "fixed" ? (
        <label>
          Valore scritto in ogni riga
          <input value={draft.default ?? ""} placeholder={type === "date" ? "aaaa-mm-gg" : type === "number" ? "con il punto per i decimali" : ""} onChange={(event) => setDraft({ ...draft, default: event.target.value })} />
        </label>
      ) : null}

      {origin === "file" ? (
        <>
          {sources.length > 0 ? (
            <ul className="json-sources">
              {sources.map((source, index) => {
                const candidate = findCandidate(source, candidates);
                return (
                  <li key={sourceKey(source)}>
                    <span>{index === 0 ? "Legge" : "Se manca, legge"}</span>
                    <strong>{describeSource(source, rows)}</strong>
                    <span className="json-sample">{candidate ? candidate.samples.slice(0, 3).join(" · ") : "non presente nei file caricati"}</span>
                    <button type="button" className="button button-quiet" onClick={() => setDraft({ ...draft, sources: sources.filter((_, item) => item !== index) })}>
                      Togli
                    </button>
                  </li>
                );
              })}
            </ul>
          ) : null}
          {candidates.length > 0 ? (
            <>
              <label>
                Cerca nel file, per valore o per nome
                <input type="search" value={query} placeholder="per esempio il numero scritto sul documento" onChange={(event) => setQuery(event.target.value)} />
              </label>
              <div className="json-pick" role="region" aria-label="Dati trovati nel file" tabIndex={0}>
                <table className="mapping-table">
                  <thead>
                    <tr>
                      <th>Valori trovati</th>
                      <th>Dove si trova</th>
                      <th>Presente</th>
                      <th></th>
                    </tr>
                  </thead>
                  <tbody>
                    {usable.slice(0, SHOWN).map((candidate) => {
                      const key = sourceKey(candidate.source);
                      return (
                        <tr key={key} className={used.has(key) ? "mapping-selected" : undefined}>
                          <td className="json-sample">{candidate.samples.slice(0, 3).join(" · ")}</td>
                          <td>
                            {describeSource(candidate.source, rows)}
                            {order.has(key) ? <em> consigliato</em> : null}
                          </td>
                          <td>{candidate.conflict ?? `${candidate.filled} su ${candidate.rows}`}</td>
                          <td className="json-pick-actions">
                            <button type="button" className="button button-quiet" disabled={Boolean(candidate.conflict)} onClick={() => choose(candidate)}>
                              Usa
                            </button>
                            {sources.length > 0 && !used.has(key) ? (
                              <button type="button" className="button button-quiet" disabled={Boolean(candidate.conflict)} onClick={() => setDraft({ ...draft, sources: [...sources, candidate.source] })}>
                                Riserva
                              </button>
                            ) : null}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
              {usable.length > SHOWN ? <p className="mapping-hint">Altri {usable.length - SHOWN} dati: restringi la ricerca.</p> : null}
              {usable.length === 0 ? <p className="mapping-hint">Nessun dato con questo valore o nome.</p> : null}
            </>
          ) : (
            <p className="mapping-hint">Carica un file di esempio per scegliere da dove leggere il dato.</p>
          )}

          {type === "date" && sources.length > 0 ? (
            <label>
              Come sono scritte le date nel file
              {main && main.dates.formats.length > 0 ? (
                <select value={draft.inputDateFormats?.[0] ?? ""} onChange={(event) => setDraft({ ...draft, inputDateFormats: event.target.value ? [event.target.value] : null })}>
                  <option value="">Scegli{main.dates.ambiguous ? ": gli esempi non bastano a capirlo" : ""}</option>
                  {[...new Set([...main.dates.formats, ...(draft.inputDateFormats ?? [])])].map((format) => (
                    <option key={format} value={format}>
                      {format}
                    </option>
                  ))}
                </select>
              ) : (
                <input value={(draft.inputDateFormats ?? []).join(", ")} placeholder="yyyy-MM-dd" onChange={(event) => setDraft({ ...draft, inputDateFormats: event.target.value.split(",").map((item) => item.trim()).filter(Boolean) })} />
              )}
            </label>
          ) : null}
          {type === "number" && main && main.kind !== "number" ? (
            <label>
              Come sono scritti i numeri nel file
              <select
                value={draft.inputDecimalSeparator ? `${draft.inputDecimalSeparator}${draft.inputThousandSeparator ?? ""}` : ""}
                onChange={(event) => setDraft({ ...draft, inputDecimalSeparator: event.target.value[0] ?? null, inputThousandSeparator: event.target.value[1] ?? null })}
              >
                <option value="">Scegli{main.numbers.ambiguous ? ": gli esempi non bastano a capirlo" : ""}</option>
                <option value=".">1234.56</option>
                <option value=",">1234,56</option>
                <option value=",.">1.234,56</option>
                <option value=".,">1,234.56</option>
              </select>
            </label>
          ) : null}
          <ValueMap rule={draft} samples={main?.samples ?? []} onChange={(valueMap) => setDraft({ ...draft, valueMap })} />
          <label>
            Se nel file il dato manca, scrivi
            <input value={draft.default ?? ""} placeholder={draft.required ? "niente: il documento viene fermato" : "niente: la colonna resta vuota"} onChange={(event) => setDraft({ ...draft, default: event.target.value || null })} />
          </label>
        </>
      ) : null}

      <Notes items={problems} />
      <div className="dialog-actions">
        <button type="button" className="button" disabled={problems.length > 0} onClick={save}>
          Conferma
        </button>
        {onRemove ? (
          <button type="button" className="button button-quiet" onClick={onRemove}>
            Elimina colonna
          </button>
        ) : null}
      </div>
    </Dialog>
  );
}

function ValueMap({ rule, samples, onChange }: { rule: FieldRule; samples: string[]; onChange: (map: Record<string, string> | null) => void }) {
  const [entries, setEntries] = useState<[string, string][]>(() => Object.entries(rule.valueMap ?? {}));
  const on = rule.valueMap != null;
  function update(next: [string, string][]) {
    setEntries(next);
    onChange(Object.fromEntries(next.filter(([key]) => key.trim()).map(([key, value]) => [key.trim(), value])));
  }
  return (
    <div className="json-map">
      <label className="json-inline">
        <input
          type="checkbox"
          checked={on}
          onChange={(event) => {
            if (!event.target.checked) {
              setEntries([]);
              onChange(null);
              return;
            }
            update(samples.slice(0, 15).map((sample) => [sample, ""]));
          }}
        />
        Traduci i valori, per esempio true in S
      </label>
      {on ? (
        <>
          {entries.map(([key, value], index) => (
            <div key={index} className="json-map-row">
              <input aria-label="Valore nel file" value={key} onChange={(event) => update(entries.map((entry, item) => (item === index ? [event.target.value, entry[1]] : entry)))} />
              <span aria-hidden="true">→</span>
              <input aria-label={`Valore da scrivere al posto di ${key}`} value={value} onChange={(event) => update(entries.map((entry, item) => (item === index ? [entry[0], event.target.value] : entry)))} />
              <button type="button" className="button button-quiet" onClick={() => update(entries.filter((_, item) => item !== index))}>
                Togli
              </button>
            </div>
          ))}
          <button type="button" className="button button-quiet" onClick={() => setEntries([...entries, ["", ""]])}>
            Aggiungi un valore
          </button>
          <p className="mapping-hint">Un valore non elencato qui ferma il documento.</p>
        </>
      ) : null}
    </div>
  );
}
