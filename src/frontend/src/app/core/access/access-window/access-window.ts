import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { StepFrame } from '../../steps/step-frame/step-frame';
import { AccessGuide } from '../access-guide';
import { AccessSteps } from '../access-steps/access-steps';

/** Fenster für einen eigenen Zugang. Es meldet `true`, sobald er gespeichert ist, auch wenn man es danach mit dem Kreuz schließt. */
@Component({
  selector: 'ks-access-window',
  imports: [AccessSteps, MatButtonModule, MatDialogModule, MatIconModule, StepFrame],
  templateUrl: './access-window.html',
  styleUrl: './access-window.scss',
})
export class AccessWindow {
  protected readonly guide = inject<AccessGuide>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<AccessWindow, boolean>>(MatDialogRef);
  protected readonly done = signal(false);

  /** Auch für die Taste Escape. */
  close(): void {
    this.ref.close(this.done());
  }
}
