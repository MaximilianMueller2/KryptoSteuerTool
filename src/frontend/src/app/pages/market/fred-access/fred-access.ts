import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../../core/alert/alert';
import { FRED, FredApi, FredStatus } from '../../../core/api/fred-api';
import { errorMessage } from '../../../core/api/ks-api';
import { MarketSource } from '../../../core/api/market-api';
import { remembered } from '../../../core/live/remembered';

/** Hinweis, wenn die Daten der US-Notenbank ausbleiben, samt Einrichtung des kostenlosen Schlüssels. Mit Schlüssel der vorgeschriebene Hinweis von FRED. */
@Component({
  selector: 'ks-fred-access',
  imports: [Alert, DatePipe, NgTemplateOutlet, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './fred-access.html',
  styleUrl: './fred-access.scss',
})
export class FredAccess {
  private readonly api = inject(FredApi);

  readonly sources = input.required<MarketSource[]>();
  /** Neuer Schlüssel gespeichert oder gelöscht: Daten neu laden. */
  readonly changed = output<void>();

  protected readonly used = computed(() => this.sources().some((s) => s.provider === FRED));
  protected readonly failing = computed(() => this.sources().some((s) => s.provider === FRED && s.error));
  protected readonly status = remembered<FredStatus>('fred');
  protected readonly key = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Gerade gespeichert: Bis die Daten da sind, soll die alte Störung nicht weiter dastehen. */
  protected readonly saved = signal(false);

  constructor() {
    effect(() => {
      this.sources();
      if (this.used()) untracked(() => this.load());
    });
  }

  protected save(): void {
    this.run(this.api.saveKey(this.key().trim()), true);
  }

  protected remove(): void {
    if (confirm('Schlüssel für FRED entfernen? Danach lädt die App diese Daten nur noch eingeschränkt.')) this.run(this.api.removeKey(), false);
  }

  private run(action: ReturnType<FredApi['saveKey']>, saved: boolean): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
      next: () => {
        this.key.set('');
        this.busy.set(false);
        this.saved.set(saved);
        this.load();
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  private load(): void {
    this.api.status().subscribe({ next: (s) => this.status.set(s), error: () => undefined });
  }
}
