import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { SignalRecord } from '../../../core/api/indicator-api';
import type { ClassId } from '../../../core/navigation/areas';
import { signedPercent } from '../../market/worlds';
import { VERDICTS, byVerdict, gainPercent, hits, signalKind, signalName } from '../signal-texts';

/** Zeugnis aller Signale einer Klasse: in wie vielen Werten sie je Zeitraum halfen. */
@Component({
  selector: 'ks-track-record',
  imports: [MatIconModule],
  templateUrl: './track-record.html',
  styleUrl: './track-record.scss',
})
export class TrackRecord {
  readonly records = input.required<readonly SignalRecord[]>();
  readonly kind = input.required<ClassId>();
  readonly active = input<readonly string[]>([]);
  readonly monthly = input(false);

  /** Bewertung, Stimmung und Umfeld statt Kurssignale. */
  readonly facts = input(false);

  private readonly firstSpans = computed(() => this.records()[0]?.halves.map((h) => `${h.from}–${h.to}`) ?? []);
  /** Die Reihen der Fach-Indikatoren reichen verschieden weit zurück; dann steht der Zeitraum in jeder Zeile. */
  protected readonly varied = computed(() => this.records().some((r) => r.halves.some((h, i) => `${h.from}–${h.to}` !== this.firstSpans()[i])));
  protected readonly spans = computed(() => (this.varied() ? ['Erster Zeitraum', 'Zweiter Zeitraum'] : this.firstSpans()));
  protected readonly rows = computed(() => byVerdict(this.records()).map((r) => ({
    id: r.id, name: signalName(r, this.kind()), usual: signalKind(r), on: this.active().includes(r.id), verdict: VERDICTS[r.verdict],
    halves: r.halves.map((h) => ({ span: `${h.from}–${h.to}`, share: h.markets ? (hits(r, h) / h.markets) * 100 : null, count: `${hits(r, h)} von ${h.markets}`, gain: signedPercent(gainPercent(h)), good: h.markets > 0 && hits(r, h) * 3 >= h.markets * 2 })),
  })));
  protected readonly helped = computed(() => this.records().filter((r) => r.verdict === 'Helped').length);
}
