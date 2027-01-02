import { AssetChart, ChartKind, ChartPattern, ChartStudy, ChartSummary, ChartView, MissingFrame, PatternId, PatternState, StudyRow, TimeframeId, Trend, TrendState, TurnSign, TurnZone, Verdict } from '../../core/api/chart-api';
import { PriceUnit, formatNumber, priceIn } from '../../core/charts/scales';

/** Namen und Deutungen der Chartanalyse. Reine Funktionen. */

export const TIMEFRAMES: { id: TimeframeId; name: string; long: string }[] = [
  { id: '1h', name: '1H', long: '1 Stunde' }, { id: '4h', name: '4H', long: '4 Stunden' }, { id: '1d', name: '1D', long: '1 Tag' }, { id: '1w', name: '1W', long: '1 Woche' },
];
export const timeframeName = (id: TimeframeId): string => TIMEFRAMES.find((t) => t.id === id)!.long;

export const PATTERNS: Record<PatternId, { name: string; about: string }> = {
  DoubleTop: { name: 'Double Top', about: 'Zwei etwa gleich hohe Hochs. Gilt erst, wenn der Kurs unter das Tief dazwischen schließt.' },
  DoubleBottom: { name: 'Double Bottom', about: 'Zwei etwa gleich tiefe Tiefs. Gilt erst, wenn der Kurs über das Hoch dazwischen schließt.' },
  TripleTop: { name: 'Triple Top', about: 'Drei gleich hohe Hochs, danach Schluss unter den Tiefs dazwischen.' },
  TripleBottom: { name: 'Triple Bottom', about: 'Drei gleich tiefe Tiefs, danach Schluss über den Hochs dazwischen.' },
  HeadAndShoulders: { name: 'Head & Shoulders', about: 'Drei Hochs, das mittlere am höchsten. Gilt mit einem Schluss unter der Linie durch die Tiefs.' },
  InverseHeadAndShoulders: { name: 'Inverse Head & Shoulders', about: 'Drei Tiefs, das mittlere am tiefsten. Gilt mit einem Schluss über der Linie durch die Hochs.' },
  RoundingTop: { name: 'Rounding Top', about: 'Der Kurs beschreibt einen flachen Bogen und fällt unter dessen Rand.' },
  RoundingBottom: { name: 'Rounding Bottom', about: 'Der Kurs beschreibt eine Schüssel und steigt über deren Rand.' },
  BearishDiamond: { name: 'Bearish Diamond', about: 'Nach einem Anstieg laufen Hochs und Tiefs erst auseinander, dann zusammen; Ausbruch nach unten.' },
  BullishDiamond: { name: 'Bullish Diamond', about: 'Nach einem Rückgang laufen Hochs und Tiefs erst auseinander, dann zusammen; Ausbruch nach oben.' },
  AscendingTriangle: { name: 'Ascending Triangle', about: 'Gleich hohe Hochs, steigende Tiefs. Erwartet wird ein Ausbruch nach oben.' },
  DescendingTriangle: { name: 'Descending Triangle', about: 'Gleich tiefe Tiefs, fallende Hochs. Erwartet wird ein Ausbruch nach unten.' },
  SymmetricTriangle: { name: 'Symmetrical Triangle', about: 'Fallende Hochs und steigende Tiefs laufen zusammen. Es zählt die Richtung des Ausbruchs.' },
  ExpandingTriangle: { name: 'Expanding Triangle', about: 'Steigende Hochs und fallende Tiefs laufen auseinander. Es zählt die Richtung des Ausbruchs.' },
  RisingWedge: { name: 'Rising Wedge', about: 'Hochs und Tiefs steigen, die Linien laufen zusammen. Erwartet wird ein Bruch nach unten.' },
  FallingWedge: { name: 'Falling Wedge', about: 'Hochs und Tiefs fallen, die Linien laufen zusammen. Erwartet wird ein Ausbruch nach oben.' },
  Rectangle: { name: 'Rectangle', about: 'Der Kurs pendelt zwischen zwei waagerechten Linien. Es zählt die Richtung des Ausbruchs.' },
  BullishFlag: { name: 'Bull Flag', about: 'Steiler Anstieg, dann ein kleiner fallender Kanal; Ausbruch nach oben.' },
  BearishFlag: { name: 'Bear Flag', about: 'Steiler Rückgang, dann ein kleiner steigender Kanal; Ausbruch nach unten.' },
  BullishPennant: { name: 'Bullish Pennant', about: 'Steiler Anstieg, dann ein kleines Dreieck; Ausbruch nach oben.' },
  BearishPennant: { name: 'Bearish Pennant', about: 'Steiler Rückgang, dann ein kleines Dreieck; Ausbruch nach unten.' },
  CupAndHandle: { name: 'Cup & Handle', about: 'Eine Schüssel mit kleinem Rücksetzer am rechten Rand; Ausbruch darüber.' },
  InverseCupAndHandle: { name: 'Inverse Cup & Handle', about: 'Ein Bogen mit kleiner Erholung am rechten Rand; Bruch darunter.' },
  BullishBat: { name: 'Bullish Bat', about: 'Fünf Punkte in festen Verhältnissen; der letzte liegt bei 88,6 % der ersten Bewegung.' },
  BearishBat: { name: 'Bearish Bat', about: 'Der gespiegelte Bat: fünf Punkte in festen Verhältnissen, erwartet wird ein Rückgang.' },
  BullishAbcd: { name: 'Bullish AB=CD', about: 'Zwei gleich lange Abwärtsbewegungen mit einer Erholung dazwischen.' },
  BearishAbcd: { name: 'Bearish AB=CD', about: 'Zwei gleich lange Aufwärtsbewegungen mit einem Rücksetzer dazwischen.' },
  BullishThreeDrives: { name: 'Bullish Three Drives', about: 'Drei Schübe nach unten in ähnlichen Verhältnissen.' },
  BearishThreeDrives: { name: 'Bearish Three Drives', about: 'Drei Schübe nach oben in ähnlichen Verhältnissen.' },
  Hammer: { name: 'Hammer', about: 'Nach einem Rückgang: kleiner Körper oben, langer Docht nach unten.' },
  HangingMan: { name: 'Hanging Man', about: 'Sieht aus wie ein Hammer, steht aber nach einem Anstieg.' },
  InvertedHammer: { name: 'Inverted Hammer', about: 'Nach einem Rückgang: kleiner Körper unten, langer Docht nach oben.' },
  ShootingStar: { name: 'Shooting Star', about: 'Nach einem Anstieg: kleiner Körper unten, langer Docht nach oben.' },
  BullishEngulfing: { name: 'Bullish Engulfing', about: 'Eine steigende Kerze umschließt die fallende davor.' },
  BearishEngulfing: { name: 'Bearish Engulfing', about: 'Eine fallende Kerze umschließt die steigende davor.' },
  MorningStar: { name: 'Morning Star', about: 'Große fallende, kleine, große steigende Kerze nach einem Rückgang.' },
  EveningStar: { name: 'Evening Star', about: 'Große steigende, kleine, große fallende Kerze nach einem Anstieg.' },
  ThreeWhiteSoldiers: { name: 'Three White Soldiers', about: 'Drei kräftige steigende Kerzen nach einem Rückgang.' },
  ThreeBlackCrows: { name: 'Three Black Crows', about: 'Drei kräftige fallende Kerzen nach einem Anstieg.' },
  Doji: { name: 'Doji', about: 'Eröffnung und Schluss fast gleich: Käufer und Verkäufer halten sich die Waage.' },
  SpinningTop: { name: 'Spinning Top', about: 'Kleiner Körper mit Dochten auf beiden Seiten: Unentschlossenheit.' },
  SupportTest: { name: 'Support Test', about: 'Der Kurs kommt an eine mehrfach gehaltene Unterstützung zurück und schließt darüber.' },
  ResistanceTest: { name: 'Resistance Test', about: 'Der Kurs kommt an einen mehrfach gehaltenen Widerstand und schließt darunter.' },
  GoldenCross: { name: 'Golden Cross', about: 'Der Durchschnitt von 50 Kerzen steigt über den von 200.' },
  DeathCross: { name: 'Death Cross', about: 'Der Durchschnitt von 50 Kerzen fällt unter den von 200.' },
  BottomZone: { name: 'Bottom Zone', about: 'Mindestens vier von sechs Anzeichen für einen Boden zugleich.' },
  TopZone: { name: 'Top Zone', about: 'Mindestens vier von sechs Anzeichen für ein Hoch zugleich.' },
};

export const SIGNS: { id: TurnSign; name: string; bottom: string; top: string }[] = [
  { id: 'Stretched', name: 'Überdehnt', bottom: 'Kurs am unteren Rand der letzten 100 Kerzen, nach einer großen Bewegung', top: 'Kurs am oberen Rand der letzten 100 Kerzen, nach einer großen Bewegung' },
  { id: 'Momentum', name: 'Momentum dreht', bottom: 'RSI unter 30, oder neues Tief bei schon steigendem RSI', top: 'RSI über 70, oder neues Hoch bei schon fallendem RSI' },
  { id: 'Volume', name: 'Volumenspitze', bottom: 'Umsatz mindestens doppelt so hoch wie üblich', top: 'Umsatz mindestens doppelt so hoch wie üblich' },
  { id: 'Rejection', name: 'Lange Dochte', bottom: 'Tiefe Kurse wurden sofort wieder gekauft', top: 'Hohe Kurse wurden sofort wieder verkauft' },
  { id: 'Stalled', name: 'Kein neues Extrem', bottom: 'Seit fünf Kerzen kein neues Tief', top: 'Seit fünf Kerzen kein neues Hoch' },
  { id: 'Level', name: 'Bekannter Kurs', bottom: 'Hier drehte der Kurs schon mindestens dreimal', top: 'Hier drehte der Kurs schon mindestens dreimal' },
];
/** So viele Anzeichen braucht eine Zone. */
export const NEEDED = 4;

export const TRENDS: Record<TrendState, { name: string; icon: string; about: string }> = {
  Up: { name: 'Aufwärtstrend', icon: 'trending_up', about: 'Hochs und Tiefs steigen' },
  Down: { name: 'Abwärtstrend', icon: 'trending_down', about: 'Hochs und Tiefs fallen' },
  Mixed: { name: 'Kein Trend', icon: 'trending_flat', about: 'Hochs und Tiefs ohne klare Folge' },
};

export function trendReading(t: Trend, unit: PriceUnit = 'usd'): string {
  const formatPrice = priceIn(unit);
  if (t.breakAt === null) return 'Hochs und Tiefs folgen gerade keiner klaren Richtung.';
  const up = t.state === 'Up';
  const base = up ? 'Hochs und Tiefs steigen (Higher Highs, Higher Lows).' : 'Hochs und Tiefs fallen (Lower Highs, Lower Lows).';
  return t.broken
    ? `${base} Der letzte Schlusskurs liegt aber schon ${up ? 'unter' : 'über'} ${formatPrice(t.breakAt)}; der Trend ist damit gebrochen.`
    : `${base} Der Trend gilt, bis der Kurs ${up ? 'unter' : 'über'} ${formatPrice(t.breakAt)} schließt.`;
}

export const STATES: Record<PatternState, string> = { Forming: 'In Bildung', Active: 'Läuft', Target: 'Ziel erreicht', Stopped: 'Gescheitert', Expired: 'Abgelaufen' };

export const VERDICTS: Record<Verdict, { name: string; about: string }> = {
  better: { name: 'Vorteil belegt', about: 'Klarer, beständiger Vorsprung in der Rückrechnung' },
  hint: { name: 'Vorteil möglich', about: 'Vorsprung sichtbar, kann aber noch Zufall sein' },
  chance: { name: 'Vorteil nicht belegt', about: 'Kein belastbarer Unterschied zu beliebigen Einstiegen' },
  worse: { name: 'Nachteil belegt', about: 'Trat klar seltener ein als bei beliebigen Einstiegen' },
  few: { name: 'Zu wenige Fälle', about: 'Weniger als 30 frühere Fälle' },
};

export const studyRow = (study: ChartStudy | null, timeframe: TimeframeId, id: PatternId, up: boolean | null): StudyRow | null =>
  (up === null ? null : study?.rows.find((r) => r.timeframe === timeframe && r.id === id && r.up === up)) ?? null;

/** „31 % (sonst 27 %)“ */
export function hitRate(r: StudyRow | null): string {
  return !r || r.cases === 0 ? '–' : `${formatNumber((r.right / r.cases) * 100)}\u00a0% (sonst ${formatNumber(r.usual * 100)}\u00a0%)`;
}

/** Erkennt dasselbe Muster nach einem Nachladen wieder. */
export const patternKey = (p: ChartPattern): string => `${p.id}|${p.up}|${p.outline[0]?.[0]?.price ?? 0}|${p.trigger}`;

/** Diese Muster haben keine Ausbruchslinie, sie sagen eine Wende am letzten Punkt voraus. */
const TURNS: PatternId[] = ['BullishBat', 'BearishBat', 'BullishAbcd', 'BearishAbcd', 'BullishThreeDrives', 'BearishThreeDrives'];

export const isOpen = (p: ChartPattern): boolean => p.state === 'Forming' || p.state === 'Active';

/** Was als Nächstes zählt, in einem Satz. */
export function patternReading(p: ChartPattern, unit: PriceUnit = 'usd'): string {
  const formatPrice = priceIn(unit);
  const price = formatPrice(p.trigger);
  if (p.state === 'Forming') {
    if (p.up === null) return `Noch offen. Ein Schlusskurs außerhalb der Linien bestätigt das Muster.`;
    return `Noch nicht bestätigt. Es zählt erst mit einem Schlusskurs ${p.up ? 'über' : 'unter'} ${price}.`;
  }
  const goal = p.target === null ? '' : ` Ziel ${formatPrice(p.target)}`;
  const stop = p.stop === null ? '' : `, hinfällig ${p.up ? 'unter' : 'über'} ${formatPrice(p.stop)}`;
  const start = TURNS.includes(p.id) ? `Wende ${p.up ? 'nach oben' : 'nach unten'} ab` : `Ausbruch ${p.up ? 'nach oben' : 'nach unten'} bei`;
  return { Active: `${start} ${price}.${goal}${stop}.`, Target: `Das Ziel${p.target === null ? '' : ` ${formatPrice(p.target)}`} wurde erreicht.`,
    Stopped: `Der Kurs lief in die Gegenrichtung, das Muster ist gescheitert.`, Expired: 'Weder Ziel noch Stopp wurden in der üblichen Zeit erreicht.' }[p.state];
}

export function zoneReading(z: TurnZone, unit: PriceUnit = 'usd'): string {
  const formatPrice = priceIn(unit);
  const range = `${formatPrice(z.low)} bis ${formatPrice(z.high)}`;
  if (z.broken !== null) return `${range}: gebrochen`;
  return `${range}: ${z.confirmed === null ? 'noch nicht bestätigt' : 'bestätigt'}`;
}

/** Fasst alle Zeitebenen zusammen: Wo zeichnet sich ein Boden oder ein Hoch ab? */
export function turnSummary(list: ChartSummary[]): string {
  const names = (pick: (s: ChartSummary) => boolean) => list.filter(pick).map((s) => timeframeName(s.timeframe)).join(' und ');
  const side = (isTop: boolean) => names((s) => (isTop ? s.topZone : s.bottomZone) !== null);
  const [bottom, top] = [side(false), side(true)];
  if (!bottom && !top) return 'Auf keiner Zeitebene kommen gerade genug Anzeichen für einen Boden oder ein Hoch zusammen.';
  const parts = [bottom && `eine mögliche Bodenzone auf ${bottom}`, top && `eine mögliche Top-Zone auf ${top}`].filter(Boolean).join(', ');
  return `Gerade gibt es ${parts}. Das heißt: Hier kann der Kurs drehen, sicher ist es nicht.`;
}

/** Wie oft Zonen dieser Zeitebene hielten. */
export function zoneRecord(study: ChartStudy | null, timeframe: TimeframeId, isTop: boolean): string {
  const z = study?.zones.find((x) => x.timeframe === timeframe && x.isTop === isTop);
  if (!z || z.zones < 30) return 'Zu wenige frühere Zonen für eine Trefferquote.';
  return `Von ${formatNumber(z.zones)} früheren ${isTop ? 'Top-Zonen' : 'Bodenzonen'} hielten ${formatNumber(z.held * 100)}\u00a0% mindestens 60 Kerzen, an beliebigen Stellen waren es ${formatNumber(z.usualHeld * 100)}\u00a0%. `
    + `${z.caught} von ${z.turns} großen ${isTop ? 'Hochs' : 'Tiefs'} lagen in einer solchen Zone.`;
}

/** Stelle der letzten fertigen Kerze; eine laufende ist noch nicht ausgewertet. */
export const lastClosed = (v: ChartView): number => v.candles.close.length - (v.running ? 2 : 1);

/** Welche Werte die Rückrechnung einer Klasse umfasst. */
export const STUDIED: Record<ChartKind, (count: number) => string> = {
  coins: (n) => `${n} großen Coins`, stocks: (n) => `${n} Aktienmärkten`, commodities: (n) => `${n} Rohstoffen`, equities: (n) => `${n} großen US-Aktien`,
};

/** „Für Kerzen zu 1 Woche gibt es erst 38 von 150 nötigen Kerzen.“ */
export const missingReading = (m: MissingFrame): string => `Für Kerzen zu ${timeframeName(m.timeframe)} gibt es erst ${m.candles} von ${m.needed} nötigen Kerzen.`;

/** Warum es keinen Kerzenchart gibt. */
export function gapReading(chart: Pick<AssetChart, 'gap' | 'candles' | 'needed'>, kind: ChartKind, timeframe: TimeframeId): string {
  if (chart.gap === 'TooFew') return `${missingReading({ timeframe, candles: chart.candles, needed: chart.needed })} Der Kontrakt wird noch nicht lange genug gehandelt.`;
  if (chart.gap === 'Mismatch') return 'Der Kontrakt mit diesem Kürzel passt nicht zum Kurs der Aktie. Die App zeigt lieber keinen Chart als einen falschen.';
  const what = { coins: 'diesen Coin', stocks: 'diesen Markt', commodities: 'diesen Rohstoff', equities: 'diese Aktie' }[kind];
  return `Einen Kerzenchart gibt es hier nicht: Frei zugänglich sind nur Schlusskurse. Eröffnung, Hoch und Tief kennt die App nur aus Terminkontrakten bei OKX, und dort gibt es keinen auf ${what}.`;
}
