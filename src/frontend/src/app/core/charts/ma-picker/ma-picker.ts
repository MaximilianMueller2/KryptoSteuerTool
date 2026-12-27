import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MaKind, MaSetting, MaUnit, maName, maValid } from '../averages';
import { MaSettings } from '../ma-settings';

/** Farben der Linien in fester Reihenfolge. */
export const MA_COLORS = ['var(--ks-c1)', 'var(--ks-c2)', 'var(--ks-c3)', 'var(--ks-c4)', 'var(--ks-c5)'];

/** Moving Averages hinzufügen und entfernen: Länge, Tage oder Wochen, einfach oder exponentiell. */
@Component({
  selector: 'ks-ma-picker',
  imports: [MatButtonModule, MatIconModule],
  templateUrl: './ma-picker.html',
  styleUrl: './ma-picker.scss',
})
export class MaPicker {
  protected readonly store = inject(MaSettings);
  protected readonly open = signal(false);
  protected readonly length = signal(20);
  protected readonly unit = signal<MaUnit>('W');
  protected readonly kind = signal<MaKind>('SMA');

  protected readonly chips = computed(() => this.store.list().map((s, i) => ({ setting: s, name: maName(s), color: MA_COLORS[i] })));
  private readonly draft = computed<MaSetting>(() => ({ length: this.length(), unit: this.unit(), kind: this.kind() }));
  /** Warum sich der Entwurf nicht hinzufügen lässt; leer, wenn es geht. */
  protected readonly problem = computed(() => {
    if (this.store.full()) return 'Mehr als fünf Linien werden unübersichtlich. Entferne zuerst eine.';
    if (!maValid(this.draft())) return `Möglich sind 2 bis ${this.unit() === 'W' ? '210 Wochen' : '1.500 Tage'}.`;
    return this.store.has(this.draft()) ? 'Diese Linie gibt es schon.' : '';
  });

  protected add(event: Event): void {
    event.preventDefault();
    if (!this.problem()) this.store.add(this.draft());
  }
}
