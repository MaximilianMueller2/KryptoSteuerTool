import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { BudgetView, IdeasView, SavingView } from '../../../core/api/finance-api';
import { GroupBars } from '../../../core/charts/group-bars/group-bars';
import { remembered } from '../../../core/live/remembered';
import { euros, monthOf } from '../budget/budget-view';
import { Levers, NewHabit } from '../levers/levers';
import { leversOf } from '../levers/levers-view';
import { percentOf } from '../saving-rate/saving-view';
import { Ahead, SERIES, agreedOf, groupsOf, heaviest, totalOf } from './saving-forecast-view';

/** So wenig ist keine Verbesserung, sondern Rundung. */
const LEAST = 0.5;

/** Vorausschau der eigenen Sparrate: wie bisher und mit den angehakten Einsparungen. Sie sagt nichts darüber, was aus dem Geld wird. Das Durchspielen speichert nichts. */
@Component({ selector: 'ks-saving-forecast', imports: [GroupBars, Levers, MatButtonModule, MatIconModule, RouterLink], templateUrl: './saving-forecast.html', styleUrl: './saving-forecast.scss' })
export class SavingForecastPanel {
  readonly plan = input.required<BudgetView>();
  readonly saving = input<SavingView | null>(null);
  readonly ideas = input<IdeasView | null>(null);
  readonly busy = input(false);
  readonly added = output<NewHabit>();
  readonly removed = output<string>();

  protected readonly euros = euros;
  protected readonly monthOf = monthOf;
  protected readonly percentOf = percentOf;
  protected readonly series = SERIES;
  protected readonly spans: Ahead[] = [6, 12];

  // Eigene Wahl; Abgewähltes wird gemerkt, so ist ein neuer Vorschlag von selbst dabei.
  protected readonly off = remembered<string[]>('levers-off');
  protected readonly ahead = signal<Ahead>(6);
  private readonly ownMonth = signal<string | null>(null);

  protected readonly levers = computed(() => (this.ideas() ? leversOf(this.ideas()!) : []));
  protected readonly more = computed(() => this.levers().filter((l) => !this.off()?.includes(l.id)).reduce((s, l) => s + l.perMonth, 0));
  protected readonly forecast = computed(() => this.plan().forecast ?? null);
  protected readonly total = computed(() => (this.forecast() ? totalOf(this.forecast()!, this.more()) : null));
  protected readonly better = computed(() => this.more() >= LEAST);
  protected readonly agreed = computed(() => (this.forecast() ? agreedOf(this.forecast()!, this.saving()) : null));
  protected readonly groups = computed(() => (this.forecast() ? groupsOf(this.forecast()!, this.saving(), this.better() ? this.more() : 0, this.ahead()) : []));
  protected readonly divide = computed(() => this.forecast()?.months[0].month.slice(0, 7) ?? null);
  /** Ohne eigene Wahl der nächste Monat, damit die Zeile darunter nie leer ist und nichts springt. */
  protected readonly shown = computed(() => this.groups().find((g) => g.key === this.ownMonth()) ?? this.groups().find((g) => g.key === this.divide()) ?? null);
  protected readonly heavy = computed(() => (this.forecast() ? heaviest(this.forecast()!) : null));
  /** Breite der Spanne: So weit liegt ein einzelner Monat leicht daneben. */
  protected readonly spread = computed(() => { const m = this.forecast()!.months[0]; return euros(m.high - m.left); });
  /** Frühere Vorhersagen trafen zu selten: Das stellt das Ergebnis in Frage und bleibt sichtbar. */
  protected readonly doubtful = computed(() => { const c = this.forecast()?.checks; return !!c && c.count >= 5 && c.hits / c.count < 0.6; });
  protected readonly axis = (v: number): string => percentOf(v);
  protected readonly table = computed(() => this.forecast()!.months.map((m) => ({ month: monthOf(m.month), before: percentOf(m.left / m.income), after: percentOf((m.left + this.more()) / m.income), left: euros(m.left), leftAfter: euros(m.left + this.more()), due: euros(m.due) })));

  protected pick(key: string): void {
    this.ownMonth.set(key);
  }
}
