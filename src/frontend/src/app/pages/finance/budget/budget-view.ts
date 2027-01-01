import { BudgetView, CostMakeup, GoalState } from '../../../core/api/finance-api';

/** Volle Euro: Genauer ist eine Schätzung aus mehreren Monaten nicht. */
export const euros = (v: number): string => `${(Math.round(v) || 0).toLocaleString('de-DE').replace('-', '−')} €`;
const long = new Intl.DateTimeFormat('de-DE', { month: 'long', year: 'numeric', timeZone: 'UTC' });
export const monthOf = (day: string): string => long.format(new Date(`${day}T00:00:00Z`));

/** Ab hier fällt ein Unterschied auf: 2 % vom Einkommen, also 50 € bei 2.500 €. Ohne bekanntes Einkommen 50 €. */
export const noticeable = (income: number | null | undefined): number => (income && income > 0 ? Math.max(5, income * 0.02) : 50);

export interface BudgetPart { id: string; label: string; note: string; color: string; value: number; /** Breite im Balken in Prozent. */ width: number }

/** „etwa 2 Reisen und 1 Zahlung ab 200 € in 10 Monaten“. */
function seldomText(m: CostMakeup): string {
  const seldom = [m.trips ? `etwa ${m.trips === 1 ? '1 Reise' : m.trips + ' Reisen'}` : '', m.largeCount ? `${m.largeCount === 1 ? '1 Zahlung' : m.largeCount + ' Zahlungen'} ab ${euros(m.largeFrom)}` : ''].filter(Boolean).join(' und ');
  return seldom ? `${seldom} in ${m.months} Monaten, gleichmäßig verteilt` : 'gleichmäßig auf die Monate verteilt';
}

/** Wohin das Einkommen geht, die einzige Stelle mit dieser Aufteilung. Reicht es nicht, füllen die Kosten den Balken allein. Leer, solange die Kosten nicht bekannt sind. */
export function partsOf(b: BudgetView, saved = b.saving): BudgetPart[] {
  if (b.costs === null) return [];
  const free = Math.max(0, b.free ?? 0);
  const whole = b.costs + free;
  const kept = Math.max(0, Math.min(saved, free));
  return [
    { id: 'fixed', label: 'Feste Kosten', note: 'Verträge und Abos, Jährliches auf den Monat verteilt', color: 'var(--ks-c1)', value: b.fixed! },
    { id: 'everyday', label: 'Alltag', note: 'was du sonst üblicherweise ausgibst', color: 'var(--ks-c2)', value: b.makeup ? b.makeup.everyday : b.everyday! },
    { id: 'rare', label: 'Urlaub und Größeres', note: b.makeup ? seldomText(b.makeup) : 'gleichmäßig auf die Monate verteilt', color: 'var(--ks-c4)', value: b.makeup ? b.makeup.travel + b.makeup.large : b.rare! },
    { id: 'kept', label: 'Zurückgelegt', note: 'auf eigene Konten überwiesen und dort geblieben', color: 'var(--ks-c3)', value: kept },
    { id: 'free', label: 'Bleibt übrig', note: 'liegt noch auf deinem Konto', color: 'color-mix(in srgb, var(--ks-c3) 40%, var(--mat-sys-surface-container))', value: free - kept },
  ].filter((p) => p.value >= 0.5).map((p) => ({ ...p, width: whole > 0 ? (p.value / whole) * 100 : 0 }));
}

/** „4,9 Monate“; unter einem Monat in Wochen gerechnet klänge es genauer, als es ist. */
export const monthsText = (v: number): string => (v >= 60 ? 'über 5 Jahre' : v < 0.95 ? 'weniger als 1 Monat' : `${v.toLocaleString('de-DE', { maximumFractionDigits: v < 10 ? 1 : 0 })} ${v >= 0.95 && v < 1.05 ? 'Monat' : 'Monate'}`);

export interface GoalText { text: string; tone: 'ok' | 'warn' | null; chip: string | null }

export function goalText(g: GoalState, freeKnown: boolean): GoalText {
  const say = (text: string, tone: GoalText['tone'] = null, chip: string | null = null): GoalText => ({ text, tone, chip });
  if (g.done) return say('Das Geld ist da.', 'ok', 'Erreicht');
  if (g.missing === null) return say('Der Stand dieses Kontos ist gerade nicht bekannt.');
  if (g.overdue) return say(`Der Termin ${monthOf(g.goal.by!)} ist vorbei, es fehlen noch ${euros(g.missing)}.`, 'warn', 'Termin vorbei');
  if (g.perMonth !== null) {
    const text = `${euros(g.perMonth)} im Monat bis ${monthOf(g.goal.by!)}`;
    return g.fits === null ? say(text) : g.fits ? say(text, 'ok', 'Passt') : say(text, 'warn', 'Reicht bis dahin nicht');
  }
  if (g.reached) return say(`Etwa im ${monthOf(g.reached)}, wenn das freie Geld der Reihe nach verteilt wird.`);
  return say(freeKnown ? `Es fehlen ${euros(g.missing)}. Zurzeit bleibt dafür nichts übrig.` : `Es fehlen ${euros(g.missing)}.`);
}
