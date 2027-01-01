import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Gap } from './source-topics';

/**
 * Ruhiger Hinweis, was gerade keine neuen Daten bekommt, mit Grund und nächstem Versuch. Kein Warnkasten: Der Rest der Seite ist aktuell, und die App versucht es von selbst weiter.
 */
@Component({ selector: 'ks-broken-sources', imports: [DatePipe, MatButtonModule, MatIconModule, NgTemplateOutlet], templateUrl: './broken-sources.html', styleUrl: './broken-sources.scss' })
export class BrokenSources {
  readonly gaps = input.required<Gap[]>();
  readonly busy = input(false);
  readonly retry = output();

  protected readonly waiting = computed(() => this.busy() || this.gaps().some((g) => g.checking));
  /** Von Hand versucht: Danach steht da, was herauskam, sonst sähe der Knopf wirkungslos aus. */
  protected readonly tried = signal(false);
  protected readonly first = computed(() => this.gaps()[0]);

  protected again(): void {
    this.tried.set(true);
    this.retry.emit();
  }
}
