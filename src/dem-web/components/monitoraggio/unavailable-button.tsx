import { unavailableAction } from "@/lib/monitoring";

/** Azione che scrive: visibile come online, ma spenta. Il motivo è nel testo in testa alla pagina. */
export function UnavailableButton({ label, compact = false }: { label: string; compact?: boolean }) {
  return (
    <button
      type="button"
      className={compact ? "row-action" : "mon-button"}
      disabled
      title={`${label}. ${unavailableAction}`}
      aria-label={compact ? label : undefined}
      aria-describedby="mon-readonly"
    >
      {compact ? (
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path d="M20 11a8 8 0 1 0-2.3 6.3" />
          <path d="M20 4v7h-7" />
        </svg>
      ) : (
        label
      )}
    </button>
  );
}
