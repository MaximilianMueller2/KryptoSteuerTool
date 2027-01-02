import { AiAnalysis } from '../../core/api/ai-api';
import { AssetChart, AssetCharts, ChartPattern, ChartStudy, ChartSummary, ChartView, StudyRow, TurnZone } from '../../core/api/chart-api';
import { AiBlend, ClearSignal, ForecastView, GrindView, ModelId, OutlookModel, PriceBox, ScenarioStep, ScenarioView } from '../../core/api/forecast-api';
import { AssetStory, MarketAsset, MarketDriver, MarketSignal, MarketView, MarketWorld } from '../../core/api/market-api';

export const signalOf = (change: Partial<MarketSignal> = {}): MarketSignal => ({
  id: 'mvrv', area: 'valuation', name: 'MVRV', value: '1,05', scale: { position: 0.4, bad: '2,80', good: '1,20' }, reading: 'Der Kurs liegt nahe am Einstand.', tone: 1, why: 'Erklärung', evidence: { days: 90, upShare: 0.7, usualShare: 0.6, episodes: 9, stable: true }, ...change,
});

export const assetOf = (change: Partial<MarketAsset> = {}): MarketAsset => ({
  id: 'gold', name: 'Gold', note: 'Fonds mit Goldbarren', symbol: null, series: 'iau-nav', day: '2026-12-26', month: 5.1, quarter: -14.5, year: -18.9, average: -11, tone: -1, scale: { position: -1, bad: '−2,0 %', good: '+2,0 %' }, spark: [100, 90, 80],
  group: null, monthly: false, currency: 'USD', price: null, unit: null, high: -25.2, euro: null, ...change,
});
/** Aktienmarkt oder Rohstoff, wie er in seiner Marktlage steht: in Euro und mit Gruppe. */
export const euroAsset = (change: Partial<MarketAsset> = {}): MarketAsset => {
  const a = assetOf({ series: null, currency: 'EUR', group: 'Edelmetalle', ...change });
  return { ...a, euro: { month: a.month, quarter: a.quarter, year: a.year } };
};
const worldSignal = (id: string, position: number, name: string) => signalOf({ id, area: 'og', name, tone: Math.sign(position) as -1 | 0 | 1, scale: { position, bad: '1', good: '2' }, evidence: null });
/** Treiber ohne Daten; Tests geben mit, was sie brauchen. */
export const driverOf = (change: Partial<MarketDriver> = {}): MarketDriver => ({ id: 'economy', name: 'Konjunktur', position: null, signals: [], missing: [], ...change });
/** Japan: Der Kurs steigt, der Yen kostet einen Teil davon. */
export const storyOf = (change: Partial<AssetStory> = {}): AssetStory => ({
  id: 'japan', name: 'Japan', class: 'Stocks', currency: 'JPY', payouts: true,
  splits: [
    { period: 'month', from: '2026-11-24', to: '2026-12-24', total: 6.75, rate: 0.68, parts: [{ id: 'price', points: 5.62 }, { id: 'payout', points: 0.42 }, { id: 'currency', points: 0.71 }] },
    { period: 'year', from: '2025-12-24', to: '2026-12-24', total: 10, rate: -20, parts: [{ id: 'price', points: 30.3 }, { id: 'payout', points: 2 }, { id: 'currency', points: -22.3 }] },
  ],
  composition: { day: '2026-12-24', count: 162, effective: 66.8, top: 29.6, largest: [{ name: 'Toyota Motor', weight: 4.3 }, { name: 'Hitachi', weight: 3.3 }], sectors: [{ name: 'Industrie', weight: 24.8 }], countries: [] },
  figuresOf: null, figures: [{ id: 'li', month: '2026-11-01', value: 100.1, change: -0.1, months: [100, 100.2, 100.1] }, { id: 'cp', month: '2026-11-01', value: 2.5, change: 1, months: [1.5, 2, 2.5] }],
  dividend: { yield: 4.34, rank: 97 }, tie: 0.77, stock: null,
  profile: { id: 'japan', what: 'Autos und Banken.', now: 'Der Leitzins steigt.', helps: ['Ein schwacher Yen'], hurts: ['Ein starker Yen', 'Teure Energie'], hold: null, sources: [{ title: 'OECD', url: 'https://www.oecd.org/' }], asOf: '2026-12-28' },
  ...change,
});
/** Bitcoin gemischt, OG-Coins fallen, Altcoins ohne Daten, Aktien steigen, Rohstoffe fallen. */
export const worldsOf = (): MarketWorld[] => [
  { id: 'bitcoin', score: 0.05, index: assetOf({ id: 'bitcoin', name: 'Bitcoin', symbol: 'BTC', series: 'btc-usd', month: -16.7, tone: -1 }), assets: [], signals: [], missing: [], drivers: [] },
  { id: 'og', score: -0.9, index: assetOf({ id: 'og', name: 'Ältere Coins', series: 'og-index', month: -7.2 }), assets: [assetOf({ id: 'eth', name: 'Ethereum', symbol: 'ETH', series: null }), assetOf({ id: 'xrp', name: 'XRP', symbol: 'XRP', series: null, average: 3, tone: 0 })], signals: [worldSignal('ahead', -0.3, 'Vorsprung vor Bitcoin'), worldSignal('parked', -1, 'Geparktes Geld')], missing: [], drivers: [] },
  { id: 'alts', score: null, index: null, assets: [], signals: [], missing: [], drivers: [] },
  {
    id: 'stocks', score: 0.6, signals: [], missing: ['Nasdaq 100'], drivers: [driverOf()], index: euroAsset({ id: 'world', name: 'Aktien weltweit', group: null, month: 2.7, average: 4, tone: 1 }),
    assets: [euroAsset({ id: 'us', name: 'USA', group: 'Nordamerika', month: 3, average: 5, tone: 1, unit: 'Punkte' }), euroAsset({ id: 'japan', name: 'Japan', group: 'Asien und Pazifik', month: -0.6, average: 1, tone: 0 }), euroAsset({ id: 'china', name: 'China', group: 'Asien und Pazifik', month: -4, average: -3, tone: -1 })],
  },
  {
    id: 'commodities', score: -0.4, signals: [], missing: [], drivers: [driverOf({ id: 'money', name: 'Dollar und Zinsen', missing: ['Dollar', 'Realzins'] })], index: euroAsset({ id: 'goods', name: 'Rohstoffe gesamt', group: null, month: -1.2 }),
    assets: [euroAsset({ unit: 'Unze' }), euroAsset({ id: 'copper', name: 'Kupfer', group: 'Industriemetalle', month: null, monthly: true, day: '2026-11-01', price: 11304.4, unit: 'Tonne' })],
  },
];

/** Kleiner, vollständiger Stand für Tests. */
export const marketView = (change: Partial<MarketView> = {}): MarketView => ({
  start: '2000-01-01',
  series: { 'btc-mvrv': { days: [9000, 9001, 9002], values: [1, 1.1, 1.2] }, 'fred-USREC': { days: [0, 31, 60, 91], values: [0, 1, 1, 0] } },
  signals: [signalOf(), signalOf({ id: 'debt', area: 'economy', name: 'Schulden', tone: null, scale: null, evidence: null }), signalOf({ id: 'vix', area: 'stocks', name: 'VIX', tone: -1, scale: { position: -0.5, bad: '25', good: '16' } })],
  treasuries: { total: 1000, holders: [{ name: 'Groß', country: 'US', bitcoin: 500 }, { name: 'Klein', country: 'DE', bitcoin: 50 }] },
  news: [{ title: 'Fed holds rates', url: 'https://a.example/1', source: 'a.example', atUtc: '2026-12-26T10:00:00Z' }],
  sources: [{ id: 'btc-onchain', provider: 'Coin Metrics (Community)', website: 'https://coinmetrics.io/', checkedAtUtc: '2026-12-26T12:00:00Z', error: null }],
  refreshing: false,
  holders: [
    { from: 10000, to: null, addresses: 93, addressesBefore: 94, bitcoin: 3000000, bitcoinBefore: 2900000 }, { from: 1, to: 10000, addresses: 1000, addressesBefore: 1000, bitcoin: 6000000, bitcoinBefore: 6000000 },
    { from: 0.01, to: 1, addresses: 9000, addressesBefore: 8900, bitcoin: 1000000, bitcoinBefore: 990000 }, { from: 0, to: 0.01, addresses: 89907, addressesBefore: 90000, bitcoin: null, bitcoinBefore: null },
  ],
  extremes: [{ day: '2025-10-06', isTop: true }],
  halvings: ['2020-05-11', '2024-04-20'],
  worlds: worldsOf(),
  ...change,
});

const stepOf = (up: boolean, from: number, to: number, chance: number, label = '3'): ScenarioStep => ({ label, up, from, to, chance, early: '2024-03-01', middle: '2024-04-01', late: '2024-06-01' });
export const scenarioOf = (change: Partial<ScenarioView> = {}): ScenarioView => ({
  id: 'months', days: 365, swing: 0.2, running: '3', up: true, open: 0.1, record: { cases: 70, named: 0.66, happened: 0.63 },
  points: [{ day: '2023-01-10', price: 100, isTop: false, label: '0' }, { day: '2023-02-10', price: 200, isTop: true, label: '1' }, { day: '2023-03-10', price: 140, isTop: false, label: '2' }],
  scenarios: [
    { kind: 'Count', chance: 0.62, limit: 140, steps: [stepOf(true, 240, 300, 0.62), { ...stepOf(false, 220, 200, 0.4, '4'), early: '2024-06-01', middle: '2024-07-01', late: '2024-08-01' }] },
    { kind: 'Broken', chance: 0.28, limit: 240, steps: [stepOf(false, 140, 120, 0.28, '')] },
  ], ...change,
});

/** Zwei Zeiträume reichen, um die Zuordnung zu prüfen. */
const modelOf = (id: ModelId, spread: number): OutlookModel => {
  const band = (factor: number) => Array.from({ length: 731 }, (_, i) => 200 * factor ** (i / 365));
  return {
    id, bands: { p10: band(1 / spread), p25: band(0.75), p50: band(1), p75: band(1.5), p90: band(spread) },
    horizons: [30, 365].map((days) => ({ days, upShare: 0.55, riseShare: 0.4, fallShare: 0.3, inside80: 0.82, inside50: 0.51, checks: 400 })).concat({ days: 730, upShare: 0.6, riseShare: 0.5, fallShare: 0.3, inside80: 0, inside50: 0, checks: 0 }),
    levels: [{ price: 500, factor: 2.5, isHigh: true, reached: [0, 0.09, 0.3] }, { price: 100, factor: 0.5, isHigh: false, reached: [0.001, 0.12, 0.2] }],
    drivers: id === 'cycle' ? [] : [{ id: 'valuation', score: 1.5, push: [0.002, 0.144, 0.2] }, { id: 'money', score: -0.6, push: [-0.01, -0.021, 0] }, { id: 'risk', score: 0, push: [0, 0, 0] }],
  };
};

/** Stand der KI-Korrektur, solange sie zählt. */
export const blendOf = (change: Partial<AiBlend> = {}): AiBlend => ({
  analysisId: 'a1', provider: 'gemini', createdAtUtc: '2027-01-20T09:00:00Z', state: 'Active', weight: 0.42, endsAtUtc: '2027-01-27T00:00:00Z', event: 'Fed-Sitzung', model: { ...modelOf('ai', 2.5), drivers: [{ id: 'ai', score: null, push: [0.02, 0.05, 0] }] }, ...change,
});

export const clearSignalOf = (change: Partial<ClearSignal> = {}): ClearSignal => ({
  id: 'realized-price', kind: 'Bottom', active: true, since: '2024-01-20', last: null, holds: true,
  eras: [{ from: 2012, phases: 3, upShare: 0.94, change: 1, usualUp: 0.77 }, { from: 2019, phases: 3, upShare: 1, change: 0.93, usualUp: 0.63 }], ...change,
});

export const grindOf = (change: Partial<GrindView> = {}): GrindView => ({
  phase: 'Bear', since: '2023-10-05', fromHigh: -0.52, next: { chance: 0.64, within: 730, coin: [-0.38, -0.28, -0.19], days: [50, 151, 238] },
  past: [
    { from: '2020-08-17', to: '2020-10-21', open: false, bitcoin: -0.18, coin: -0.4, coinAfter: -0.4 }, { from: '2021-01-08', to: '2021-02-08', open: false, bitcoin: -0.26, coin: -0.06, coinAfter: 1.47 },
    { from: '2023-04-14', to: '2023-06-23', open: false, bitcoin: -0.18, coin: -0.42, coinAfter: -0.31 },
  ], ...change,
});

/** Ein anderer Coin, der Bitcoins Zyklus folgt. */
export const coinView = (change: Partial<ForecastView> = {}): ForecastView => {
  const view = forecastView();
  const { cycle } = view.outlook;
  return { ...view, coin: { symbol: 'SOL', name: 'Solana' }, halvings: [], signals: null, grind: grindOf(), outlook: { ...view.outlook, beta: 1.4, models: [modelOf('lead', 2), modelOf('walk', 1.8)], cycle: { ...cycle!, next: cycle!.next.slice(0, 1), checks: [] } }, ...change };
};

export const forecastView = (change: Partial<ForecastView> = {}): ForecastView => ({
  coin: { symbol: 'BTC', name: 'Bitcoin' },
  since: '2010-07-18',
  start: '2023-01-01',
  closes: Array.from({ length: 400 }, () => 200),
  halvings: ['2020-05-11', '2024-04-20', '2028-04-20'],
  outlook: {
    day: '2024-02-04', price: 200, models: [modelOf('mix', 2), modelOf('cycle', 3), modelOf('walk', 1.8)],
    cycle: {
      current: { isTop: false, day: '2024-01-05', price: 150, holds: { mix: 0.62, cycle: 0.93, walk: 0.31 }, ahead: { isTop: false, from: '2024-02-10', middle: '2024-03-01', to: '2024-03-31', p10: 90, p25: 110, p50: 120, p75: 130, p90: 145 } },
      next: [
        { isTop: true, from: '2025-04-01', middle: '2025-08-25', to: '2026-01-25', p10: 400, p25: 500, p50: 600, p75: 700, p90: 900 },
        { isTop: false, from: '2026-03-29', middle: '2026-09-10', to: '2027-02-20', p10: 150, p25: 200, p50: 240, p75: 300, p90: 450 },
      ],
      checks: [{ isTop: true, day: '2023-06-08', expected: 480, actual: 500, open: false }, { isTop: false, day: '2024-01-05', expected: 130, actual: 150, open: true }],
    },
    comparison: { from: '2018-01-17', days: [365, 730], mix: [0.17, 0.21], cycle: [0.19, 0.24], walk: [0.2, 0.25], plain: [0.25, 0.28] },
    scenarios: [scenarioOf({ id: 'weeks', days: 120 }), scenarioOf()],
    dips: [{ days: 30, half: 190, quarter: 170, tenth: 150, hitHalf: 0.45, hitQuarter: 0.2, hitTenth: 0.08, checks: 160 }, { days: 90, half: 180, quarter: 150, tenth: 120, hitHalf: 0.41, hitQuarter: 0.24, hitTenth: 0.1, checks: 158 }],
  },
  signals: { signals: [
    clearSignalOf(), clearSignalOf({ id: 'puell-low', active: false, since: null, last: '2022-12-28' }), clearSignalOf({ id: 'lth-sopr' }),
    clearSignalOf({ id: 'rhodl', kind: 'Top', active: false, since: null, last: null, eras: [{ from: 2012, phases: 2, upShare: 0, change: -0.73, usualUp: 0.77 }, { from: 2019, phases: 1, upShare: 0.11, change: -0.08, usualUp: 0.63 }] }),
    clearSignalOf({ id: 'rotation', kind: 'Watch', active: false, since: null, last: '2023-10-09', holds: false, eras: [{ from: 2012, phases: 2, upShare: 0.98, change: 4.47, usualUp: 0.77 }, { from: 2019, phases: 4, upShare: 0.08, change: -0.28, usualUp: 0.63 }] }),
  ] },
  boxes: [
    ...[[190, 210, 1, '2024-01-03', null], [160, 190, 1, '2024-01-20', null], [120, 160, 0.21, null, 0.55]].map(([from, to, chance, touched, year]) => ({ isSell: false, from, to, chance, touched, year, start: '2023-12-01', end: '2024-03-31' }) as PriceBox),
    ...[[400, 500, 0.78], [500, 600, 0.59], [600, 700, 0.34]].map(([from, to, chance]) => ({ isSell: true, from, to, chance, touched: null, year: null, start: '2025-04-01', end: '2026-01-31' }) as PriceBox),
  ],
  buy: {
    mark: 'realized', markPrice: 190, trust: 'Good', zone: -1, since: '2014-01-01', usualUp: 0.66, usualGain: 0.58, past: { days: 466, phases: 4, upShare: 1, gain: 1.03 }, check: { days: 142, phases: 2, upShare: 1, gain: 1.31 },
    zones: [
      { from: 170, to: 180, rarity: 0.1, days: 229, phases: 4, upShare: 0.98, gain: 1.03, drop: -0.13, reached: [0.62, 0.79] }, { from: 160, to: 170, rarity: 0.05, days: 141, phases: 1, upShare: 1, gain: 1.24, drop: -0.08, reached: [0.37, 0.63] },
      { from: null, to: 160, rarity: 0.02, days: 0, phases: 0, upShare: 0, gain: 0, drop: 0, reached: [0.27, 0.55] },
    ],
    waiting: [{ years: 2, windows: 134, better: 0.37, median: -0.17 }, { years: 4, windows: 110, better: 0.03, median: -0.23 }],
  },
  ...change,
});

export const analysisOf = (change: Partial<AiAnalysis> = {}): AiAnalysis => ({
  id: 'a1', kind: 'crypto', createdAtUtc: '2026-12-26T18:00:00Z', provider: 'gemini', model: 'gemini-3.8-flash', day: '2026-12-26', price: 87_500, costUsd: 0.42, usage: { input: 50_000, output: 9_000, searches: 5 },
  report: {
    summary: 'Ruhige Lage.',
    scenarios: [
      { direction: 'up', probability: 40, reason: 'Zinsen sinken', trigger: 'Kurs über 95.000 $' },
      { direction: 'sideways', probability: 35, reason: 'Wenig Impulse', trigger: 'Ruhiger Handel' },
      { direction: 'down', probability: 25, reason: 'Abflüsse', trigger: 'Kurs unter 80.000 $' },
    ],
    drivers: [{ topic: 'US-Notenbank', effect: 'good', text: 'Zinssenkung erwartet' }, { topic: 'Dollar', effect: 'bad', text: 'Stärker' }],
    chart: 'Die Wellenzählung zeigt abwärts.',
    risks: ['Neue Zölle'],
    events: [{ when: '27.01.2027', what: 'Sitzung der US-Notenbank' }],
    news: [{ text: 'Fed lässt Zinsen gleich', url: 'https://a.example/1' }, { text: 'Ohne Beleg', url: null }],
    ranges: [{ days: 7, low: 80_000, middle: 87_000, high: 95_000, reason: null }, { days: 30, low: 75_000, middle: 90_000, high: 105_000, reason: 'Zinssenkung wahrscheinlicher' }],
    corrections: [{ topic: 'Zinsen', app: 'kennt nur den alten Stand', ai: 'rechnet mit einer Senkung', reason: 'Aussage der Notenbank' }],
    signals: [{ name: 'Falling Wedge', timeframe: '4h', verdict: 'doubts', reason: 'Volumen fehlt' }],
    zones: [{ low: 70_000, high: 76_000, reason: 'Unterstützung und Realized Price' }],
    factors: [{ topic: 'geopolitics', effect: 'neutral', term: 'short', text: 'Ruhig', url: null }, { topic: 'etf', effect: 'bad', term: 'long', text: 'Abflüsse seit drei Wochen', url: 'https://a.example/1' }, { topic: 'sentiment', effect: 'unknown', term: 'short', text: 'Nichts gefunden', url: null }],
    coins: [{ symbol: 'SOL', effect: 'bad', text: 'Große Freigabe im Januar', url: 'https://a.example/1' }],
  },
  base: { up: 0.36, sideways: 0.4, down: 0.24 },
  appRanges: [{ days: 7, low: 80_000, middle: 87_000, high: 95_000, reason: null }, { days: 30, low: 72_000, middle: 86_000, high: 104_000, reason: null }, { days: 90, low: 62_000, middle: 85_000, high: 120_000, reason: null }],
  checks: [], outcome: null, sources: [{ title: 'Fed', url: 'https://a.example/1' }], queries: ['Fed Januar 2027'], posts: 0,
  ...change,
});

export const patternOf = (change: Partial<ChartPattern> = {}): ChartPattern => ({
  id: 'DoubleBottom', up: true, start: 10, known: 24, entry: 26, trigger: 110, stop: 105, target: 120, state: 'Active', exit: null,
  outline: [[{ index: 10, price: 100, label: '1' }, { index: 16, price: 110, label: null }, { index: 22, price: 100, label: '2' }]], ...change,
});
export const zoneOf = (change: Partial<TurnZone> = {}): TurnZone => ({ isTop: false, from: 18, signal: 20, to: 24, low: 99, high: 104, score: 4, confirmed: null, broken: null, ...change });
export const studyRowOf = (change: Partial<StudyRow> = {}): StudyRow => ({ timeframe: '4h', id: 'DoubleBottom', up: true, cases: 200, right: 80, usual: 0.35, average: 0.07, retest: 0.1, retestCases: 150, verdict: 'chance', ...change });
export const studyOf = (rows: StudyRow[] = [studyRowOf()]): ChartStudy => ({
  until: '2026-12-26', coins: ['BTC', 'ETH'], rows, zones: [{ timeframe: '4h', isTop: false, zones: 1468, held: 0.324, usualHeld: 0.295, turns: 672, caught: 259 }],
});
/** 30 Kerzen um 105, die letzte läuft noch. */
export const chartView = (change: Partial<ChartView> = {}): ChartView => {
  const close = Array.from({ length: 30 }, (_, i) => 100 + (i % 6) * 2);
  const open = close.map((c, i) => (i ? close[i - 1] : c));
  return {
    symbol: 'BTC', timeframe: '4h', loadedAt: '2026-12-26T12:00:00Z', price: 110, trend: { state: 'Up', since: 12, breakAt: 100, broken: false },
    candles: { time: close.map((_, i) => 1_790_000_000 + i * 14_400), open, high: close.map((c, i) => Math.max(c, open[i]) + 1), low: close.map((c, i) => Math.min(c, open[i]) - 1), close, volume: close.map(() => 5) },
    swings: [{ index: 5, price: 111, isTop: true, label: null }, { index: 12, price: 99, isTop: false, label: 'HL' }, { index: 23, price: 112, isTop: true, label: 'HH' }],
    levels: [{ price: 101, touches: 4, isSupport: true }], patterns: [patternOf({ id: 'RisingWedge', up: false, state: 'Target', start: 2, known: 8, entry: 9, exit: 12 }), patternOf()],
    signals: [{ id: 'Hammer', up: true, first: 27, at: 27 }], zones: [zoneOf()], bottom: ['Stretched', 'Volume', 'Rejection', 'Stalled'], top: ['Momentum'], unit: 'usd', per: null, sessions: false, running: true, ...change,
  };
};
/** Gold in Euro je Unze, nur Handelszeiten, die Börse hat zu. */
export const goldChart = (change: Partial<ChartView> = {}): AssetChart => ({ view: chartView({ symbol: 'gold', unit: 'eur', per: 'Unze', sessions: true, running: false, ...change }), gap: null, candles: 30, needed: 150 });
export const assetCharts = (change: Partial<AssetCharts> = {}): AssetCharts => ({ frames: [summaryOf()], missing: [{ timeframe: '1w', candles: 38, needed: 150 }], gap: null, unit: 'eur', ...change });
export const summaryOf = (change: Partial<ChartSummary> = {}): ChartSummary => ({
  timeframe: '4h', price: 110, trend: { state: 'Up', since: 12, breakAt: 100, broken: false }, bottom: ['Stretched'], top: [], bottomZone: null, topZone: null, patterns: [], signals: [], support: 101, resistance: null, ...change,
});
