import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { SignalRecord } from '../../../core/api/indicator-api';
import type { ClassId } from '../../../core/navigation/areas';
import { VERDICTS, against, byVerdict, evidence, ownEvidence, signalKind, signalName, usualReading } from '../signal-texts';

/** Zeugnis mehrerer Signale: ob sie früher halfen, mit Beleg zum Aufklappen. */
@Component({
  selector: 'ks-signal-verdicts',
  imports: [MatIconModule],
  templateUrl: './signal-verdicts.html',
  styleUrl: './signal-verdicts.scss',
})
export class SignalVerdicts {
  readonly records = input.required<readonly SignalRecord[]>();
  readonly kind = input.required<ClassId>();
  /** Signale, die gerade bestehen. */
  readonly active = input<readonly string[]>([]);

  protected readonly rows = computed(() => byVerdict(this.records()).map((r) => ({
    id: r.id, name: signalName(r, this.kind()), type: signalKind(r), usual: usualReading(r), verdict: VERDICTS[r.verdict], on: this.active().includes(r.id), against: against(r) ? r.own!.name : null,
    proof: [...r.halves.map((h) => evidence(r, h, this.kind())), ownEvidence(r)].filter((p) => p !== null),
  })));
}
