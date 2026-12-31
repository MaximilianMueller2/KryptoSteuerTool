import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { Hint } from '../../../core/api/finance-api';
import { Dismissal } from '../regular/regular';
import { hintText, queryFor } from './hint-view';

/** Höchstens drei Hinweise, das Dringendste zuerst. Jeder lässt sich ausblenden und das gleich wieder zurücknehmen. */
@Component({ selector: 'ks-hints', imports: [MatButtonModule, MatIconModule, RouterLink], templateUrl: './hints.html', styleUrl: './hints.scss' })
export class Hints {
  readonly hints = input.required<readonly Hint[]>();
  readonly busy = input(false);
  readonly dismissed = output<Dismissal>();

  protected readonly queryFor = queryFor;
  private readonly gone = signal<{ id: string; title: string } | null>(null);
  protected readonly items = computed(() => this.hints().map((h) => ({ id: h.id, ...hintText(h) })));
  /** Erst wenn der Hinweis wirklich weg ist; scheitert das Speichern, steht er noch da. */
  protected readonly undo = computed(() => (this.gone() && !this.hints().some((h) => h.id === this.gone()!.id) ? this.gone() : null));

  protected hide(x: { id: string; title: string }): void {
    this.gone.set({ id: x.id, title: x.title });
    this.dismissed.emit({ id: x.id, dismissed: true });
  }

  protected restore(id: string): void {
    this.gone.set(null);
    this.dismissed.emit({ id, dismissed: false });
  }
}
