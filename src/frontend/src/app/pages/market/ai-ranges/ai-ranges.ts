import { Component, computed, input } from '@angular/core';
import { AiAnalysis, AiRange } from '../../../core/api/ai-api';
import { formatUsd } from '../../../core/charts/scales';
import { shift } from '../ai-readings';
import { horizonName, move, roughUsd } from '../forecast-readings';

/** Spannen der App und der KI für dieselben Zeiträume, untereinander auf gemeinsamer Skala. */
@Component({ selector: 'ks-ai-ranges', templateUrl: './ai-ranges.html', styleUrl: './ai-ranges.scss' })
export class AiRanges {
  readonly analysis = input.required<AiAnalysis>();

  protected readonly rows = computed(() => {
    const a = this.analysis();
    const ai = a.report.ranges ?? [];
    const all = [a.price, ...a.appRanges.flatMap((r) => [r.low, r.high]), ...ai.flatMap((r) => [r.low, r.high])].map(Math.log);
    const [from, to] = [Math.min(...all) - 0.02, Math.max(...all) + 0.02];
    const at = (v: number) => ((Math.log(v) - from) / (to - from)) * 100;
    const bar = (id: 'app' | 'ai', name: string, r: AiRange) => ({
      id, name, left: at(r.low), width: at(r.high) - at(r.low), middle: at(r.middle), low: roughUsd(r.low), high: roughUsd(r.high), mid: roughUsd(r.middle), move: move(r.middle, a.price),
    });
    return a.appRanges.map((app) => {
      const own = ai.find((r) => r.days === app.days);
      const check = a.checks.find((c) => c.days === app.days);
      return {
        name: `in ${horizonName(app.days)}`, now: at(a.price), bars: [bar('app', 'App', app), ...(own ? [bar('ai', 'KI', own)] : [])],
        shift: own ? shift(app, own) : 'Die KI nannte hier keine glaubwürdige Spanne.', reason: own?.reason ?? null,
        real: check ? { at: Math.min(100, Math.max(0, at(check.price))), text: `So kam es: ${formatUsd(check.price)}` } : null,
      };
    });
  });
}
