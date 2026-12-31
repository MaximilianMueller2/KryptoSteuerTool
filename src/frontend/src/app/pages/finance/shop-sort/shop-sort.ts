import { Component, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Subscription, merge } from 'rxjs';
import { AiEnable } from '../../../core/ai/ai-enable/ai-enable';
import { AiStore } from '../../../core/ai/ai-store';
import { Alert } from '../../../core/alert/alert';
import { Payment } from '../../../core/api/finance-api';
import { errorMessage } from '../../../core/api/ks-api';
import { MoneyAiApi, ShopSortView } from '../../../core/api/money-ai-api';
import { poll } from '../../../core/live/poll';

const RUNNING_MS = 3000;

/** Lässt unbekannte Läden von der eingeschalteten KI zuordnen. Nur auf Knopfdruck, jeden Namen nur einmal, und vorher steht da, was hinausgeht. */
@Component({ selector: 'ks-shop-sort', imports: [AiEnable, Alert, MatButtonModule, MatProgressBarModule], templateUrl: './shop-sort.html', styleUrl: './shop-sort.scss' })
export class ShopSort {
  private readonly api = inject(MoneyAiApi);
  /** Ändern sich die Zahlungen, ändert sich vielleicht auch, was zu fragen ist. */
  readonly payments = input.required<Payment[]>();
  /** Die Antworten sind gespeichert. */
  readonly sorted = output();

  protected readonly view = signal<ShopSortView | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private asked: Subscription | undefined;

  constructor() {
    merge(toObservable(this.payments), inject(AiStore).changed).pipe(takeUntilDestroyed()).subscribe(() => this.load());
    poll(RUNNING_MS, () => (this.view()?.running ? this.api.shops() : null), (v) => this.take(v));
  }

  protected start(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.sortShops(this.view()!.mark).subscribe({
      next: () => {
        this.busy.set(false);
        this.load();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
        this.load();
      },
    });
  }

  private load(): void {
    this.asked?.unsubscribe();
    this.asked = this.api.shops().subscribe({ next: (v) => this.take(v), error: () => undefined });
  }

  private take(v: ShopSortView): void {
    const ran = this.view()?.running;
    this.view.set(v);
    if (ran && !v.running && !v.error) this.sorted.emit();
  }
}
