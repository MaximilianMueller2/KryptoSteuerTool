/** Ausschnitt eines Schaubilds als Tagesindex, beide Enden eingeschlossen. Reine Funktionen. */
export interface Span { from: number; to: number }

export const MIN_DAYS = 7;

export function clampSpan(span: Span, bounds: Span): Span {
  const min = Math.min(MIN_DAYS, bounds.to - bounds.from);
  let [from, to] = [Math.round(Math.min(span.from, span.to)), Math.round(Math.max(span.from, span.to))];
  if (to - from < min) {
    from = Math.round((from + to) / 2 - min / 2);
    to = from + min;
  }
  if (to > bounds.to) [from, to] = [Math.min(from, bounds.to - min), bounds.to];
  if (from < bounds.from) [from, to] = [bounds.from, Math.max(to, bounds.from + min)];
  return { from, to };
}

/** `factor` unter 1 vergrößert; der Tag `anchor` bleibt an seiner Stelle. */
export function zoomSpan(span: Span, bounds: Span, factor: number, anchor: number): Span {
  return clampSpan({ from: anchor - (anchor - span.from) * factor, to: anchor + (span.to - anchor) * factor }, bounds);
}

export function moveSpan(span: Span, bounds: Span, days: number): Span {
  const by = Math.round(Math.min(bounds.to - span.to, Math.max(bounds.from - span.from, days)));
  return { from: span.from + by, to: span.to + by };
}

/** Die letzten `days` Tage vor `now`; reicht das Schaubild in die Zukunft, zusätzlich ein Viertel davon. */
export function presetSpan(days: number | null, bounds: Span, now: number): Span {
  return days === null ? bounds : clampSpan({ from: now - days, to: now + Math.round(days / 4) }, bounds);
}
