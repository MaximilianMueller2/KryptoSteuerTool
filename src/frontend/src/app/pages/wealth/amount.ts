/** Liest einen Betrag, wie man ihn in Deutschland schreibt („1.234,56“), aber auch „1234.56“. `null`, wenn es keine Zahl ist. */
export function parseAmount(text: string): number | null {
  const t = text.replace(/[\s€]/g, '');
  const normalized = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : /^\d{1,3}(\.\d{3})+$/.test(t) ? t.replace(/\./g, '') : t;
  return /^\d+(\.\d+)?$/.test(normalized) ? Number(normalized) : null;
}
