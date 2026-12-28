import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';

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
  private readonly now = signal(Date.now());
  protected readonly live = computed(() => this.atUtc() !== null && this.now() - Date.parse(this.atUtc()!) < this.freshMs());
  protected readonly today = computed(() => this.atUtc() !== null && new Date(this.now()).toDateString() === new Date(this.atUtc()!).toDateString());

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }
}
