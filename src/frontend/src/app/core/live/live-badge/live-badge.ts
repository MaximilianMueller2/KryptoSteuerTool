import { DatePipe } from '@angular/common';
import { Component, computed, effect, input, linkedSignal } from '@angular/core';

/** Zeigt, ob ein Kurs gerade läuft oder von wann er ist. */
@Component({
  selector: 'ks-live-badge',
  imports: [DatePipe],
  templateUrl: './live-badge.html',
  styleUrl: './live-badge.scss',
})
export class LiveBadge {
  readonly atUtc = input.required<string | null>();
  /** Älter gilt ein Kurs nicht mehr als „live“. */
  readonly freshMs = input(20_000);
  private readonly now = linkedSignal({ source: this.atUtc, computation: () => Date.now() });
  protected readonly live = computed(() => this.atUtc() !== null && this.now() - Date.parse(this.atUtc()!) < this.freshMs());
  protected readonly today = computed(() => this.atUtc() !== null && new Date(this.now()).toDateString() === new Date(this.atUtc()!).toDateString());

  constructor() {
    // Die Anzeige ändert sich nur zweimal: wenn der Kurs alt wird und um Mitternacht. Dafür genügt je ein Zeitgeber statt eines Takts.
    effect((onCleanup) => {
      const at = this.atUtc();
      if (at === null) return;
      const [now, day] = [this.now(), new Date(at)];
      const next = [Date.parse(at) + this.freshMs(), new Date(day.getFullYear(), day.getMonth(), day.getDate() + 1).getTime()].filter((t) => t > now);
      if (next.length === 0) return;
      const timer = setTimeout(() => this.now.set(Date.now()), Math.min(...next) - now);
      onCleanup(() => clearTimeout(timer));
    });
  }
}
