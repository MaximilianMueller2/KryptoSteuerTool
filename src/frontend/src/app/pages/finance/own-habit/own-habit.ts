import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { parseAmount } from '../../wealth/amount';
import { Pace, perMonth } from '../ideas/levers-view';

export interface NewHabit { name: string; perMonth: number }

/** Was die App nicht einzeln sieht, etwa Zigaretten an der Supermarktkasse, trägt der Nutzer selbst ein. */
@Component({ selector: 'ks-own-habit', imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule], templateUrl: './own-habit.html', styleUrl: './own-habit.scss' })
export class OwnHabit {
  readonly busy = input(false);
  readonly added = output<NewHabit>();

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

  protected add(): void {
    if (this.busy() || !this.habit()) return;
    this.added.emit(this.habit()!);
    this.adding.set(false);
    this.name.set('');
    this.amount.set('');
  }
}
