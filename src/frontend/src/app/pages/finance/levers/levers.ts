import { Component, computed, input, model, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { parseAmount } from '../../wealth/amount';
import { euros } from '../budget/budget-view';
import { Lever, Pace, perMonth } from './levers-view';

export interface NewHabit { name: string; perMonth: number }
/** So viele stehen offen da; der Rest klappt auf. */
const SHOWN = 5;

/** Was die eigene Sparrate heben würde, zum An- und Abhaken. Gespeichert wird dabei nichts; gerechnet wird außerhalb. */
@Component({
  selector: 'ks-levers',
  imports: [FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, RouterLink],
  templateUrl: './levers.html',
  styleUrl: './levers.scss',
})
export class Levers {
  readonly levers = input.required<Lever[]>();
  /** Abgewähltes; so ist ein neuer Vorschlag von selbst dabei. */
  readonly off = model.required<string[]>();
  readonly busy = input(false);
  readonly added = output<NewHabit>();
  readonly removed = output<string>();

  protected readonly euros = euros;
  protected readonly full = signal(false);
  protected readonly shown = computed(() => (this.full() ? this.levers() : this.levers().slice(0, SHOWN)));
  protected readonly isOn = (id: string): boolean => !this.off().includes(id);
  protected readonly sum = computed(() => this.levers().filter((l) => this.isOn(l.id)).reduce((s, l) => s + l.perMonth, 0));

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
    this.off.update((o) => (on ? o.filter((x) => x !== id) : [...o, id]));
  }

  protected add(): void {
    if (this.busy() || !this.habit()) return;
    this.added.emit(this.habit()!);
    this.adding.set(false);
    this.name.set('');
    this.amount.set('');
  }
}
