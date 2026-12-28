import { Injector } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { UploadFile } from '../../api/ks-api';
import { UploadDialog } from './upload-dialog';

/** Öffnet das Hochladen, wenn nicht schon ein Fenster offen ist. */
export function openUpload(injector: Injector, files: UploadFile[]): void {
  const dialog = injector.get(MatDialog);
  if (dialog.openDialogs.length) return;
  dialog.open(UploadDialog, { data: files, width: '680px', maxWidth: 'calc(100vw - 24px)', ariaLabel: 'Daten hochladen', autoFocus: 'dialog' });
}
