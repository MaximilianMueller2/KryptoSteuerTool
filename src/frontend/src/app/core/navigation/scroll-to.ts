/** So lange darf eine Seite brauchen, bis der Abschnitt da ist. */
const WAIT_MS = 8000;
/** Wer selbst blättert, tippt oder klickt, will nicht mehr versetzt werden. */
const OWN_MOVES = ['wheel', 'touchmove', 'keydown', 'pointerdown'];
let stop: (() => void) | undefined;

/** So lange rückt die Seite nach, wenn darüber noch etwas dazukommt. */
const FOLLOW_MS = 6000;

/** Springt zu einem Abschnitt, auch wenn die Seite ihn erst nach dem Laden zeigt oder darüber noch etwas lädt. Bewegt man die Seite selbst, bleibt sie dort. Von mehreren zählt der erste, den es gibt. */
export function scrollToSection(document: Document, ...ids: string[]): void {
  stop?.();
  const view = document.defaultView;
  const Sizes = view?.ResizeObserver as typeof ResizeObserver | undefined;
  let at: number | null = null;
  const jump = (): boolean => {
    const target = ids.map((id) => document.getElementById(id)).find((e) => !!e);
    if (!target) return false;
    // Nur wenn sich der Abschnitt verschoben hat; sonst begänne die laufende Bewegung von vorn.
    const top = Math.round(target.getBoundingClientRect().top + (view?.scrollY ?? 0));
    if (top !== at) target.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
    at = top;
    return true;
  };
  const follow = (): void => {
    observer.disconnect();
    clearTimeout(timer);
    if (!Sizes) return end();
    sizes = new Sizes(() => jump());
    sizes.observe(document.body);
    timer = setTimeout(end, FOLLOW_MS);
  };
  let sizes: ResizeObserver | undefined;
  const observer = new MutationObserver(() => {
    if (jump()) follow();
  });
  const end = (): void => {
    observer.disconnect();
    sizes?.disconnect();
    clearTimeout(timer);
    for (const e of OWN_MOVES) document.removeEventListener(e, end);
    stop = undefined;
  };
  let timer = setTimeout(end, WAIT_MS);
  for (const e of OWN_MOVES) document.addEventListener(e, end, { passive: true });
  stop = end;
  if (jump()) follow();
  else observer.observe(document.body, { childList: true, subtree: true });
}
