"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError, apiGet, apiSend, resourcePath } from "@/lib/api";
import type { Company, Mailbox, MailboxInput, PlantConnectionProbe, PlantDetail, PlantListItem } from "@/lib/types";
import { scheduleAbortable, useResource } from "@/lib/use-resource";
import { CheckField, matchesQuery, SearchField, selectableCompanies, SelectField, TextField, useUserInvalid } from "@/components/anagrafiche/fields";
import { ActiveBadge, PresenceMark, RegistryStatus, RegistryTable, RowAction } from "@/components/anagrafiche/registry-table";
import { WarningDialog } from "@/components/anagrafiche/warning-dialog";

type Mode = { kind: "closed" } | { kind: "create" } | { kind: "edit"; code: string };

function readMail(data: FormData, prefix: "inbound" | "outbound"): MailboxInput {
  const portRaw = String(data.get(`${prefix}Port`) ?? "");
  return {
    address: String(data.get(`${prefix}Address`) ?? ""),
    server: String(data.get(`${prefix}Server`) ?? ""),
    port: portRaw === "" ? null : Number(portRaw),
    user: String(data.get(`${prefix}User`) ?? ""),
    password: String(data.get(`${prefix}Password`) ?? ""),
  };
}

function MailFields({
  prefix,
  legend,
  mail,
  passwordSet,
  passwordMaxLength,
  errors,
}: {
  prefix: "inbound" | "outbound";
  legend: string;
  mail: Mailbox | null;
  passwordSet: boolean;
  passwordMaxLength: number;
  errors: Record<string, string[]>;
}) {
  const portError = errors[`${prefix}Mail.port`]?.[0];
  return (
    <fieldset>
      <legend>{legend}</legend>
      <div className="field-grid">
        <TextField id={`${prefix}-address`} name={`${prefix}Address`} label="Indirizzo" maxLength={100} defaultValue={mail?.address ?? ""} inputMode="email" autoComplete="off" />
        <TextField id={`${prefix}-server`} name={`${prefix}Server`} label="Server" maxLength={100} defaultValue={mail?.server ?? ""} autoComplete="off" />
        <TextField
          id={`${prefix}-port`}
          name={`${prefix}Port`}
          label="Porta"
          type="number"
          inputMode="numeric"
          min={1}
          max={65535}
          defaultValue={mail?.port?.toString() ?? ""}
          error={portError}
        />
        <TextField id={`${prefix}-user`} name={`${prefix}User`} label="Utente" maxLength={25} defaultValue={mail?.user ?? ""} autoComplete="off" />
        <TextField
          id={`${prefix}-password`}
          name={`${prefix}Password`}
          label="Password"
          type="password"
          maxLength={passwordMaxLength}
          autoComplete="new-password"
          hint={passwordSet ? "Una password è già salvata. Lasciala vuota per non sovrascriverla." : "Lascia vuota se non va impostata."}
        />
      </div>
    </fieldset>
  );
}

export function PlantsScreen() {
  const plants = useResource<PlantListItem[]>("/api/plants");
  const companies = useResource<Company[]>("/api/companies");
  const [mode, setMode] = useState<Mode>({ kind: "closed" });
  const [detail, setDetail] = useState<PlantDetail | null>(null);
  const [detailError, setDetailError] = useState<string | null>(null);
  const [serverError, setServerError] = useState<string | null>(null);
  const [warning, setWarning] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const [pending, setPending] = useState(false);
  const [query, setQuery] = useState("");
  const [probing, setProbing] = useState<string | null>(null);
  const [probe, setProbe] = useState<{ code: string; ok: boolean; message: string } | null>(null);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const formRef = useRef<HTMLFormElement>(null);
  const formKey = mode.kind === "edit" ? `${mode.code}-${detail ? "ready" : "wait"}` : mode.kind;
  useUserInvalid(formRef, formKey);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) {
      return;
    }
    if (mode.kind === "closed") {
      if (dialog.open) {
        dialog.close();
      }
      return;
    }
    if (!dialog.open) {
      dialog.showModal();
    }
  }, [mode]);

  useEffect(() => {
    if (mode.kind !== "edit") {
      return;
    }
    return scheduleAbortable((signal) => {
      apiGet<PlantDetail>(resourcePath("/api/plants", mode.code), signal)
        .then((plant) => {
          if (!signal.aborted) {
            setDetail(plant);
          }
        })
        .catch((error: unknown) => {
          if (signal.aborted) {
            return;
          }
          setDetailError(error instanceof Error ? error.message : "Dettaglio non disponibile.");
        });
    });
  }, [mode]);

  const companyOptions = selectableCompanies(
    companies.state.status === "ready" ? companies.state.items : [],
    detail?.companyCode ?? "",
  );
  const plantOptions = plants.state.status === "ready" ? plants.state.items : [];
  const visible = plants.state.status === "ready"
    ? plants.state.items.filter((plant) =>
        matchesQuery(query, [plant.companyCode, plant.code, plant.masterPlantCode, plant.description]),
      )
    : [];
  const editing = mode.kind === "edit";
  const readyToEdit = mode.kind === "create" || (editing && detail !== null);

  function openCreate() {
    setDetail(null);
    setDetailError(null);
    setServerError(null);
    setFieldErrors({});
    setMode({ kind: "create" });
  }

  function openEdit(code: string) {
    setDetail(null);
    setDetailError(null);
    setServerError(null);
    setFieldErrors({});
    setMode({ kind: "edit", code });
  }

  async function testConnection(code: string) {
    setProbing(code);
    setProbe(null);
    try {
      const result = await apiSend<PlantConnectionProbe>(`${resourcePath("/api/plants", code)}/connection-test`, {
        method: "POST",
      });
      setProbe({ code, ok: result.reachable, message: result.message });
    } catch (error) {
      setProbe({
        code,
        ok: false,
        message: error instanceof ApiError ? error.message : "Connessione non riuscita.",
      });
    } finally {
      setProbing(null);
    }
  }

  async function save(active: boolean) {
    const form = formRef.current;
    if (!form || mode.kind === "closed" || !readyToEdit) {
      return;
    }
    if (!form.checkValidity()) {
      form.reportValidity();
      return;
    }

    const data = new FormData(form);
    const body = {
      companyCode: String(data.get("companyCode") ?? ""),
      masterPlantCode: String(data.get("masterPlantCode") ?? ""),
      description: String(data.get("description") ?? ""),
      active,
      inboundMail: readMail(data, "inbound"),
      outboundMail: readMail(data, "outbound"),
      connectionParameters: String(data.get("connectionParameters") ?? ""),
      localQueuePath: String(data.get("localQueuePath") ?? ""),
    };

    setPending(true);
    setServerError(null);
    setFieldErrors({});
    setWarning(null);
    try {
      if (mode.kind === "create") {
        await apiSend("/api/plants", {
          method: "POST",
          body: JSON.stringify({ ...body, code: String(data.get("code") ?? "") }),
        });
      } else {
        await apiSend(resourcePath("/api/plants", mode.code), {
          method: "PUT",
          body: JSON.stringify(body),
        });
      }
      dialogRef.current?.close();
      plants.reload();
    } catch (error) {
      if (error instanceof ApiError && error.constraint) {
        setWarning(error.message);
      } else if (error instanceof ApiError) {
        setServerError(error.message);
        setFieldErrors(error.fieldErrors);
      } else {
        setServerError("L'operazione non è riuscita.");
      }
    } finally {
      setPending(false);
    }
  }

  const currentCode = mode.kind === "edit" ? mode.code : "";

  return (
    <section className="sheet plants-sheet" aria-busy={plants.state.status === "loading"}>
      <header className="sheet-head">
        <div>
          <h1>Stabilimenti</h1>
          <p>Password e stringa di connessione non compaiono in elenco e non tornano in modifica. Se le lasci vuote, restano quelle già salvate.</p>
        </div>
        <button type="button" className="button" onClick={openCreate}>
          Nuovo stabilimento
        </button>
      </header>

      {companies.state.status === "error" ? <RegistryStatus status="error" message={companies.state.message} /> : null}
      {plants.state.status === "loading" ? <RegistryStatus status="loading" /> : null}
      {plants.state.status === "error" ? <RegistryStatus status="error" message={plants.state.message} /> : null}
      {plants.state.status === "ready" && plants.state.items.length === 0 ? (
        <RegistryStatus status="empty" message="Nessuno stabilimento." />
      ) : null}

      {plants.state.status === "ready" && plants.state.items.length > 0 ? (
        <SearchField id="plants-search" label="Cerca" value={query} onChange={setQuery} />
      ) : null}
      {probe ? (
        <p className={probe.ok ? "status" : "status status-error"} role="status">
          {probe.code}: {probe.message}
        </p>
      ) : null}
      {plants.state.status === "ready" && plants.state.items.length > 0 && visible.length === 0 ? (
        <RegistryStatus status="empty" message="Nessun risultato." />
      ) : null}

      {visible.length > 0 ? (
        <RegistryTable
          caption="Stabilimenti"
          rows={visible}
          rowKey={(plant) => plant.code}
          actionsText={() => "Modifica Prova connessione"}
          actions={(plant) => (
            <>
              <RowAction label="Modifica" icon="edit" onClick={() => openEdit(plant.code)} />
              <RowAction label="Prova connessione" icon="connect" disabled={probing === plant.code} onClick={() => void testConnection(plant.code)} />
            </>
          )}
          columns={[
            { id: "company", label: "Azienda", mono: true, filterText: (plant) => plant.companyCode, cell: (plant) => plant.companyCode },
            { id: "code", label: "Codice", mono: true, filterText: (plant) => plant.code, cell: (plant) => plant.code },
            {
              id: "master",
              label: "Master",
              mono: true,
              filterText: (plant) => plant.masterPlantCode ?? "—",
              cell: (plant) => plant.masterPlantCode ?? "—",
            },
            { id: "description", label: "Descrizione", filterText: (plant) => plant.description, cell: (plant) => plant.description },
            {
              id: "status",
              label: "Stato",
              filterText: (plant) => (plant.active ? "Attivo" : "Non attivo"),
              cell: (plant) => <ActiveBadge active={plant.active} />,
            },
            {
              id: "connection",
              label: "Connessione",
              mark: true,
              filterText: (plant) => (plant.hasConnection ? "true" : "false"),
              cell: (plant) => <PresenceMark value={plant.hasConnection} />,
            },
            {
              id: "queue",
              label: "Path Coda XML",
              filterText: (plant) => plant.localQueuePath ?? "",
              cell: (plant) => plant.localQueuePath ?? "",
            },
          ]}
        />
      ) : null}

      <dialog ref={dialogRef} className="record-dialog record-dialog-wide" aria-labelledby="scheda-plant" onClose={() => setMode({ kind: "closed" })}>
        {mode.kind === "closed" ? null : (
          <form
            key={formKey}
            ref={formRef}
            onSubmit={(event) => {
              event.preventDefault();
              const data = new FormData(event.currentTarget);
              void save(data.get("active") === "on");
            }}
          >
            <header className="dialog-head">
              <h2 id="scheda-plant">{editing ? "Modifica stabilimento" : "Nuovo stabilimento"}</h2>
            </header>
            {detailError ? (
              <p className="status status-error" role="alert">
                {detailError}
              </p>
            ) : null}
            {serverError ? (
              <p className="status status-error" role="alert">
                {serverError}
              </p>
            ) : null}
            {editing && !detail && !detailError ? <RegistryStatus status="loading" /> : null}
            {readyToEdit ? (
              <>
                <div className="field-grid">
                  <SelectField
                    id="companyCode"
                    name="companyCode"
                    label="Azienda"
                    defaultValue={detail?.companyCode ?? ""}
                    error={fieldErrors.companyCode?.[0]}
                  >
                    <option value="">Nessuna</option>
                    {companyOptions.map((company) => (
                      <option key={company.code} value={company.code}>
                        {company.code} · {company.description}
                      </option>
                    ))}
                  </SelectField>
                  <TextField
                    id="code"
                    name="code"
                    label="Codice"
                    required
                    readOnly={editing}
                    maxLength={50}
                    defaultValue={detail?.code ?? ""}
                    error={fieldErrors.code?.[0]}
                  />
                  <SelectField
                    id="masterPlantCode"
                    name="masterPlantCode"
                    label="Stabilimento master"
                    defaultValue={detail?.masterPlantCode ?? ""}
                    error={fieldErrors.masterPlantCode?.[0]}
                  >
                    <option value="">Nessuno</option>
                    {detail?.masterPlantCode &&
                    !plantOptions.some((plant) => plant.code === detail.masterPlantCode) ? (
                      <option value={detail.masterPlantCode}>{detail.masterPlantCode}</option>
                    ) : null}
                    {plantOptions
                      .map((plant) => (
                        <option key={plant.code} value={plant.code}>
                          {plant.code} · {plant.description}
                        </option>
                      ))}
                  </SelectField>
                  <TextField
                    id="description"
                    name="description"
                    label="Descrizione"
                    required
                    maxLength={255}
                    defaultValue={detail?.description ?? ""}
                    error={fieldErrors.description?.[0]}
                  />
                </div>
                <CheckField id="active" name="active" label="Attivo" defaultChecked={detail?.active ?? false} />
                <MailFields prefix="inbound" legend="Posta in ricezione" mail={detail?.inboundMail ?? null} passwordSet={detail?.hasInboundPassword ?? false} passwordMaxLength={15} errors={fieldErrors} />
                <MailFields prefix="outbound" legend="Posta in invio" mail={detail?.outboundMail ?? null} passwordSet={detail?.hasOutboundPassword ?? false} passwordMaxLength={100} errors={fieldErrors} />
                <div className="field">
                  <label htmlFor="connectionParameters">Parametri di connessione</label>
                  <p id="connection-hint" className="field-hint">
                    {detail?.hasConnection
                      ? "Una stringa è già salvata e non viene riletta. Lasciala vuota per non sovrascriverla."
                      : "Lascia vuoto se non va impostata. Il valore non torna in elenco."}
                  </p>
                  <textarea id="connectionParameters" name="connectionParameters" rows={3} maxLength={500} autoComplete="off" aria-describedby="connection-hint" />
                </div>
                <TextField
                  id="localQueuePath"
                  name="localQueuePath"
                  label="Percorso coda locale"
                  maxLength={500}
                  defaultValue={detail?.localQueuePath ?? ""}
                  hint="In elenco si vede solo se il percorso è presente."
                  autoComplete="off"
                />
                <div className="dialog-actions">
                  <button type="submit" className="button" disabled={pending}>
                    Salva
                  </button>
                  {editing ? (
                    <button
                      type="button"
                      className="button button-quiet"
                      disabled={probing === currentCode}
                      onClick={() => void testConnection(currentCode)}
                    >
                      Prova connessione
                    </button>
                  ) : null}
                  {detail?.active ? (
                    <button type="button" className="button button-quiet" disabled={pending} onClick={() => void save(false)}>
                      Disattiva
                    </button>
                  ) : null}
                  <button type="button" className="button button-quiet" onClick={() => dialogRef.current?.close()}>
                    Annulla
                  </button>
                </div>
              </>
            ) : null}
          </form>
        )}
      </dialog>
      <WarningDialog message={warning} onClose={() => setWarning(null)} />
    </section>
  );
}
