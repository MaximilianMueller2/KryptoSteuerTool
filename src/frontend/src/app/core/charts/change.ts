import { formatEur, formatPercent } from './scales';

/** Veränderung mit Vorzeichen. Was gerundet null ist, bekommt weder Vorzeichen noch Farbe. */
const signed = (value: number, text: string): string => (/[1-9]/.test(text) ? `${value < 0 ? '−' : '+'}${text}` : text);
export const signedEur = (v: number): string => signed(v, formatEur(Math.abs(v)));
export const signedPercent = (v: number): string => signed(v, formatPercent(Math.abs(v)));
export const changeTone = (eur: number): 'up' | 'down' | '' => (Math.abs(eur) < 0.005 ? '' : eur > 0 ? 'up' : 'down');
