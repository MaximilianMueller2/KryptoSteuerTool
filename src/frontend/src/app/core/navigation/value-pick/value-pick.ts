import { Component, ElementRef, computed, input, output, signal, viewChild } from '@angular/core';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent, MatAutocompleteTrigger } from '@angular/material/autocomplete';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';

/** Ein wählbarer Wert. `note` sagt, was dahintersteckt, und wird mit durchsucht: „CAC 40“ findet Frankreich. */
export interface Pickable { id: string; name: string; note?: string | null; group?: string | null }

const plain = (text: string): string => text.toLowerCase().replaceAll('ß', 'ss').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-z0-9]+/g, ' ').trim();

/** Treffer im Namen zuerst, dann in der Beschreibung oder Gruppe; „s&p“, „SP 500“ und „s p 500“ meinen dasselbe. */
export function find<T extends Pickable>(all: T[], query: string): T[] {
  const words = plain(query).split(' ').filter(Boolean);
  if (!words.length) return all;
  const hit = (text: string): boolean => {
    const spaced = plain(text);
    const joined = spaced.replaceAll(' ', '');
    return words.every((w) => spaced.split(' ').some((x) => x.startsWith(w))) || joined.includes(words.join(''));
  };
  const named = all.filter((v) => hit(v.name) || hit(v.id));
  return [...named, ...all.filter((v) => !named.includes(v) && hit(`${v.note ?? ''} ${v.group ?? ''}`))];
}

/** Auswahl eines Markts, Rohstoffs oder Coins aus einer gruppierten Liste mit Suche. */
@Component({
  selector: 'ks-value-pick',
  imports: [MatAutocompleteModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './value-pick.html',
  styleUrl: './value-pick.scss',
})
export class ValuePick {
  readonly label = input.required<string>();
  readonly values = input.required<Pickable[]>();
  readonly value = input.required<string>();
  readonly picked = output<string>();

  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');
  /** `null`: Es wird gerade nicht gesucht, das Feld nennt den gewählten Wert. */
  private readonly query = signal<string | null>(null);
  protected readonly name = computed(() => this.values().find((v) => v.id === this.value())?.name ?? '');
  protected readonly text = computed(() => this.query() ?? this.name());
  protected readonly groups = computed(() => {
    const groups = new Map<string, Pickable[]>();
    // Beim Suchen zählt die Reihenfolge der Treffer, sonst die der Gruppen.
    for (const v of find(this.values(), this.query() ?? '')) groups.set(v.group ?? '', [...(groups.get(v.group ?? '') ?? []), v]);
    return [...groups].map(([name, values]) => ({ name, values }));
  });
  protected readonly show = (id: string | null): string => this.values().find((v) => v.id === id)?.name ?? '';

  protected type(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected open(trigger: MatAutocompleteTrigger): void {
    this.field().nativeElement.select();
    trigger.openPanel();
  }

  protected choose(event: MatAutocompleteSelectedEvent): void {
    this.reset();
    this.picked.emit(event.option.value as string);
    this.field().nativeElement.blur();
  }

  /** Ohne Auswahl bleibt alles beim Alten. */
  protected reset(): void {
    this.query.set(null);
    this.field().nativeElement.value = this.name();
  }
}
