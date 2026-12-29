/** Führt `run` aus, sobald die Seite zu sehen ist: sofort oder beim Zurückkehren. Im verborgenen Fenster läuft bis dahin kein Zeitgeber. Zurück kommt das Abbestellen. */
export function whenVisible(document: Document, run: () => void): () => void {
  if (document.visibilityState === 'visible') {
    run();
    return () => undefined;
  }
  const check = () => {
    if (document.visibilityState !== 'visible') return;
    stop();
    run();
  };
  const stop = () => document.removeEventListener('visibilitychange', check);
  document.addEventListener('visibilitychange', check);
  return stop;
}
