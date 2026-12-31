import { Params } from '@angular/router';
import { Holding } from '../../../core/api/models';
import { gapQuery, gapText } from '../../filing/gap';

/** Ein Coin über alle Konten: Mengen und Kaufpreise zusammengezählt, dazu der steuerfreie Anteil. */
export interface HoldingGroup {
  asset: string;
  quantity: number;
  costEur: number;
  /** Wert zum aktuellen Kurs; `null` ohne Kurs, nie 0. */
  valueEur: number | null;
  /** Anteil (0 bis 100), dessen Haltefrist schon vorbei ist. */
  freePercent: number;
  /** „alles steuerfrei“, „alles ab 11.06.2026“; leer, solange Punkte offen sind. */
  freeText: string;
  /** Zu diesem Coin sind Punkte ungeklärt: Menge und Kaufpreis können noch falsch sein. */
  open: boolean;
  /** Was offen ist, in zwei Worten, und die Adresse, unter der man es klärt. */
  gap: string;
  fix: Params;
  parts: Holding[];
  /** Menge laut Buchungen, wenn die Börse eine andere nennt; sonst `null`. */
  booked: number | null;
  /** Teil, der als Sicherheit in offenen Futures steckt. */
  inFutures: number;
}

/** Reste unter 1 € stehen eingeklappt. Was ungeklärt ist oder keinen Kurs hat, bleibt sichtbar. */
export const isRest = (g: HoldingGroup): boolean => !g.open && g.valueEur !== null && g.valueEur < 1;

const day = (iso: string) => new Date(iso).toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric' });
const sum = (parts: Holding[], of: (h: Holding) => number) => parts.reduce((a, h) => a + of(h), 0);

export function holdingGroups(holdings: Holding[], prices: Record<string, number> | null): HoldingGroup[] {
  const byAsset = new Map<string, Holding[]>();
  for (const h of holdings) byAsset.set(h.asset, [...(byAsset.get(h.asset) ?? []), h]);
  return [...byAsset].map(([asset, parts]) => {
    const quantity = sum(parts, (h) => h.quantity);
    const price = prices?.[asset.toUpperCase()];
    const free = quantity > 0 ? (sum(parts, (h) => h.taxFreeQuantity) / quantity) * 100 : 0;
    const open = parts.some((h) => h.open);
    const unclear = parts.find((h) => h.gap) ?? parts[0];
    const last = parts.filter((h) => h.quantity > 0).map((h) => h.allTaxFreeFrom).sort().at(-1);
    const differs = parts.some((h) => h.booked != null);
    // Mehr als gebucht: Für den Überschuss kennt niemand das Kaufdatum.
    const unknown = parts.some((h) => h.booked != null && h.quantity > h.booked);
    return {
      asset, quantity, parts, open, gap: open ? gapText(unclear) : '', fix: gapQuery(unclear),
      costEur: sum(parts, (h) => h.costEur),
      valueEur: price ? price * quantity : null,
      freePercent: Math.min(100, free),
      booked: differs ? sum(parts, (h) => h.booked ?? h.quantity) : null, inFutures: sum(parts, (h) => h.inFutures ?? 0),
      freeText: open ? '' : !last ? 'nichts mehr da' : unknown ? 'beim Rest fehlt der Kauf' : free >= 99.9999 ? 'alles steuerfrei' : `alles ab ${day(last)}`,
    };
  }).sort((a, b) => (b.valueEur ?? -1) - (a.valueEur ?? -1) || a.asset.localeCompare(b.asset));
}
