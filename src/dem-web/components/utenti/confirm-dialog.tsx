"use client";

import { useEffect, useRef } from "react";

export function ConfirmDialog({
  title,
  message,
  confirmLabel,
  pending,
  onConfirm,
  onClose,
}: {
  title: string;
  message: string | null;
  confirmLabel: string;
  pending?: boolean;
  onConfirm: () => void;
  onClose: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) {
      return;
    }
    if (message) {
      if (!dialog.open) {
        dialog.showModal();
      }
      return;
    }
    if (dialog.open) {
      dialog.close();
    }
  }, [message]);

  return (
    <dialog ref={ref} className="record-dialog warning-dialog" aria-labelledby="conferma-titolo" onClose={onClose}>
      <header className="dialog-head">
        <h2 id="conferma-titolo">{title}</h2>
      </header>
      <p>{message}</p>
      <div className="dialog-actions">
        <button type="button" className="button button-quiet" onClick={onClose} autoFocus>
          Annulla
        </button>
        <button type="button" className="button" disabled={pending} onClick={onConfirm}>
          {confirmLabel}
        </button>
      </div>
    </dialog>
  );
}
