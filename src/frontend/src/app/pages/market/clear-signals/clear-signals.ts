import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ClearSignal, ClearSignals as Signals } from '../../../core/api/forecast-api';
import { Segments } from '../../../core/charts/segments/segments';
import { germanDay } from '../../../core/dates';
import { SIGNALS, eraReading, signalRecord, signalSummary, usualRecord } from '../signal-readings';

/** Klare Ja/Nein-Signale für Boden und Top des Zyklus als Zähler; was dahintersteckt und was ein Jahr danach geschah, steht je Signal zum Aufklappen. */
@Component({ selector: 'ks-clear-signals', imports: [MatIconModule, Segments], templateUrl: './clear-signals.html', styleUrl: './clear-signals.scss' })
export class ClearSignals {
  readonly view = input.required<Signals>();

  protected readonly summary = computed(() => signalSummary(this.view().signals));
  protected readonly groups = computed(() => (['Bottom', 'Top'] as const).map((kind) => {
    const signals = this.view().signals.filter((s) => s.kind === kind);
    return { kind, title: kind === 'Bottom' ? 'Boden' : 'Top', color: kind === 'Bottom' ? 'var(--ks-high)' : 'var(--ks-low)', active: signals.filter((s) => s.active).length, all: signals.length, rows: signals.map((s) => this.row(s)) };
  }));
  protected readonly usual = computed(() => usualRecord(this.view().signals[0].eras));
  protected readonly rotation = computed(() => {
    const signal = this.view().signals.find((s) => s.kind === 'Watch');
    return signal ? { ...this.row(signal), last: signal.last && !signal.active ? `zuletzt auffällig am ${germanDay(signal.last)}` : '', eras: signal.eras.map((e, i) => eraReading(e, signal.eras[i + 1]?.from)), holds: signal.holds } : null;
  });

  private row(s: ClearSignal) {
    const state = s.active === null ? 'keine Daten' : s.active ? `seit ${germanDay(s.since!)}` : s.last ? `zuletzt ${germanDay(s.last)}` : 'noch nie';
    return { ...SIGNALS[s.id], id: s.id, active: s.active === true, state, record: signalRecord(s) };
  }
}
