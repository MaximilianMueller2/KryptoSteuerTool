import { AssetHorizon, AssetOutlookView, OutlookRange } from '../../core/api/outlook-api';
import type { ClassId } from '../../core/navigation/areas';
import { formatMonth, formatNumber } from '../../core/charts/scales';
import { BuyModel } from '../market/buy-zones/buy-model';
import { Amounts, chance, horizonName, longChance, move } from '../market/forecast-readings';
import { Tile } from '../market/glance-tiles/glance-tiles';
import { PriceRange } from '../market/price-ranges/price-ranges';

/** Deutungen der Kursprognose für Aktien und Rohstoffe. Reine Funktionen. */

const daysOf = (months: number): number => (months < 12 ? months * 30 : (months / 12) * 365);
export const spanName = (months: number, dative = true): string => horizonName(daysOf(months), dative);
/** „+9 %“, 0,09 = 9 % höher. */
export const change = (v: number): string => move(1 + v, 1);

export const isShown = (h: AssetHorizon): h is AssetHorizon & { range: OutlookRange } => h.state === 'Shown' && h.range !== null;

/** Die Rechnung der App mit der Korrektur der KI, wo es eine gibt; alles andere bleibt, wie es ist. */
export const withAi = (v: AssetOutlookView): AssetOutlookView => ({ ...v, outlook: { ...v.outlook, horizons: v.outlook.horizons.map((h) => v.ai?.horizons?.find((a) => a.months === h.months) ?? h) } });

/** Zeiträume, die eine KI prüfen darf: verlässliche bis zu einem Jahr. */
export const canAsk = (v: AssetOutlookView): boolean => v.outlook.horizons.some((h) => isShown(h) && h.months <= 12);

/** Zeitraum, für den die Kacheln sprechen: ein Jahr, sonst der längste kürzere, der sich als verlässlich erwies. */
export const mainHorizon = (v: AssetOutlookView): (AssetHorizon & { range: OutlookRange }) | null => v.outlook.horizons.filter(isShown).filter((h) => h.months <= 12).at(-1) ?? null;

/** Von wann der Kurs ist, von dem aus gerechnet wird. */
export const originOf = (v: { monthly: boolean; outlook: { day: string } }): string => (v.monthly ? `Mittel im ${formatMonth(v.outlook.day)}` : `Schlusskurs vom ${v.outlook.day.split('-').reverse().join('.')}`);

/** Echte Preise auf drei Stellen gerundet; bei Fonds, deren Anteilspreis nichts sagt, der Abstand zu heute. */
export function amountsOf(v: AssetOutlookView): Amounts {
  const from = `Gerechnet ab dem ${originOf(v)}`;
  if (v.unit === null) {
    const to = (p: number) => move(p, v.price);
    return { price: to, span: (low, high) => `${to(low)} bis ${to(high)}`, zone: (low, high) => (low === null ? `${to(high)} und tiefer` : `${to(low)} bis ${to(high)}`), now: '', note: `${from}. Prozente zeigen den Abstand dazu, Ausschüttungen sind eingerechnet.` };
  }
  const sign = v.currency === 'EUR' ? '€' : '$';
  const plain = (p: number) => {
    const step = 10 ** (Math.floor(Math.log10(Math.abs(p) || 1)) - 2);
    return formatNumber(Math.round(p / step) * step, p >= 100 ? 0 : 2);
  };
  const price = (p: number) => `${plain(p)}\u00a0${sign}`;
  const span = (low: number, high: number) => `${plain(low)} – ${price(high)}`;
  return { price, span, zone: (low, high) => (low === null ? `unter ${price(high)}` : span(low, high)), now: price(v.price), note: `${from}. Preise je ${v.unit}.` };
}

export const rangesOf = (v: AssetOutlookView): PriceRange[] =>
  v.outlook.horizons.filter(isShown).map(({ months, range: r }) => ({ days: daysOf(months), prices: [r.low, r.lowMid, r.mid, r.highMid, r.high].map((c) => v.price * (1 + c)) as PriceRange['prices'], up: r.up }));

/** Zeiträume, die nicht gezeigt werden, und warum. */
export function hiddenReading(v: AssetOutlookView): string {
  const names = (state: string) => v.outlook.horizons.filter((h) => h.state === state).map((h) => spanName(h.months, false));
  const list = (all: string[]) => (all.length > 1 ? `${all.slice(0, -1).join(', ')} und ${all.at(-1)}` : all[0]);
  const [unsure, thin] = [names('Unsure'), names('Thin')];
  if (thin.length === v.outlook.horizons.length) return 'Die Kursgeschichte ist noch für jeden Zeitraum zu kurz.';
  return [unsure.length ? `Für ${list(unsure)} trafen die Spannen früher nicht verlässlich genug.` : '', thin.length ? `Für ${list(thin)} reicht die Geschichte nicht.` : ''].filter(Boolean).join(' ');
}

export function buyOf(v: AssetOutlookView): BuyModel | null {
  if (!v.buy) return null;
  const dips = v.outlook.dips;
  const mean = (pick: (d: (typeof dips)[number]) => number) => dips.reduce((sum, d) => sum + pick(d), 0) / dips.length;
  return {
    name: v.name, price: v.price, buy: v.buy, amounts: amountsOf(v), high: null, lows: dips.map((d) => ({ days: daysOf(d.months), prices: [d.half, d.quarter, d.tenth].map((c) => v.price * (1 + c)) })),
    hits: dips.length ? [mean((d) => d.hitHalf), mean((d) => d.hitQuarter), mean((d) => d.hitTenth)] : null,
    limits: 'Es gab nur wenige solcher Phasen, und viele fielen in dieselben Krisen. Das ist eine Orientierung, keine Anlageempfehlung.',
  };
}

/** Wie unruhig der Kurs gerade ist, verglichen mit sonst. */
export function swingReading(v: AssetOutlookView): { name: string; about: string } | null {
  const { swing, usualSwing } = v.outlook;
  if (!swing || !usualSwing) return null;
  const ratio = swing / usualSwing;
  const name = ratio > 1.25 ? 'unruhig' : ratio < 0.8 ? 'ruhig' : 'wie üblich';
  const effect = ratio > 1.25 ? 'die nahen Spannen sind breiter' : ratio < 0.8 ? 'die nahen Spannen sind enger' : 'die Spannen haben die übliche Breite';
  return { name, about: `Schwankung zuletzt ${formatNumber(swing * 100)} %, sonst ${formatNumber(usualSwing * 100)} % im Jahr; ${effect}` };
}

export function tilesOf(v: AssetOutlookView): Tile[] {
  const [main, swing, amounts, buy] = [mainHorizon(v), swingReading(v), amountsOf(v), v.buy];
  const when = main ? spanName(main.months) : '';
  const tiles: (Tile | null | false)[] = [
    main && { view: 'spannen', title: `In ${when === '1 Jahr' ? 'einem Jahr' : when}`, value: longChance(main.range.up), about: `Chance auf mehr als heute, Mitte der Prognose ${change(main.range.mid)}`, bar: main.range.up },
    main && { id: 'span', view: 'spannen', title: 'Weiter Bereich', value: `${change(main.range.low)} bis ${change(main.range.high)}`, about: `Darin liegt der Kurs in ${when} mit 80 % Chance` },
    !!buy && (buy.trust === 'None'
      ? { view: 'kaufen', title: 'Günstige Zone', value: 'keine verlässliche', about: 'Günstige Kurse fielen früher weiter' }
      : buy.zone >= 0
        ? { view: 'kaufen', title: 'Günstige Zone', value: `Zone ${buy.zone + 1} von ${buy.zones.length}`, about: 'Der Kurs ist gerade selten günstig' }
        : { view: 'kaufen', title: 'Nächste günstige Zone', value: `ab ${amounts.price(buy.zones[0].to)}`, about: amounts.now ? `${move(buy.zones[0].to, v.price)} bis dahin` : 'gegenüber heute' }),
    swing && { id: 'swing', view: 'gruende', title: 'Schwankung', value: swing.name, about: swing.about },
    !!main?.record && { view: 'bilanz', title: 'Traf früher zu', value: chance(main.record.inside), about: `So oft lag der Kurs nach ${when} im weiten Bereich; 80 % wären genau richtig`, bar: main.record.inside },
  ];
  return tiles.filter((t) => !!t);
}

/** Bei diesen Rohstoffen verdient ein Fonds oft weniger, als der Preis steigt: Er muss auslaufende Terminkontrakte ständig gegen neue tauschen. */
export const FUND_GAP: readonly string[] = ['Energie', 'Industriemetalle', 'Landwirtschaft'];

/** Mögliche Einflüsse mit dem Ergebnis der Rückrechnung; Belege in docs/21-kursprognose.md. Nach jeder neuen Messung anpassen. */
export interface TestedFactor { name: string; counts: boolean; about: string }
export const OIL_STOCKS = 'Öllager der USA';

export function factorsOf(kind: ClassId, monthly: boolean, id = ''): TestedFactor[] {
  const swing = { name: 'Schwankung', counts: true, about: 'Unruhige Zeiten machen die nahen Spannen breiter, ruhige enger. Auf Jahre zählt die übliche.' };
  const no = (name: string, about: string): TestedFactor => ({ name, counts: false, about });
  const rest = [no('12-Month Momentum', 'Ob es im letzten Jahr aufwärts ging, machte die Prognose nicht in beiden Zeiträumen genauer.'), no('200-Day MA', 'Kurs über oder unter dem Schnitt von 200 Tagen: kein verlässlicher Gewinn.'), no('Drawdown', 'Abstand zum bisherigen Hoch: kein verlässlicher Gewinn.')];
  if (kind === 'stocks') {
    return [
      { name: 'Anstieg aller Aktienmärkte', counts: true, about: 'Die Mitte steigt so, wie alle Märkte zusammen bisher stiegen. Der eigene Anstieg eines Landes traf schlechter: Wer jahrelang vorn lag, blieb es oft nicht.' }, swing,
      no('200-Week MA', 'Half erst in den letzten zehn Jahren. Davor machte er die Prognose für ein Jahr um 7 % schlechter.'), no('Schnitt von zehn Jahren', 'Half früher etwas, zuletzt nicht mehr.'), ...rest,
    ];
  }
  if (monthly) {
    return [swing, { name: '200-Week MA', counts: true, about: 'Weit über diesem Schnitt fiel der Preis danach eher, weit darunter stieg er. Das half in beiden Zeiträumen; es zählt nur zur Hälfte, weil es wenige getrennte Fälle gibt.' },
      no('Schnitt von zehn Jahren', 'Half ähnlich, misst aber fast dasselbe und zählt deshalb nicht doppelt.'), no('Anstieg über Jahre', 'Ein gemeinsamer Anstieg der Rohstoffpreise ist nicht belegt; die Mitte bleibt nahe am heutigen Preis.'), ...rest];
  }
  const stocks = id === 'oil' ? [{ name: OIL_STOCKS, counts: true, about: 'Waren die US-Lager für Rohöl, Diesel und Benzin mehr als 5 % voller als in der Jahreszeit üblich, stieg der Preis danach eher, sonst weniger. Knappheit steckt vermutlich schon im Preis. Das half in beiden Zeiträumen und zählt zur Hälfte, für sechs Monate bis zwei Jahre.' }]
    : id === 'gas' ? [no('Gaslager', 'Volle oder knappe Speicher in den USA machten die Prognose nur im späteren Zeitraum genauer.')] : [];
  return [swing, ...stocks, no('200-Week MA', 'Half bei Metallen und Ernten, bei Gold, Silber, Öl und Gas aber nicht.'), no('Anstieg über Jahre', 'Ein gemeinsamer Anstieg ist nicht belegt; die Mitte bleibt nahe am heutigen Preis. Gold stieg zuletzt deutlich stärker.'), ...rest];
}
