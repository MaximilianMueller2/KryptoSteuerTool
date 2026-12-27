import { Injectable, computed, signal } from '@angular/core';
import { DEFAULT_AVERAGES, MAX_AVERAGES, MaSetting, maName, maValid } from './averages';

const KEY = 'ks-moving-averages';

/** Gewählte Moving Averages, gemeinsam für alle Schaubilder und im Browser gemerkt. */
@Injectable({ providedIn: 'root' })
export class MaSettings {
  private readonly chosen = signal<readonly MaSetting[]>(read());
  readonly list = this.chosen.asReadonly();
  readonly full = computed(() => this.list().length >= MAX_AVERAGES);
  readonly changed = computed(() => JSON.stringify(this.list()) !== JSON.stringify(DEFAULT_AVERAGES));

  has(setting: MaSetting): boolean {
    return this.list().some((s) => maName(s) === maName(setting));
  }

  add(setting: MaSetting): void {
    if (!this.full() && !this.has(setting) && maValid(setting)) this.save([...this.list(), setting]);
  }

  remove(setting: MaSetting): void {
    this.save(this.list().filter((s) => s !== setting));
  }

  reset(): void {
    this.save(DEFAULT_AVERAGES);
  }

  private save(list: readonly MaSetting[]): void {
    this.chosen.set(list);
    try {
      localStorage.setItem(KEY, JSON.stringify(list));
    } catch {
      // Ohne Speicher gilt die Auswahl bis zum Neuladen.
    }
  }
}

function read(): readonly MaSetting[] {
  try {
    const list = JSON.parse(localStorage.getItem(KEY) ?? 'null') as MaSetting[] | null;
    if (Array.isArray(list) && list.length <= MAX_AVERAGES && list.every((s) => (s.unit === 'D' || s.unit === 'W') && (s.kind === 'SMA' || s.kind === 'EMA') && maValid(s))) return list;
  } catch {
    // Unlesbar: Es gilt die Vorgabe.
  }
  return DEFAULT_AVERAGES;
}
