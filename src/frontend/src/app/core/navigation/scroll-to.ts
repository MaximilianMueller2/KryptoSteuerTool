/** So lange darf eine Seite brauchen, bis der Abschnitt da ist. */
const WAIT_MS = 8000;
let stop: (() => void) | undefined;

/** Springt zu einem Abschnitt, auch wenn die Seite ihn erst nach dem Laden zeigt. Bewegt man die Seite vorher selbst, bleibt sie dort. */
export function scrollToSection(document: Document, id: string): void {
  stop?.();
  const jump = (): boolean => {
    const target = document.getElementById(id);
    target?.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
    return target !== null;
  };
  if (jump()) return;
  const observer = new MutationObserver(() => {
    if (jump()) stop?.();
  });
  const end = (): void => {
    observer.disconnect();
    clearTimeout(timer);
    for (const e of ['wheel', 'touchmove', 'keydown']) document.removeEventListener(e, end);
    stop = undefined;
  };
  const timer = setTimeout(end, WAIT_MS);
  for (const e of ['wheel', 'touchmove', 'keydown']) document.addEventListener(e, end, { passive: true });
  stop = end;
  observer.observe(document.body, { childList: true, subtree: true });
}
