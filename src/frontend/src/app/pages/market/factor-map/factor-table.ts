import { ClassId } from '../../../core/navigation/areas';

/** Ein Faktor und wie er den Fehler der Prognose für ein Jahr veränderte, in Prozent: früherer und späterer Zeitraum. Minus ist besser; `null`: damals gab es noch keine Daten. */
export interface MeasuredFactor { name: string; about: string; first: number | null; second: number }
export interface FactorGroup { title: string; factors: MeasuredFactor[] }
export interface FactorStudy {
  /** Beschriftung der beiden Zeiträume. */
  halves: [string, string];
  groups: FactorGroup[];
  /** Ergebnis, wenn viele Faktoren gemeinsam zählen. */
  mixed: string;
  /** Wofür es keine freie Reihe mit Geschichte gibt. */
  gaps: string;
  /** Was die KI auf Wunsch nachsieht. */
  asked: string;
}

/** Ab so viel Prozent weniger Fehler zählt eine Verbesserung als spürbar. */
const NOTABLE = 0.5;

export type Verdict = 'both' | 'once' | 'never';
export const verdictOf = (f: MeasuredFactor): Verdict => {
  const helped = [f.first, f.second].filter((v) => v !== null && v <= -NOTABLE).length;
  return helped === 2 ? 'both' : helped === 1 ? 'once' : 'never';
};

const f = (name: string, first: number | null, second: number, about = ''): MeasuredFactor => ({ name, about, first, second });

/** Messung vom 30.12.2026, siehe docs/38-faktoren.md. Nach Änderungen an der Kursprognose neu messen. */
const STUDIES: Record<Exclude<ClassId, 'crypto'>, FactorStudy> = {
  stocks: {
    halves: ['bis 2013', 'ab 2014'],
    groups: [
      { title: 'Geldpolitik und Zinsen', factors: [
        f('Zinserwartung', -3.3, 7.5, 'Zweijahreszins gegen Leitzins'), f('Kurzfristige Zinsen', -2.8, 8.3), f('Zehnjahreszins', -0.7, 1.4), f('Realzins', 1.6, 0, 'Zins nach Abzug der Inflation'),
        f('Yield Curve', 0.8, 2.1, 'lange gegen kurze Zinsen'), f('Net Liquidity', 0.9, -0.3, 'Geld der US-Notenbank im Markt'),
      ] },
      { title: 'Konjunktur und Kredit', factors: [
        f('Inflation', -1, 0.7, 'steigt oder fällt'), f('Arbeitslosigkeit', 3.4, 4, 'Sahm Rule'), f('Industrieproduktion', 3.4, 1), f('Umfrage in der Industrie', 6.8, 3.3, 'Philly Fed statt ISM'),
        f('Credit Spread', 3.6, 1.2, 'Aufschlag für Firmenkredite'), f('Financial Conditions', 16.6, 1.5, 'NFCI'),
      ] },
      { title: 'Dollar und Rohstoffe', factors: [f('US-Dollar', 3.5, 3.8), f('Öl', 4.4, -0.1), f('Kupfer', 3.1, 0.5)] },
      { title: 'Politik und Weltlage', factors: [f('Geopolitische Spannungen', 2.2, 0.5), f('Politische Unsicherheit', 5.6, -2.8), f('Staatsschulden', 1.4, 0.5, 'USA')] },
      { title: 'Bewertung und Stimmung', factors: [f('Buffett Indicator', 0, 0, 'wirkt eher über zehn Jahre'), f('VIX', 1.4, 0, 'hohe Angst als gutes Zeichen')] },
    ],
    mixed: 'Auch gemischt half es nicht verlässlich: Geldpolitik, Konjunktur, Kredit und Stimmung zusammen machten die Prognose für sechs Monate 8 % und 2 % ungenauer, für ein Jahr erst 1 % genauer und später 5 % ungenauer.',
    gaps: 'ISM und andere Einkaufsmanager-Umfragen, die Erwartungen an Konjunkturdaten, geänderte Gewinnschätzungen und Kursziele',
    asked: 'Zölle, Lieferketten, Kartellverfahren, Ausblicke der Firmen',
  },
  commodities: {
    halves: ['bis 1997', 'ab 1998'],
    groups: [
      { title: 'Geldpolitik und Zinsen', factors: [f('Zehnjahreszins', 0.2, 0.1), f('Kurzfristige Zinsen', -0.2, 0.6), f('Realzins', 0.2, 0.1, 'Zins nach Abzug der Inflation'), f('Yield Curve', 1.5, 0.1, 'lange gegen kurze Zinsen'), f('Net Liquidity', null, 0.2, 'Geld der US-Notenbank im Markt')] },
      { title: 'Konjunktur und Kredit', factors: [f('Inflation', 0.3, 0.2, 'steigt oder fällt'), f('Arbeitslosigkeit', -0.7, 1, 'Sahm Rule'), f('Industrieproduktion', -1.3, 1.1), f('Umfrage in der Industrie', -0.6, 0.3, 'Philly Fed statt ISM'), f('Credit Spread', 0.5, 0.2, 'Aufschlag für Firmenkredite')] },
      { title: 'Dollar und Rohstoffe', factors: [f('US-Dollar', null, 1.6), f('Öl', -1.6, 1.2), f('Kupfer', -0.3, -0.3, 'half zweimal, aber zu wenig, um zu zählen')] },
      { title: 'Politik und Weltlage', factors: [f('Geopolitische Spannungen', 0.6, 0.1), f('Politische Unsicherheit', 0.9, 0.2), f('Staatsschulden', 0.5, 1.2, 'USA')] },
      { title: 'Bewertung', factors: [f('Real Price', 0.8, -0.3, 'Preis nach Inflation gegen zehn Jahre')] },
    ],
    mixed: 'Gemessen an 13 Rohstoffen mit Preisen seit 1960, bei Gold, Silber und Öl seit 1973. Zinsen, Konjunktur und Weltlage bewegen die Preise. Als Vorhersage taugten sie bisher trotzdem nicht.',
    gaps: 'ISM und andere Einkaufsmanager-Umfragen, Käufe der Zentralbanken und tägliche Lagerbestände aller Rohstoffe',
    asked: 'Beschlüsse der OPEC+, Wetter, Sanktionen und Seewege',
  },
};

export const studyOf = (kind: Exclude<ClassId, 'crypto'>): FactorStudy => STUDIES[kind];
