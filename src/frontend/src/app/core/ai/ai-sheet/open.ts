import { Injector } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { AiSheet } from './ai-sheet';

/** Öffnet das Fenster „KI“, wenn nicht schon eines offen ist. */
export function openAi(injector: Injector): void {
  const dialog = injector.get(MatDialog);
  if (!dialog.openDialogs.length) dialog.open(AiSheet, { panelClass: 'side-sheet', ariaLabel: 'KI', autoFocus: 'dialog' });
}
