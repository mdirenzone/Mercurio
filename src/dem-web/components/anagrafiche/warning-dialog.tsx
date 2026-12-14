"use client";

import { useEffect, useRef } from "react";

export function WarningDialog({ message, onClose }: { message: string | null; onClose: () => void }) {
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
    <dialog ref={ref} className="record-dialog warning-dialog" aria-labelledby="avviso-vincolo" onClose={onClose}>
      <header className="dialog-head">
        <h2 id="avviso-vincolo">Operazione non consentita</h2>
      </header>
      <p>{message}</p>
      <div className="dialog-actions">
        <button type="button" className="button" onClick={onClose}>
          Chiudi
        </button>
      </div>
    </dialog>
  );
}
