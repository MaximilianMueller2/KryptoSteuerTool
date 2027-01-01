import { Injector } from '@angular/core';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';
import { ConnectData, ConnectWindow } from './connect-window';

/** Öffnet das Fenster „Konto verbinden“, wenn nicht schon eines offen ist. Ein Klick daneben schließt es nicht, sonst wäre ein halb eingetragener Schlüssel weg. */
export function openConnect(injector: Injector, data: ConnectData): MatDialogRef<ConnectWindow> | null {
  const dialog = injector.get(MatDialog);
  if (dialog.openDialogs.length) return null;
  const ref = dialog.open<ConnectWindow, ConnectData>(ConnectWindow, {
    data, width: '680px', maxWidth: 'calc(100vw - 24px)', panelClass: 'step-window', position: { top: '6dvh' }, ariaLabel: 'Konto verbinden', autoFocus: 'dialog', disableClose: true,
  });
  ref.keydownEvents().subscribe((e) => { if (e.key === 'Escape') ref.close(); });
  return ref;
}
