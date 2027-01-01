import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../alert/alert';
import { errorMessage } from '../../api/ks-api';
import { StepFrame } from '../../steps/step-frame/step-frame';
import { AccessGuide } from '../access-guide';

/** Die Schritte für jeden eigenen Zugang (KI, US-Notenbank, Börsenaufsicht, X): holen, eintragen. Sie sehen überall gleich aus. */
@Component({
  selector: 'ks-access-steps',
  imports: [Alert, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, StepFrame],
  templateUrl: './access-steps.html',
  styleUrl: './access-steps.scss',
})
export class AccessSteps {
  readonly guide = input.required<AccessGuide>();
  /** So viele Schritte kommen danach noch, etwa eine Einwilligung. */
  readonly more = input(0);
  /** Geprüft und gespeichert. */
  readonly saved = output<void>();
  /** „Später“: nichts eingerichtet. */
  readonly left = output<void>();

  protected readonly value = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly fetched = signal(false);

  protected readonly view = computed(() => (this.guide().get && !this.fetched() ? 'get' : 'enter'));
  protected readonly step = computed(() => (this.view() === 'enter' && this.guide().get ? 2 : 1));
  /** Eine einzige Angabe braucht keinen Fortschritt. */
  protected readonly steps = computed(() => {
    const all = (this.guide().get ? 2 : 1) + this.more();
    return all > 1 ? all : 0;
  });

  protected next(): void {
    if (this.view() === 'get') this.fetched.set(true);
    else if (!this.busy() && this.value().trim()) this.save();
  }

  protected back(): void {
    this.error.set(null);
    this.fetched.set(false);
  }

  private save(): void {
    this.busy.set(true);
    this.error.set(null);
    this.guide().save(this.value().trim()).subscribe({
      next: () => {
        // Nicht länger als nötig im Browser behalten.
        this.value.set('');
        this.busy.set(false);
        this.saved.emit();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
