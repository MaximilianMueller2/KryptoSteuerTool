/**
 * Liest einen Betrag so, wie er auf Bescheinigungen steht: „41.234,56“, „41234,56“, „41.234“ oder „41234.56“. Leer ergibt `null`,
 * Unlesbares `undefined` (dann bleibt der alte Wert und das Feld meldet den Fehler).
 */
export function parseAmount(text: string): number | null | undefined {
  const t = text.replace(/[\s€]/g, '').replace(/^[−–]/, '-');
  if (t === '') return null;
  let normal: string;
  if (/^-?(\d+|\d{1,3}(\.\d{3})+),\d{1,2}$/.test(t)) normal = t.replace(/\./g, '').replace(',', '.');
  else if (/^-?\d{1,3}(\.\d{3})+$/.test(t)) normal = t.replace(/\./g, '');
  else if (/^-?\d+(\.\d{1,2})?$/.test(t)) normal = t;
  else return undefined;
  return Number(normal);
}

export function formatAmount(value: number | null | undefined, whole = false): string {
  if (value === null || value === undefined) return '';
  return value.toLocaleString('de-DE', whole || Number.isInteger(value) ? { maximumFractionDigits: 0 } : { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}
