import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { MeasuredFactor, studyOf, verdictOf } from './factor-table';

const WORDS = { both: 'half zweimal', once: 'half einmal', never: 'half nicht' } as const;
const change = (v: number | null) => (v === null ? '–' : `${v > 0 ? '+' : v < 0 ? '−' : ''}${Math.abs(v).toLocaleString('de-DE', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}\u00a0%`);

/** Zinsen, Konjunktur, Rohstoffe, Politik: was davon die Prognose früher genauer gemacht hätte. */
@Component({ selector: 'ks-factor-map', imports: [MatIconModule, RouterLink], templateUrl: './factor-map.html', styleUrl: './factor-map.scss' })
export class FactorMap {
  readonly kind = input.required<'stocks' | 'commodities'>();

  protected readonly study = computed(() => studyOf(this.kind()));
  protected readonly count = computed(() => this.study().groups.reduce((n, g) => n + g.factors.length, 0));
  protected readonly situation = computed(() => (this.kind() === 'stocks' ? '/markt/aktien/lage' : '/markt/rohstoffe/lage'));
  protected readonly indicators = computed(() => (this.kind() === 'stocks' ? '/markt/aktien/indikatoren' : '/markt/rohstoffe/indikatoren'));
  protected readonly groups = computed(() => this.study().groups.map((g) => ({ title: g.title, rows: g.factors.map((f) => this.row(f)) })));

  private row(f: MeasuredFactor) {
    const verdict = verdictOf(f);
    return { name: f.name, about: f.about, first: change(f.first), second: change(f.second), verdict, word: WORDS[verdict] };
  }
}
