import { Component, computed, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

/** Eine Antwort zum Antippen. `text`: Erklärung unter dem Namen (nur bei Kacheln). */
export interface ChoiceOption<T extends string | number = string> { id: T; label: string; icon?: string; text?: string; title?: string }

/**
 * Die eine Auswahl zum Antippen für die ganze App. Geht mehreres, steht „Mehreres möglich“ darüber und jede Antwort trägt ein Kästchen;
 * geht nur eines, ist allein die gewählte Antwort gefüllt. So sieht man vorher, was ein Tippen bewirkt (docs/35-design.md).
 */
@Component({
  selector: 'ks-choice',
  imports: [MatIconModule],
  templateUrl: './choice.html',
  styleUrl: './choice.scss',
})
export class ChoicePicker<T extends string | number> {
  readonly options = input.required<readonly ChoiceOption<T>[]>();
  /** Die gewählten Antworten; bei einer einzigen Antwort höchstens eine. */
  readonly chosen = input.required<readonly T[]>();
  readonly multiple = input(false);
  /** `tile`: große Kacheln mit Erklärung, `pill`: eine Zeile kleiner Knöpfe. */
  readonly look = input<'pill' | 'tile'>('pill');
  /** Was es bedeutet, nichts zu wählen; nur bei mehreren Antworten. */
  readonly empty = input('');
  readonly label = input('');
  readonly labelledby = input('');
  /** Vorsatz der Kennung für Tests. */
  readonly prefix = input.required<string>();
  /** Die angetippte Antwort. Was daraus folgt, entscheidet die Seite. */
  readonly picked = output<T>();

  protected readonly rows = computed(() => this.options().map((o) => ({ ...o, on: this.chosen().includes(o.id) })));
  /** Ein einzelnes Kästchen erklärt sich selbst. */
  protected readonly several = computed(() => this.multiple() && this.options().length > 1);
}
