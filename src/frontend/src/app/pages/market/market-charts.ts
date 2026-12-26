import { MarketArea, MarketView } from '../../core/api/market-api';
import { ChartEvent, ChartGuide, ChartLine } from '../../core/charts/time-chart/time-chart';
import { addDays, daysBetween, formatNumber, formatPercent, formatUsdShort } from '../../core/charts/scales';
import { change, daily, growth, indexed } from './market-readings';

/** Beschreibung eines Schaubilds; `lines` rechnet die Werte erst aus, wenn es gezeigt wird. */
export interface ChartDef {
  id: string;
  area: MarketArea;
  heading: string;
  help: string;
  lines: (v: MarketView) => ChartLine[];
  format: (v: number) => string;
  axis?: (v: number) => string;
  guides?: ChartGuide[];
  domain?: [number, number];
  log?: boolean;
  /** Anfangs gezeigte Tage. */
  days?: number;
  /** Erster zeigbarer Tag. */
  from?: string;
  recessions?: boolean;
  source: string;
  /** `false`, wenn sich die Zyklen nicht sinnvoll übereinanderlegen lassen. Verglichen wird die erste Linie. */
  cycles?: false;
}

const C1 = 'var(--ks-c1)';
const C2 = 'var(--ks-c2)';
const C3 = 'var(--ks-c3)';
const YEARS = (n: number) => n * 365;

const btc = (v: number) => `${formatNumber(v)} BTC`;
const btcShort = (v: number) => (Math.abs(v) >= 1e6 ? `${formatNumber(v / 1e6, 2)} Mio.` : Math.abs(v) >= 1000 ? `${formatNumber(v / 1000)} Tsd.` : formatNumber(v));
const count = (v: number) => formatNumber(v);
const countShort = (v: number) => (Math.abs(v) >= 1e6 ? `${formatNumber(v / 1e6, 1)} Mio.` : formatNumber(v));
const percent = (v: number) => formatPercent(v);
const points = (v: number) => formatNumber(v, 2);
const billions = (v: number) => formatUsdShort(v * 1e9);

const line = (name: string, color: string, id: string, step = false) => (v: MarketView): ChartLine => ({ name, color, values: daily(v.series[id]), step });
const single = (name: string, id: string, step = false) => (v: MarketView) => [line(name, C1, id, step)(v)];

export const CHARTS: ChartDef[] = [
  {
    id: 'accumulation', area: 'investors', heading: 'Kaufen große Fonds, während andere verkaufen?', source: 'ibit', format: btc, axis: btcShort, guides: [{ name: 'unverändert', value: 0 }], from: '2024-02-05', days: YEARS(1),
    help: 'Beide Linien zeigen die Veränderung über 30 Tage in Bitcoin. Steigt der Fonds von BlackRock und fällt der Bestand auf Börsen, wandern Bitcoin von Verkäufern zu langfristigen Käufern. Das gilt als gutes Zeichen. Umgekehrt geben die Fonds ab, und auf den Börsen liegt mehr zum Verkauf. Welche Coins Privatanlegern gehören, lässt sich nicht messen: Der Börsenbestand ist eine Näherung. Sprünge an einzelnen Tagen entstehen, wenn Börsen ihre Coins auf neue Adressen verschieben.',
    lines: (v) => [
      { name: 'Fonds von BlackRock', color: C1, values: change(daily(v.series['ibit-holdings']), 30) },
      { name: 'Bestand auf Börsen', color: C2, values: change(daily(v.series['btc-exchange-supply']), 30) },
    ],
  },
  {
    id: 'ibit', area: 'investors', heading: 'Bitcoin im Fonds von BlackRock', source: 'ibit', format: btc, axis: btcShort, from: '2024-01-05', lines: single('Bestand', 'ibit-holdings'),
    help: 'Der iShares Bitcoin Trust (IBIT) ist der größte Bitcoin-Fonds der Welt. Der Bestand ist aus den ausgegebenen Anteilen berechnet; der letzte Wert stammt direkt aus der Bestandsliste.',
  },
  {
    id: 'exchange', area: 'investors', heading: 'Bitcoin auf Börsen', source: 'btc-onchain', format: btc, axis: btcShort, from: '2012-01-01', days: YEARS(4), lines: single('Bestand', 'btc-exchange-supply'),
    help: 'So viele Bitcoin liegen nach Schätzung von Coin Metrics auf den großen Börsen. Fällt der Bestand, ziehen Anleger ihre Coins ab, meist um sie zu behalten. Sprünge an einzelnen Tagen entstehen, wenn Börsen ihre Coins auf neue Adressen verschieben, die noch nicht zugeordnet sind.',
  },
  {
    id: 'whales', area: 'investors', heading: 'Adressen mit mehr als 10.000 Bitcoin', source: 'btc-addresses', format: count, from: '2011-01-01', lines: single('Adressen', 'btc-addr-10000'),
    help: 'So viele Adressen halten jeweils mehr als 10.000 Bitcoin. Etliche gehören Börsen und Fonds, die darin das Guthaben vieler Kunden sammeln. Einzelne Sprünge entstehen auch, wenn ein Eigentümer seinen Bestand auf mehrere Adressen verteilt oder zusammenlegt.',
  },
  {
    id: 'whales-next', area: 'investors', heading: 'Adressen mit 1.000 bis 10.000 Bitcoin', source: 'btc-addresses', format: count, from: '2011-01-01', lines: single('Adressen', 'btc-addr-1000'),
    help: 'Die nächstkleinere Klasse der Wale. Hier fallen einzelne Umbuchungen weniger ins Gewicht als bei den ganz großen Adressen.',
  },
  {
    id: 'small', area: 'investors', heading: 'Adressen mit wenig Bitcoin', source: 'btc-addresses', format: count, axis: countShort, from: '2011-01-01',
    lines: (v) => [line('0,01 bis 0,1 BTC', C1, 'btc-addr-0.01')(v), line('0,1 bis 1 BTC', C2, 'btc-addr-0.1')(v), line('1 bis 10 BTC', C3, 'btc-addr-1')(v)],
    help: 'Kleine Adressen gehören meist Privatanlegern, die ihre Coins selbst verwahren. Wer Bitcoin bei einer Börse, einem Broker oder über einen Fonds hält, taucht hier nicht auf. Deshalb kann die Linie fallen, obwohl mehr Menschen Bitcoin besitzen.',
  },
  {
    id: 'whales-small', area: 'investors', heading: 'Kaufen Wale oder Kleinanleger?', source: 'btc-addresses', format: percent, from: '2015-01-01', days: YEARS(4), guides: [{ name: 'unverändert', value: 0 }],
    lines: (v) => [
      { name: 'Adressen ab 1.000 BTC', color: C1, values: growth(daily(v.series['btc-held-whales']), 30) }, { name: 'Adressen unter 1 BTC', color: C2, values: growth(daily(v.series['btc-held-small']), 30) },
    ],
    help: 'Veränderung des gesamten Bestands beider Gruppen in 30 Tagen. Über null kommen Bitcoin hinzu, unter null fließen sie ab. Kaufen die Großen, während die Kleinen verkaufen, gilt das als gutes Zeichen. Die Großen enthalten aber auch Börsen: Ziehen Kunden ihre Coins ab, sinkt deren Bestand, obwohl niemand verkauft.',
  },
  {
    id: 'mvrv', area: 'valuation', heading: 'Kurs im Vergleich zum Einstand (MVRV)', source: 'btc-onchain', format: points, guides: [{ name: 'Einstandskurs', value: 1 }, { name: 'überhitzt', value: 3 }], from: '2012-01-01',
    lines: single('MVRV', 'btc-mvrv'),
    help: 'Teilt den Marktwert aller Bitcoin durch den Wert, zu dem sie zuletzt bewegt wurden. Bei 1 stehen Anleger im Schnitt genau auf Null, darunter im Minus.',
  },
  {
    id: 'liquidity', area: 'money', heading: 'Freies Geld im US-Finanzsystem', source: 'fred-daily', format: billions, from: '2003-02-12', days: YEARS(10), lines: single('Netto-Liquidität', 'net-liquidity', true),
    help: 'Bilanz der US-Notenbank abzüglich des Kontos der US-Regierung und des bei der Notenbank geparkten Geldes. Steigt die Linie, ist mehr Geld für Anlagen da.',
  },
  {
    id: 'prices', area: 'money', heading: 'Geldmenge und Inflation', source: 'fred-monthly', format: percent, days: YEARS(10), guides: [{ name: 'Inflationsziel 2 %', value: 2 }],
    lines: (v) => [line('Geldmenge M2', C1, 'm2-growth', true)(v), line('Inflation', C2, 'inflation', true)(v)],
    help: 'Beides als Veränderung gegenüber dem Vorjahr. Wächst die Geldmenge stark, folgt oft Inflation; bei hoher Inflation hält die Notenbank die Zinsen hoch.',
  },
  {
    id: 'yields', area: 'money', heading: 'Zinsen zehnjähriger US-Anleihen', source: 'fred-daily', format: (v) => formatPercent(v, 2), days: YEARS(10),
    lines: (v) => [line('Zins', C1, 'fred-DGS10')(v), line('nach Inflation', C2, 'fred-DFII10')(v)],
    help: 'So viel bringt die wichtigste sichere Anlage der Welt. Je höher der Zins nach Inflation, desto weniger lohnen sich Anlagen ohne laufenden Ertrag.',
  },
  {
    id: 'dollar', area: 'money', heading: 'Stärke des US-Dollars', source: 'fred-daily', format: (v) => formatNumber(v, 1), days: YEARS(10), from: '2006-01-02', lines: single('Dollar-Index', 'fred-DTWEXBGS'),
    help: 'Wert des Dollars gegenüber den Währungen wichtiger Handelspartner, Januar 2006 = 100. Ein schwächerer Dollar hilft oft Bitcoin, Gold und Aktien.',
  },
  {
    id: 'leading', area: 'economy', heading: 'Konjunkturzyklus der USA', source: 'fred-monthly', format: (v) => formatNumber(v, 1), guides: [{ name: 'langfristiges Mittel', value: 100 }], recessions: true,
    lines: single('Frühindikator', 'fred-USALOLITOAASTSAM'),
    help: 'Frühindikator der OECD. Über 100 und steigend: Aufschwung. Über 100 und fallend: Abkühlung. Unter 100 und fallend: Abschwung. Unter 100 und steigend: Erholung.',
  },
  {
    id: 'growth', area: 'economy', heading: 'Wirtschaftswachstum (BIP)', source: 'fred-quarterly', format: percent, guides: [{ name: 'Stillstand', value: 0 }], recessions: true, days: YEARS(10), lines: single('Wachstum', 'fred-A191RL1Q225SBEA', true),
    help: 'Reales Wachstum je Quartal, aufs Jahr hochgerechnet. Die Ausschläge 2020 kommen von den Schließungen in der Pandemie.',
  },
  {
    id: 'jobs', area: 'economy', heading: 'Arbeitslosigkeit', source: 'fred-monthly', format: percent, recessions: true, lines: single('Arbeitslosenquote', 'fred-UNRATE', true),
    help: 'Die Quote steigt zu Beginn einer Rezession schnell und sinkt danach langsam.',
  },
  {
    id: 'curve', area: 'economy', heading: 'Zinskurve', source: 'fred-daily', format: (v) => formatPercent(v, 2), guides: [{ name: 'lang = kurz', value: 0 }], recessions: true, lines: single('10 Jahre minus 2 Jahre', 'fred-T10Y2Y'),
    help: 'Zins zehnjähriger minus Zins zweijähriger US-Anleihen. Liegt die Linie unter null und steigt dann wieder, folgte bisher meist eine Rezession.',
  },
  {
    id: 'debt', area: 'economy', heading: 'Staatsverschuldung der USA', source: 'fred-quarterly', format: percent, recessions: true, lines: single('Schulden im Verhältnis zum BIP', 'fred-GFDEGDQ188S', true),
    help: 'Schulden des Bundes gemessen an der jährlichen Wirtschaftsleistung.',
  },
  {
    id: 'stocks', area: 'stocks', heading: 'Bitcoin und Aktien im Vergleich', cycles: false, source: 'urth', format: (v) => `${formatNumber(v)} $`, log: true, from: '2015-01-01', guides: [{ name: 'Start', value: 100 }],
    lines: (v) => {
      const base = daysBetween(v.start, '2020-01-02');
      return [
        { name: 'Aktien weltweit', color: C1, values: indexed(daily(v.series['urth-nav']), base) },
        { name: 'US-Technologie', color: C2, values: indexed(daily(v.series['iyw-nav']), base) },
        { name: 'Bitcoin', color: 'var(--ks-price)', values: indexed(daily(v.series['btc-usd']), base) },
      ];
    },
    help: 'Was aus 100 $ geworden ist, die am 02.01.2020 angelegt wurden, ohne Dividenden. Für Aktien weltweit steht der Fonds iShares MSCI World, für Technologie der iShares U.S. Technology. Die Achse wächst in gleichen Verhältnissen.',
  },
  {
    id: 'vix', area: 'stocks', heading: 'Nervosität am Aktienmarkt (VIX)', source: 'fred-daily', format: (v) => formatNumber(v, 1), guides: [{ name: 'ruhig', value: 16 }, { name: 'nervös', value: 25 }], days: YEARS(4), lines: single('VIX', 'fred-VIXCLS'),
    help: 'Erwartete Schwankung des US-Aktienmarkts in den nächsten 30 Tagen. Spitzen zeigen Panik; oft lag das Tief am Aktienmarkt in ihrer Nähe.',
  },
  {
    id: 'correlation', area: 'stocks', heading: 'Gleichlauf von Bitcoin und Nasdaq 100', source: 'fred-daily', format: points, domain: [-1, 1], guides: [{ name: 'kein Zusammenhang', value: 0 }], from: '2014-01-01', days: YEARS(4),
    lines: single('Gleichlauf', 'nasdaq-correlation'),
    help: 'Vergleicht die Wochenbewegungen der letzten 90 Tage. 1 heißt völlig gleich, 0 kein Zusammenhang, -1 gegenläufig.',
  },
  {
    id: 'dominance', area: 'altcoins', heading: 'Anteile am Kryptomarkt', source: 'altcoins', format: percent, from: '2019-07-01',
    lines: (v) => [line('Bitcoin', C1, 'dominance-btc')(v), line('Ether', C2, 'dominance-eth')(v), line('Stablecoins', C3, 'dominance-stable')(v)],
    help: 'Berechnet aus dem Marktwert von rund 190 Coins einschließlich früher großer, heute wertloser. Andere Anbieter zählen etwas anders und kommen auf leicht abweichende Werte. Steigt der Anteil der Stablecoins, halten viele ihr Geld bereit oder sind ausgestiegen.',
  },
  {
    id: 'season', area: 'altcoins', heading: 'Altcoin-Season-Index', source: 'altcoins', format: (v) => formatPercent(v, 0), domain: [0, 100], from: '2019-10-01', days: YEARS(4),
    guides: [{ name: 'Altcoin-Season', value: 75 }, { name: 'Bitcoin-Season', value: 25 }], lines: single('Index', 'altcoin-season'),
    help: 'Anteil der 50 größten Altcoins, die in den letzten 90 Tagen besser liefen als Bitcoin. Stablecoins und an andere Coins gebundene Token zählen nicht mit.',
  },
];

/** Beginn jeder US-Rezession nach dem National Bureau of Economic Research. */
export function recessions(v: MarketView): ChartEvent[] {
  const s = v.series['fred-USREC'];
  return s ? s.days.filter((_, i) => s.values[i] === 1 && i > 0 && s.values[i - 1] === 0).map((index) => ({ index, label: `Rezession ab ${addDays(v.start, index).slice(0, 4)}` })) : [];
}
