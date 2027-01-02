import { MarketSignal } from '../../core/api/market-api';

/** Was eine Kennzahl misst, in einem Wort. Ihr üblicher englischer Name steht klein darunter. */
const PLAIN: Record<string, string> = {
  etf: 'Käufe großer Fonds', exchange: 'Coins auf den Börsen', whales: 'Großanleger (Wale)', mvrv: 'Bewertung', trend: 'Trend des Kurses', cycle: 'Vierjahreszyklus',
  fear: 'Stimmung der Anleger', attention: 'Öffentliches Interesse', rates: 'US-Leitzins', real: 'Zinsen nach Abzug der Inflation', dollar: 'Stärke des Dollars', liquidity: 'Verfügbares Geld',
  'fed-assets': 'Bilanz der US-Notenbank', m2: 'Geldmenge', gdp: 'US-Wirtschaftswachstum', inflation: 'Inflation in den USA', jobs: 'US-Arbeitsmarkt', recession: 'Gefahr einer Rezession', curve: 'Zinskurve',
  debt: 'US-Staatsschulden', 'cycle-us': 'Konjunktur in den USA', 'cycle-world': 'Weltkonjunktur', 'cycle-china': 'Konjunktur in China', vix: 'Nervosität an der Börse', correlation: 'Gleichlauf mit Technologieaktien',
  world: 'Aktien weltweit', tech: 'US-Technologieaktien', dominance: 'Anteil von Bitcoin', season: 'Andere Coins im Vergleich', conditions: 'Finanzlage', cot: 'Wetten der Spekulanten', industry: 'US-Industrie',
  spread: 'Kreditaufschlag', systemic: 'Stress im Finanzsystem', 'stock-oil': 'Ölvorräte', 'stock-gas': 'Gasvorräte', 'stock-crops': 'Getreidevorräte',
};

export const plainName = (s: Pick<MarketSignal, 'id' | 'name'>): string => PLAIN[s.id] ?? s.name;

/** Der übliche Name, wenn er etwas anderes sagt als der einfache. */
export const knownName = (s: Pick<MarketSignal, 'id' | 'name'>): string | null => (plainName(s) === s.name ? null : s.name);
