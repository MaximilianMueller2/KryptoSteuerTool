import { Component, computed, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { BudgetView, MixLevel, MixesView } from '../../../core/api/finance-api';
import { ChartArea, ChartGuide, ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { formatEurShort } from '../../../core/charts/scales';
import { remembered } from '../../../core/live/remembered';
import { parseAmount } from '../../wealth/amount';
import { euros, monthOf } from '../budget/budget-view';
import { about } from '../growth/growth-view';
import { levelOf } from '../investing/investing-view';
import { costOver } from '../paths/paths-view';
import { Change, ChangeKind, KINDS, answerOf, changed, daily, dearest, keepOf } from './planning-view';

/** Guthaben der nächsten zwölf Monate und „Kann ich mir das leisten?“. Gerechnet wird beim Tippen, gespeichert nichts. */
@Component({ selector: 'ks-planning', imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, TimeChart], templateUrl: './planning.html', styleUrl: './planning.scss' })
export class Planning {
  readonly view = input.required<BudgetView>();
  /** Für den Blick auf lange Sicht; ohne eigene Stufe entfällt er. */
  readonly mixes = input<MixesView | null>(null);
  readonly level = input<MixLevel | null>(null);

  protected readonly euros = euros;
  protected readonly monthOf = monthOf;
  protected readonly axis = formatEurShort;
  protected readonly kinds = KINDS;
  protected readonly durations = [3, 6, 12];

  // Eigene Eingaben; neue Daten setzen sie nie zurück.
  protected readonly kind = signal<ChangeKind>('once');
  protected readonly amount = signal('');
  protected readonly ownFrom = signal<string | null>(null);
  protected readonly months = signal<number | null>(null);
  private readonly kept = remembered<Change[]>('what-if');

  protected readonly outlook = computed(() => this.view().outlook!);
  protected readonly choices = computed(() => this.outlook().months.map((m) => m.day.slice(0, 7)));
  protected readonly from = computed(() => (this.ownFrom() && this.choices().includes(this.ownFrom()!) ? this.ownFrom()! : this.choices()[0]));
  protected readonly draft = computed<Change | null>(() => {
    const amount = parseAmount(this.amount());
    return amount ? { kind: this.kind(), amount, from: this.from(), months: this.kind() === 'once' ? null : this.months() } : null;
  });
  protected readonly bad = computed(() => this.amount().trim() !== '' && parseAmount(this.amount()) === null);
  protected readonly others = computed(() => (this.kept() ?? []).map((change) => ({ change, text: this.describe(change) })));
  private readonly all = computed(() => [...(this.kept() ?? []), ...(this.draft() ? [this.draft()!] : [])]);

  protected readonly answer = computed(() => (this.all().length ? answerOf(this.view(), this.all(), this.draft()) : null));
  /** Was dieselbe Summe in zehn Jahren wäre. Kleines und Begrenztes lohnt den Satz nicht. */
  protected readonly instead = computed(() => {
    const [d, level] = [this.draft(), this.level()];
    if (!d || !level || level === 'Savings' || !(d.kind === 'once' ? d.amount >= 500 : d.kind === 'monthly' && d.amount >= 10 && !d.months)) return null;
    const { grown } = costOver(this.mixes(), level, d.kind === 'once' ? 0 : d.amount, d.kind === 'once' ? d.amount : 0, 10);
    return grown === null ? null : { sum: euros(about(grown)), level: levelOf(level).label };
  });
  protected readonly end = computed(() => this.outlook().months[this.outlook().months.length - 1]);
  protected readonly dear = computed(() => dearest(this.outlook()));
  /** Frühere Prognosen trafen zu selten: Das stellt das Ergebnis in Frage und bleibt sichtbar. */
  protected readonly doubtful = computed(() => {
    const c = this.outlook().checks;
    return !!c && c.count >= 5 && c.hits / c.count < 0.6;
  });

  private readonly shown = computed(() => changed(this.outlook().months, this.all()));
  protected readonly lines = computed<ChartLine[]>(() => {
    const o = this.outlook();
    const base = { name: 'Wie bisher', color: 'var(--ks-c1)', values: daily(o, o.months, (m) => m.expected) };
    return this.all().length ? [{ name: 'Mit deiner Änderung', color: 'var(--ks-c2)', values: daily(o, this.shown(), (m) => m.expected) }, base] : [base];
  });
  protected readonly areas = computed<ChartArea[]>(() => {
    const [o, months] = [this.outlook(), this.shown()];
    return [{ name: 'In 8 von 10 Fällen', color: this.all().length ? 'var(--ks-c2)' : 'var(--ks-c1)', lower: daily(o, months, (m) => m.low), upper: daily(o, months, (m) => m.high) }];
  });
  protected readonly guides = computed<ChartGuide[]>(() => [{ name: 'Reserve und Zielgeld', value: keepOf(this.view()), fit: true, end: true }]);

  protected keep(): void {
    this.kept.set([...(this.kept() ?? []), this.draft()!]);
    this.amount.set('');
  }

  protected drop(change: Change): void {
    this.kept.set((this.kept() ?? []).filter((c) => c !== change));
  }

  private describe(c: Change): string {
    const [sum, since] = [euros(c.amount), monthOf(`${c.from}-01`)];
    if (c.kind === 'once') return `${sum} im ${since} ausgeben`;
    const what = { monthly: 'mehr Kosten', less: 'weniger Einkommen', more: 'mehr übrig' }[c.kind];
    return `${sum} ${what} im Monat ab ${since}${c.months ? `, ${c.months} Monate lang` : ''}`;
  }
}
