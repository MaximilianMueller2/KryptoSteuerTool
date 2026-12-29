import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { IdeasView, MixLevel, MixesView, SavingView } from '../../../core/api/finance-api';
import { parseAmount } from '../../wealth/amount';
import { euros } from '../budget/budget-view';
import { about } from '../growth/growth-view';
import { levelOf } from '../investing/investing-view';
import { costOver } from '../paths/paths-view';
import { percentOf } from '../saving-rate/saving-view';
import { Pace, leversOf, perMonth } from './levers-view';

export interface NewHabit { name: string; perMonth: number }
/** So viele stehen offen da; der Rest klappt auf. */
const SHOWN = 5;

/** „Da geht noch was“: was die eigene Sparrate heben würde, zum Durchspielen. Gespeichert wird dabei nichts. */
@Component({
  selector: 'ks-levers',
  imports: [FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, RouterLink],
  templateUrl: './levers.html',
  styleUrl: './levers.scss',
})
export class Levers {
  readonly ideas = input.required<IdeasView>();
  readonly saving = input<SavingView | null>(null);
  readonly busy = input(false);
  /** Gemessene Stufen; ohne eigene Stufe bleibt es bei der Summe ohne Zinsen. */
  readonly mixes = input<MixesView | null>(null);
  readonly level = input<MixLevel | null>(null);
  readonly added = output<NewHabit>();
  readonly removed = output<string>();

  protected readonly euros = euros;
  // Abgewähltes; so ist ein neuer Vorschlag von selbst dabei, und neue Daten setzen nichts zurück.
  private readonly off = signal<ReadonlySet<string>>(new Set());
  protected readonly all = computed(() => leversOf(this.ideas()));
  protected readonly full = signal(false);
  protected readonly shown = computed(() => (this.full() ? this.all() : this.all().slice(0, SHOWN)));
  protected readonly isOn = (id: string): boolean => !this.off().has(id);
  protected readonly sum = computed(() => this.shown().filter((l) => this.isOn(l.id)).reduce((s, l) => s + l.perMonth, 0));
  protected readonly rates = computed(() => {
    const { usual, income } = this.saving() ?? { usual: null, income: null };
    return usual === null || !income ? null : { from: percentOf(usual), to: percentOf(usual + this.sum() / income) };
  });

  /** Was daraus auf lange Sicht würde. */
  protected readonly spans = [10, 20, 30];
  protected readonly years = signal(10);
  protected readonly long = computed(() => {
    const { paid, grown } = costOver(this.mixes(), this.level(), this.sum(), 0, this.years());
    return { paid: euros(about(paid)), grown: grown === null || this.level() === 'Savings' ? null : euros(about(grown)), level: this.level() ? levelOf(this.level()!).label : '' };
  });

  // Eigene Eingabe; neue Daten setzen sie nie zurück.
  protected readonly adding = signal(false);
  protected readonly name = signal('');
  protected readonly amount = signal('');
  protected readonly pace = signal<Pace>('week');
  protected readonly habit = computed<NewHabit | null>(() => {
    const v = parseAmount(this.amount());
    const month = v ? perMonth(v, this.pace()) : 0;
    return this.name().trim() && month >= 1 ? { name: this.name().trim(), perMonth: month } : null;
  });

  protected toggle(id: string, on: boolean): void {
    this.off.update((o) => new Set(on ? [...o].filter((x) => x !== id) : [...o, id]));
  }

  protected add(): void {
    if (this.busy() || !this.habit()) return;
    this.added.emit(this.habit()!);
    this.adding.set(false);
    this.name.set('');
    this.amount.set('');
  }
}
