import { FactorId, FactorLine, FactorView } from '../../core/api/indicator-api';
import { addDays, daysBetween, formatNumber } from '../../core/charts/scales';
import { ChartGuide } from '../../core/charts/time-chart/time-chart';
import { FACTORS, lastOf, lineOf, rankText } from './factor-readings';
import type { ValueChart } from './value-charts';

const YEAR = 365;
const fred = (id: string, provider: string) => ({ provider: `${provider} über FRED`, website: `https://fred.stlouisfed.org/series/${id}` });
const WORLD_BANK = { provider: 'The World Bank: Commodity Price Data (CC BY 4.0), eigene Berechnung', website: 'https://www.worldbank.org/en/research/commodity-markets' };
const CFTC = { provider: 'U.S. Commodity Futures Trading Commission', website: 'https://www.cftc.gov/MarketReports/CommitmentsofTraders/index.htm' };
const ISHARES = { provider: 'iShares (BlackRock), eigene Berechnung', website: 'https://www.ishares.com/us' };

/** Gilt für alle Aktienmärkte, solange es andere Länder nicht so lange und frei gibt. */
const ONLY_US = 'Gemessen an den USA: Für andere Länder gibt es so lange Reihen nicht frei. Die US-Börse gibt weltweit den Takt vor, über diesen Markt selbst sagt der Wert aber weniger.';

interface Def { heading: string; ids: readonly FactorId[]; days: number | null; source: { provider: string; website: string }; help: string; guides?: ChartGuide[]; domain?: [number, number]; reading?: (l: FactorLine) => string; note?: (f: FactorView) => string | undefined; log?: boolean }

const us = (f: FactorView): string | undefined => (['us', 'nasdaq', 'small'].includes(f.id) ? undefined : ONLY_US);
const named = (id: FactorId) => (l: FactorLine): string => { const rank = rankText(l); const word = FACTORS[id].word?.(lastOf(l)); return `Heute ${FACTORS[id].text(lastOf(l))}${word ? `: ${word}` : ''}${rank ? `, ${rank}` : ''}.`; };

const DEFS: (Def & { id: FactorId })[] = [
  {
    id: 'buffett', heading: 'Buffett Indicator', ids: ['buffett'], days: null, source: fred('NCBEILQ027S', 'Federal Reserve und BEA'), note: us,
    reading: (l) => `Alle US-Unternehmen zusammen kosten ${FACTORS.buffett.text(lastOf(l))} der jährlichen Wirtschaftsleistung, ${rankText(l)}.`,
    help: 'Börsenwert aller US-Unternehmen geteilt durch die Wirtschaftsleistung eines Jahres. Je höher, desto mehr zahlen Anleger für dieselbe Wirtschaft. Der Wert stieg über Jahrzehnte, auch weil US-Unternehmen heute viel im Ausland verdienen. Zwischen zwei Quartalsbilanzen schreibt die App den Börsenwert mit dem Kurs fort.',
  },
  {
    id: 'cape', heading: 'CAPE (Shiller P/E), eigene Berechnung', ids: ['cape'], days: null, source: fred('CP', 'BEA und Federal Reserve'), note: us,
    reading: (l) => `US-Aktien kosten das ${formatNumber(lastOf(l), 1)}-Fache der durchschnittlichen Jahresgewinne aus zehn Jahren, ${rankText(l)}.`,
    help: 'Kurs gemessen am durchschnittlichen Gewinn der letzten zehn Jahre nach Abzug der Inflation. Der lange Durchschnitt glättet Krisen und Boomjahre. Die App rechnet mit den Gewinnen aller US-Unternehmen aus der amtlichen Statistik. Deshalb liegt ihr Wert unter dem bekannten CAPE von Robert Shiller, der nur den S&P 500 misst; vergleiche ihn nur mit seiner eigenen Geschichte.',
  },
  {
    id: 'premium', heading: 'Equity Risk Premium', ids: ['premium'], days: null, source: fred('CP', 'BEA und Federal Reserve'), note: us, guides: [{ name: 'so viel wie Staatsanleihen', value: 0 }],
    reading: (l) => `Aktien versprechen gerechnet ${FACTORS.premium.text(lastOf(l))} im Jahr mehr als US-Staatsanleihen, ${rankText(l)}.`,
    help: 'Gewinnrendite der Aktien (100 geteilt durch das CAPE) minus Rendite zehnjähriger US-Staatsanleihen nach Abzug der Inflation. Hohe Werte heißen: Aktien sind gegenüber Anleihen günstig. Um null bekommst du für das Risiko kaum mehr als mit sicheren Anleihen.',
  },
  {
    id: 'dividend', heading: 'Dividend Yield', ids: ['dividend'], days: null, source: ISHARES,
    reading: (l) => `Der Fonds auf diesen Markt schüttete in zwölf Monaten ${FACTORS.dividend.text(lastOf(l))} seines Werts aus${rankText(l) ? `, ${rankText(l)}` : ''}.`,
    help: 'Ausschüttungen der letzten zwölf Monate geteilt durch den heutigen Wert, nach Kosten des Fonds. Eine hohe Rendite kann heißen, dass der Markt günstig ist, aber auch, dass der Kurs aus gutem Grund fiel und die nächste Dividende sinkt. Einzelne Sonderausschüttungen ergeben Spitzen.',
  },
  {
    id: 'realPrice', heading: 'Real Price', ids: ['realPrice'], days: null, source: WORLD_BANK, guides: [{ name: 'Zehnjahresschnitt', value: 0 }],
    reading: (l) => `Nach Abzug der Inflation ${formatNumber(Math.abs(lastOf(l)), 0)} % ${lastOf(l) >= 0 ? 'über' : 'unter'} dem Durchschnitt der letzten zehn Jahre.`,
    help: 'Preis nach Abzug der Inflation, verglichen mit seinem eigenen Durchschnitt der letzten zehn Jahre. Sind Rohstoffe teuer, lohnen sich neue Minen, Bohrungen und Felder, und der Preis fällt oft wieder. Sind sie billig, wird weniger gefördert. Bei Gold wirkt das kaum, weil fast alles je geförderte Gold noch da ist.',
  },
  {
    id: 'goldSilver', heading: 'Gold/Silver Ratio', ids: ['goldSilver'], days: null, source: WORLD_BANK, guides: [{ name: 'Silber günstig', value: 80 }, { name: 'Silber teuer', value: 50 }],
    reading: (l) => `Eine Unze Gold kostet so viel wie ${formatNumber(lastOf(l), 0)} Unzen Silber, ${rankText(l)}.`,
    help: 'Wie viele Unzen Silber eine Unze Gold kostet. Über 80 gilt Silber gegenüber Gold als günstig, unter 50 als teuer. Das sagt nur etwas über den Vergleich der beiden, nicht darüber, ob beide steigen oder fallen.',
  },
  {
    id: 'mood', heading: 'Sentiment', ids: ['mood'], days: 10 * YEAR, source: { provider: 'eigene Berechnung aus VIX, Credit Spread und US-Aktien', website: 'https://fred.stlouisfed.org/series/VIXCLS' }, note: us, domain: [0, 100], guides: [{ name: 'Angst', value: 20 }, { name: 'Gier', value: 80 }],
    help: 'Mittel aus drei Vergleichen mit den letzten zehn Jahren: Wie viel Schwankung erwarten Anleger (VIX), wie teuer ist es für Unternehmen, sich Geld zu leihen (Credit Spread), und wie weit liegen US-Aktien über ihrem 200-Day MA? 0 heißt größte Angst, 100 größte Gier. Der bekannte Index von CNN ist nicht frei nutzbar, deshalb rechnet die App einen eigenen.',
  },
  {
    id: 'vix', heading: 'VIX', ids: ['vix'], days: 10 * YEAR, source: fred('VIXCLS', 'Cboe'), guides: [{ name: 'Panik', value: 30 }, { name: 'sehr ruhig', value: 13 }],
    help: 'Erwartete Schwankung des S&P 500 für die nächsten 30 Tage, abgelesen an Preisen von Optionen. Über 30 haben viele Anleger Angst; wer dann kaufte, stand ein Jahr später meist besser da, musste aber oft erst weitere Verluste aushalten.',
  },
  {
    id: 'spread', heading: 'Credit Spread', ids: ['spread'], days: null, source: fred('BAA', 'Moody’s und Federal Reserve'), note: us,
    reading: (l) => `Mittlere US-Unternehmen zahlen ${formatNumber(lastOf(l), 1)} Prozentpunkte mehr Zinsen als der Staat, ${rankText(l)}.`,
    help: 'Rendite von Anleihen mittlerer Bonität minus Rendite zehnjähriger US-Staatsanleihen. Steigt der Abstand schnell, fürchten Geldgeber Pleiten. Das begleitet Krisen, kündigt sie aber nicht verlässlich an.',
  },
  {
    id: 'cot', heading: 'COT (Commitments of Traders)', ids: ['cot'], days: 10 * YEAR, source: CFTC, guides: [{ name: 'ausgeglichen', value: 0 }],
    reading: (l) => `Große Spekulanten setzen per saldo mit ${formatNumber(Math.abs(lastOf(l)), 0)} % aller offenen Kontrakte auf ${lastOf(l) >= 0 ? 'steigende' : 'fallende'} Preise.`,
    help: 'Käufe minus Verkäufe der Fonds und anderen großen Spekulanten an US-Terminbörsen, gemessen an allen offenen Kontrakten. Die Aufsicht CFTC veröffentlicht sie jeden Freitag mit Stand vom Dienstag. Oft heißt es, extreme Wetten kündigten eine Wende an. Das Zeugnis darunter zeigt, dass das nicht zutraf. Der COT Index misst, wo der Wert zwischen dem tiefsten (0) und höchsten Stand (100) der letzten drei Jahre liegt.',
  },
  {
    id: 'optionVolatility', heading: 'Implied Volatility', ids: ['optionVolatility'], days: 10 * YEAR, source: fred('GVZCLS', 'Cboe'),
    help: 'Erwartete Schwankung für die nächsten 30 Tage aus Preisen von Optionen, aufs Jahr gerechnet, ähnlich wie der VIX bei Aktien. Sie sagt, wie nervös der Markt ist, aber nicht, in welche Richtung es geht. Deshalb gibt es hier kein Zeugnis.',
  },
  {
    id: 'curve', heading: 'Yield Curve', ids: ['curve'], days: null, source: fred('GS10', 'Federal Reserve'), note: us, guides: [{ name: 'umgekehrt', value: 0 }],
    reading: (l) => (lastOf(l) < 0 ? `Kurzfristige Zinsen liegen ${formatNumber(-lastOf(l), 1)} Punkte über den langfristigen: Die Kurve ist umgekehrt.` : `Zehnjährige US-Anleihen bringen ${formatNumber(lastOf(l), 1)} Punkte mehr als dreimonatige: Die Kurve ist normal.`),
    help: 'Zehnjähriger Zins minus Zins für drei Monate. Ist er negativ, erwarten Anleger fallende Zinsen und meist eine schwächere Wirtschaft. Vor fast jeder US-Rezession seit 1957 war das so, allerdings oft ein bis zwei Jahre im Voraus. Für das nächste Jahr an der Börse taugte es kaum.',
  },
  {
    id: 'yield10', heading: 'Interest Rates', ids: ['yield10', 'shortRate'], days: null, source: fred('GS10', 'Federal Reserve'), note: us,
    help: 'Rendite zehnjähriger US-Staatsanleihen und Zins für drei Monate. Hohe Zinsen machen Anleihen attraktiver und Kredite teurer. Fallende Zinsen klingen gut, kommen aber oft, weil die Wirtschaft schwächelt.',
  },
  {
    id: 'realYield', heading: 'Real Yield', ids: ['realYield'], days: null, source: fred('GS10', 'Federal Reserve und BLS'), guides: [{ name: 'Zins gleicht Inflation aus', value: 0 }],
    reading: (l) => `Zehnjährige US-Anleihen bringen nach Abzug der Inflation ${FACTORS.realYield.text(lastOf(l))} im Jahr.`,
    help: 'Zehnjähriger US-Zins minus Inflation der letzten zwölf Monate. Gold und andere Rohstoffe zahlen keine Zinsen. Je mehr sichere Anleihen nach Abzug der Inflation bringen, desto weniger spricht für sie. Seit 1998 half diese Regel im Jahr danach nicht mehr.',
  },
  {
    id: 'dollar', heading: 'US Dollar Index', ids: ['dollar'], days: null, source: fred('DTWEXBGS', 'Federal Reserve'),
    reading: (l) => `Der US-Dollar steht bei ${formatNumber(lastOf(l), 1)} Punkten, ${rankText(l)}.`,
    help: 'Wert des US-Dollars gegenüber den Währungen der wichtigsten Handelspartner. Rohstoffe werden in US-Dollar gehandelt: Wird er stärker, werden sie für alle anderen teurer, und die Nachfrage sinkt meist.',
  },
  {
    id: 'inflation', heading: 'Inflation', ids: ['inflation'], days: null, source: fred('CPIAUCSL', 'BLS'), guides: [{ name: 'Ziel der US-Notenbank', value: 2 }],
    reading: (l) => `In den USA sind die Preise in zwölf Monaten um ${FACTORS.inflation.text(lastOf(l))} gestiegen.`,
    help: 'Veränderung der US-Verbraucherpreise gegenüber dem Vorjahr, bekannt etwa zwei Wochen nach Monatsende. Hohe Inflation zwingt Notenbanken zu höheren Zinsen. Rohstoffe gelten als Schutz davor; ob das stimmte, zeigt das Zeugnis.',
  },
  {
    id: 'sahm', heading: 'Sahm Rule', ids: ['sahm'], days: null, source: fred('SAHMREALTIME', 'Federal Reserve Bank of St. Louis'), note: us, guides: [{ name: 'Rezession', value: 0.5 }],
    help: 'Anstieg der US-Arbeitslosigkeit gegenüber ihrem Tief der letzten zwölf Monate. Ab 0,5 Punkten hatte bisher fast immer eine Rezession begonnen. Für Anleger kam das Signal meist spät: Oft lag das Schlimmste an der Börse dann schon hinter ihnen.',
  },
  {
    id: 'copperGold', heading: 'Copper/Gold Ratio', ids: ['copperGold'], days: null, source: WORLD_BANK, log: true,
    reading: (l) => `Eine Tonne Kupfer kostet so viel wie ${formatNumber(lastOf(l), 1)} Unzen Gold, ${rankText(l)}.`,
    help: 'Kupfer braucht die Industrie, Gold kaufen Anleger aus Vorsicht. Ein steigendes Verhältnis gilt als Zeichen für gutes Wachstum, ein fallendes als Zeichen für Sorge. Wegen des stark gestiegenen Goldpreises liegt es heute sehr tief.',
  },
];

/** Ein Wert je Kalendertag; bis zum nächsten gilt der letzte weiter. */
function daily(l: FactorLine, start: string, end: string): (number | null)[] {
  const shift = daysBetween(start, l.start);
  const result = new Array<number | null>(daysBetween(start, end) + 1).fill(null);
  l.days.forEach((day, i) => result.fill(l.values[i], shift + day, i + 1 < l.days.length ? shift + l.days[i + 1] : shift + day + 1));
  return result;
}

const COLORS = ['var(--ks-c1)', 'var(--ks-c2)'];

/** Schaubilder aller Fach-Indikatoren, die es für diesen Wert gibt. */
export function factorCharts(f: FactorView | null): ValueChart[] {
  if (!f) return [];
  return DEFS.flatMap((d): ValueChart[] => {
    const lines = d.ids.map((id) => lineOf(f, id)).filter((l) => l !== undefined);
    if (!lines.length) return [];
    const [start] = lines.map((l) => l.start).sort();
    const end = lines.map((l) => addDays(l.start, l.days[l.days.length - 1])).sort().at(-1)!;
    const source = d.id === 'optionVolatility' && f.id === 'oil' ? fred('OVXCLS', 'Cboe') : d.source;
    return [{
      id: d.id, view: FACTORS[d.id].area, heading: d.heading, help: d.help, signals: [...d.ids], start, days: d.days, guides: d.guides, domain: d.domain, log: d.log, source, format: FACTORS[d.id].text, note: d.note?.(f),
      reading: d.reading ? d.reading(lines[0]) : lines.length > 1 ? `${lines.map((l) => `${FACTORS[l.id].name} ${FACTORS[l.id].text(lastOf(l))}`).join(', ')}.` : named(d.id)(lines[0]),
      lines: lines.map((l, i) => ({ name: FACTORS[l.id].name, color: COLORS[i], values: daily(l, start, end) })), later: f.later.find((x) => x.indicator === d.id),
    }];
  });
}
