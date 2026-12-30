import { MixRecord, MixWeights, MixesView } from '../../core/api/knowledge-api';

export const CLASSES: { id: keyof MixWeights; label: string; color: string; what: string }[] = [
  { id: 'stocks', label: 'Aktien', color: 'var(--ks-c1)', what: 'Anteile an Firmen, hier gestreut über viele Industrieländer. Sie können viel gewinnen und viel verlieren.' },
  { id: 'bonds', label: 'Anleihen', color: 'var(--ks-c4)', what: 'Geld, das man einem Staat leiht. Dafür gibt es feste Zinsen; steigen die Zinsen am Markt, fällt der Kurs.' },
  { id: 'cash', label: 'Tagesgeld', color: 'var(--ks-c3)', what: 'Jederzeit verfügbar und ohne Kursschwankung. In manchen Jahren stiegen die Preise schneller als die Zinsen.' },
  { id: 'gold', label: 'Gold', color: 'var(--ks-c5)', what: 'Zahlt keine Zinsen. Der Preis schwankt stark, oft zu anderen Zeiten als Aktien.' },
];
const LINES = ['var(--ks-c3)', 'var(--ks-c4)', 'var(--ks-c5)', 'var(--ks-c1)', 'var(--ks-c2)'];

export const percent = (v: number, digits = 0): string => `${(v * 100).toLocaleString('de-DE', { minimumFractionDigits: digits, maximumFractionDigits: digits }).replace('-', '−')} %`;
export const times = (v: number): string => `${v.toLocaleString('de-DE', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}×`;
const often = (share: number): string => (share < 0.005 ? 'nie' : percent(share));

export interface MixRow { id: string; name: string; parts: { label: string; color: string; share: number }[]; text: string; growth: string; growthWidth: number; fall: string; fallWidth: number; losses: string[]; better: string; worstNow: string; worstSplit: string }

/** Nur nach dem Aktienanteil benannt: Ein Name wie „ausgewogen“ klänge schon nach einem Rat. */
export const nameOf = (m: MixRecord): string => (m.weights.stocks < 0.005 ? 'Ohne Aktien' : `${percent(m.weights.stocks)} Aktien`);

export function rowsOf(v: MixesView): MixRow[] {
  const [growth, fall] = [Math.max(...v.mixes.map((m) => m.growth)), Math.max(...v.mixes.map((m) => m.fall))];
  return v.mixes.map((m) => {
    const parts = CLASSES.map((c) => ({ label: c.label, color: c.color, share: m.weights[c.id] })).filter((p) => p.share > 0);
    return {
      id: String(Math.round(m.weights.stocks * 100)), name: nameOf(m), parts, text: parts.map((p) => `${percent(p.share)} ${p.label}`).join(', '),
      growth: percent(m.growth, 1), growthWidth: (Math.max(0, m.growth) / growth) * 100, fall: m.fall < 0.005 ? '0 %' : `−${percent(m.fall)}`, fallWidth: (m.fall / fall) * 100,
      losses: m.losses.map(often), better: percent(m.oneOff.better), worstNow: percent(m.oneOff.worstNow), worstSplit: percent(m.oneOff.worstSplit),
    };
  });
}

const DAY = 86_400_000;
/** Tage zwischen Beginn und jedem Monatsende; das Diagramm rechnet in Tagen. */
function daysOf(from: string, count: number): number[] {
  const [y, m, d] = from.split('-').map(Number);
  return Array.from({ length: count }, (_, i) => Math.round((Date.UTC(y, m - 1 + i, d) - Date.UTC(y, m - 1, d)) / DAY));
}

/** Verlauf aller Mischungen, zwischen den Monatsenden gerade verbunden. */
export function linesOf(v: MixesView): { name: string; color: string; values: number[] }[] {
  const days = daysOf(v.from, v.mixes[0].path.length);
  return v.mixes.map((m, n) => {
    const values: number[] = [m.path[0]];
    for (let i = 1; i < days.length; i++) for (let d = days[i - 1] + 1; d <= days[i]; d++) values.push(m.path[i - 1] + ((m.path[i] - m.path[i - 1]) * (d - days[i - 1])) / (days[i] - days[i - 1]));
    return { name: nameOf(m), color: LINES[n % LINES.length], values };
  });
}
