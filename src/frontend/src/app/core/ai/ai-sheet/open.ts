import { Injector } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { AiSheet } from './ai-sheet';

/** Öffnet die Einrichtung der KI, wenn nicht schon ein Fenster offen ist. */
export function openAi(injector: Injector): void {
  const dialog = injector.get(MatDialog);
  if (!dialog.openDialogs.length) dialog.open(AiSheet, { panelClass: 'side-sheet', ariaLabel: 'KI verbinden', autoFocus: 'dialog' });
}
