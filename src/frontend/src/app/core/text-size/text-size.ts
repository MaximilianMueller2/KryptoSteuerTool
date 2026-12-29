import { DOCUMENT, Injectable, inject, signal } from '@angular/core';

const KEY = 'ks-schriftgroesse';

/** Drei Stufen; `percent` gilt für die ganze Seite, weil alle Schriften daran hängen. */
export const TEXT_SIZES = [
  { id: 'normal', label: 'Normal', percent: 100 },
  { id: 'gross', label: 'Groß', percent: 112.5 },
  { id: 'sehr-gross', label: 'Sehr groß', percent: 125 },
] as const;

export type TextSizeId = (typeof TEXT_SIZES)[number]['id'];

/** Gewählte Schriftgröße, im Browser gemerkt. */
@Injectable({ providedIn: 'root' })
export class TextSize {
  private readonly root = inject(DOCUMENT).documentElement;
  private readonly chosen = signal<TextSizeId>(read());
  readonly size = this.chosen.asReadonly();
  /** Ist die Auswahl gerade aufgeklappt? Auch die Suche kann sie öffnen. */
  readonly open = signal(false);

  constructor() {
    this.apply();
  }

  choose(id: TextSizeId): void {
    this.chosen.set(id);
    this.apply();
    try {
      localStorage.setItem(KEY, id);
    } catch {
      // Ohne Speicher gilt die Auswahl bis zum Neuladen.
    }
  }

  private apply(): void {
    const percent = TEXT_SIZES.find((s) => s.id === this.chosen())!.percent;
    // Ohne eigene Wahl zählt, was im Browser eingestellt ist.
    this.root.style.fontSize = percent === 100 ? '' : `${percent}%`;
  }
}

function read(): TextSizeId {
  try {
    const id = localStorage.getItem(KEY);
    return TEXT_SIZES.find((s) => s.id === id)?.id ?? 'normal';
  } catch {
    return 'normal';
  }
}
