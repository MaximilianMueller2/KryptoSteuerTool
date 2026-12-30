import { Component, computed, input } from '@angular/core';
import { SignalRecord } from '../../../core/api/indicator-api';
import type { ClassId } from '../../../core/navigation/areas';
import { against } from '../signal-texts';
import { SignalVerdicts } from '../signal-verdicts/signal-verdicts';

/** Was gerade anschlägt: vorn die Signale, die früher wenigstens zeitweise halfen, der Rest eingeklappt. */
@Component({
  selector: 'ks-active-signals',
  imports: [SignalVerdicts],
  templateUrl: './active-signals.html',
  styleUrl: './active-signals.scss',
})
export class ActiveSignals {
  readonly records = input.required<readonly SignalRecord[]>();
  readonly active = input.required<readonly string[]>();
  readonly kind = input.required<ClassId>();

  private readonly on = computed(() => this.records().filter((r) => this.active().includes(r.id)));
  protected readonly proven = computed(() => this.on().filter((r) => r.verdict === 'Helped' && !against(r)));
  protected readonly some = computed(() => this.on().filter((r) => (r.verdict === 'Helped' || r.verdict === 'Mixed') && !against(r)));
  protected readonly rest = computed(() => this.on().filter((r) => !this.some().includes(r)));
  protected readonly headline = computed(() => {
    const [good, bad] = [this.proven().filter((r) => r.up).length, this.proven().filter((r) => !r.up).length];
    if (good && bad) return 'Bewährte Signale widersprechen sich gerade';
    if (good) return good === 1 ? 'Ein bewährtes positives Signal schlägt gerade an' : `${good} bewährte positive Signale schlagen gerade an`;
    if (bad) return bad === 1 ? 'Ein bewährtes Warnsignal schlägt gerade an' : `${bad} bewährte Warnsignale schlagen gerade an`;
    return 'Kein bewährtes Signal schlägt gerade an';
  });
  protected readonly tone = computed(() => (this.proven().some((r) => r.up) === this.proven().some((r) => !r.up) ? 'flat' : this.proven()[0].up ? 'up' : 'down'));
}
