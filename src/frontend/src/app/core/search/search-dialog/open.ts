import { Injector } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { SearchDialog } from './search-dialog';

/** Öffnet die Suche, wenn nicht schon ein Fenster offen ist. */
export function openSearch(injector: Injector): void {
  const dialog = injector.get(MatDialog);
  if (dialog.openDialogs.length) return;
  dialog.open(SearchDialog, { width: '600px', maxWidth: 'calc(100vw - 24px)', position: { top: '10vh' }, ariaLabel: 'Suche', autoFocus: 'input' });
}
