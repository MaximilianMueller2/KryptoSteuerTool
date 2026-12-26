import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';

/** Älter gilt ein Kurs nicht mehr als „live“. */
const FRESH_MS = 20_000;

/** Zeigt, ob ein Kurs gerade läuft oder von wann er ist. */
@Component({
  selector: 'ks-live-badge',
  imports: [DatePipe],
  templateUrl: './live-badge.html',
  styleUrl: './live-badge.scss',
})
export class LiveBadge {
  readonly atUtc = input.required<string | null>();
  private readonly now = signal(Date.now());
  protected readonly live = computed(() => this.atUtc() !== null && this.now() - Date.parse(this.atUtc()!) < FRESH_MS);
  protected readonly today = computed(() => this.atUtc() !== null && new Date(this.now()).toDateString() === new Date(this.atUtc()!).toDateString());

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }
}
