import { ComponentType } from '@angular/cdk/portal';
import { Injector } from '@angular/core';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';

/** Ein Fenster, das Schritt für Schritt führt. Es schließt sich selbst, damit es sagen kann, was erledigt ist. */
export interface StepWindow { close(): void }

/** Öffnet ein Schritt-Fenster, wenn nicht schon eines offen ist. Ein Klick daneben schließt es nicht, sonst wäre Eingetragenes weg. */
export function openSteps<T extends StepWindow, R = void>(injector: Injector, window: ComponentType<T>, label: string, data?: unknown): MatDialogRef<T, R> | null {
  const dialog = injector.get(MatDialog);
  if (dialog.openDialogs.length) return null;
  const ref = dialog.open<T, unknown, R>(window, {
    data, width: '680px', maxWidth: 'calc(100vw - 24px)', panelClass: 'step-window', position: { top: '6dvh' }, ariaLabel: label, autoFocus: 'dialog', disableClose: true,
  });
  ref.keydownEvents().subscribe((e) => { if (e.key === 'Escape') ref.componentInstance.close(); });
  return ref;
}
