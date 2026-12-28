import { Component, computed, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { CrashResult, WarningMoment, WarningScore } from '../../../core/api/risk-api';
import { AREAS } from '../risk-readings';
import { crisisName } from '../warning-readings';

/** So viele Krisen stehen neben heute, die übrigen in der Tabelle darunter. */
const SHOWN = 3;

interface Cell { key: string; text: string; label: string; mix: number; start: boolean }

const label = (before: number): string => (before === 0 ? 'Hoch' : `−${before}`);

/** Bereiche und Zeichen 24, 12, 6 und 0 Monate vor den großen Krisen neben dem Stand heute. */
@Component({ selector: 'ks-risk-compare', imports: [MatButtonModule], templateUrl: './risk-compare.html', styleUrl: './risk-compare.scss' })
export class RiskCompare {
  readonly app = input.required<CrashResult>();
  readonly warning = input.required<WarningScore>();

  /** Unter jedem Bereich auch seine Zeichen zeigen. */
  protected readonly all = signal(false);
  protected readonly crises = computed(() => this.warning().crises.slice(-SHOWN).map((c) => ({ ...c, name: crisisName(c.peak) })));
  /** Heute zuerst, damit es auf dem Handy ohne Wischen zu sehen ist. */
  private readonly columns = computed(() => [
    { key: 'today', name: 'heute', head: 'heute', start: false, moment: this.warning().today },
    ...this.crises().flatMap((c) => c.moments.map((m, i) => ({ key: `${c.peak}-${m.before}`, name: m.before ? `${m.before} Monate vor ${c.name}` : `am Hoch vor ${c.name}`, head: label(m.before), start: i === 0, moment: m }))),
  ]);
  protected readonly heads = computed(() => this.columns().map(({ key, head, start }) => ({ key, head, start })));
  protected readonly summary = computed(() => `Heute steht der Score bei ${Math.round(this.warning().value)}. Am Hoch vor ${this.crises().map((c) => `${c.name}: ${score(c.moments.at(-1)!)}`).join(', vor ')}.`);

  protected readonly rows = computed(() => {
    const signs = [...this.app().signs, ...this.app().context];
    const cells = (of: (m: WarningMoment) => number | null, text: (v: number) => string): Cell[] => this.columns().map(({ key, name, start, moment }) => {
      const v = of(moment);
      return { key, start, text: v === null ? '' : text(v), label: `${name}: ${v === null ? 'keine Daten' : text(v)}`, mix: v === null ? 0 : Math.round(v * 70) };
    });
    const percent = (v: number) => String(Math.round(v * 100));
    return [
      { id: 'score', name: 'Frühwarn-Score', kind: 'total', cells: cells((m) => (m.score === null ? null : m.score / 100), percent) },
      ...this.warning().areas.flatMap((a) => [
        { id: a.id as string, name: AREAS[a.id].name, kind: 'area', cells: cells((m) => m.areas[a.id] ?? null, percent) },
        ...(this.all() ? signs.filter((s) => s.area === a.id).map((s) => ({ id: s.id, name: s.name, kind: 'sign', cells: cells((m) => (m.signs[s.id] === null || m.signs[s.id] === undefined ? null : Number(m.signs[s.id])), (v) => (v ? '●' : '·')) })) : []),
      ]),
    ];
  });
  protected readonly older = computed(() => this.warning().crises.map((c) => ({ name: crisisName(c.peak), depth: `−${Math.round(-c.depth * 100)} %`, scores: [24, 12, 6, 0].map((b) => ({ before: b, text: score(c.moments.find((m) => m.before === b)) })) })));
}

const score = (m: WarningMoment | undefined): string => (m?.score == null ? 'keine Daten' : String(Math.round(m.score)));
