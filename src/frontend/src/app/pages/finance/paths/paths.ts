import { Component, computed, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MixLevel, MixesView } from '../../../core/api/finance-api';
import { parseAmount } from '../../wealth/amount';
import { euros, monthOf } from '../budget/budget-view';
import { about } from '../growth/growth-view';
import { LEVELS, levelOf } from '../investing/investing-view';
import { lesson, nextLevel, pathsOf } from './paths-view';

const YEARS = [5, 10, 20, 30];
const [SAVE, EARN] = [100, 200];

/** Welcher Weg bringt mich weiter? Vergleicht mehr sparen, mehr verdienen und anders anlegen. Gerechnet wird beim Tippen, gespeichert nichts. */
@Component({ selector: 'ks-paths', imports: [FormsModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule], templateUrl: './paths.html', styleUrl: './paths.scss' })
export class Paths {
  readonly mixes = input.required<MixesView>();
  /** Gewählte Stufe; ohne sie rechnet die Seite mit „Vorsichtig“ und sagt das. */
  readonly level = input<MixLevel | null>(null);
  /** Geld und Angelegtes heute. */
  readonly start = input(0);
  /** Was im Monat üblicherweise übrig bleibt. */
  readonly monthly = input(0);
  /** Was sich laut den eigenen Zahlungen senken ließe, im Monat. */
  readonly possible = input(0);
  /** Preisanstieg in Prozent im Jahr. */
  readonly inflation = input<number | null>(null);

  protected readonly euros = euros;
  protected readonly about = (v: number): string => euros(v < 0 ? -about(-v) : about(v));
  protected readonly monthOf = monthOf;
  protected readonly levels = LEVELS;
  protected readonly choices = YEARS;

  // Eigene Eingaben; neue Daten setzen sie nie zurück.
  protected readonly years = signal(20);
  protected readonly ownSave = signal<string | null>(null);
  protected readonly ownEarn = signal<string | null>(null);
  protected readonly ownOther = signal<MixLevel | null>(null);

  protected readonly own = computed<MixLevel>(() => this.level() ?? 'Cautious');
  protected readonly ownName = computed(() => levelOf(this.own()).label);
  protected readonly save = computed(() => this.ownSave() ?? String(this.possible() >= 10 ? Math.round(this.possible() / 10) * 10 : SAVE));
  protected readonly earn = computed(() => this.ownEarn() ?? String(EARN));
  protected readonly other = computed(() => this.ownOther() ?? nextLevel(this.own()));
  private readonly amounts = computed(() => ({ save: amountOf(this.save()), earn: amountOf(this.earn()) }));
  protected readonly bad = computed(() => this.amounts().save === null || this.amounts().earn === null);

  protected readonly paths = computed(() => {
    const { save, earn } = this.amounts();
    return save === null || earn === null ? null : pathsOf(this.mixes(), { start: Math.max(0, this.start()), monthly: Math.max(0, this.monthly()), level: this.own(), save, earn, other: this.other(), years: this.years() });
  });
  protected readonly lesson = computed(() => (this.paths() ? lesson(this.paths()!, this.years()) : null));
  /** Kaufkraft: So viel ist ein Euro von dann heute wert. */
  protected readonly worth = computed(() => (this.inflation() === null ? null : Math.round(100 / (1 + this.inflation()! / 100) ** this.years())));
}

/** Leer heißt nichts, also 0; Unlesbares bleibt `null`. */
const amountOf = (text: string): number | null => (/^[\s0]*$/.test(text) ? 0 : parseAmount(text));
