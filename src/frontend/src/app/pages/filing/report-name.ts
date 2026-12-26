/** Anzeigename eines Krypto-Reports. Früher hieß er ohne eigene Bezeichnung „Steuererklärung <Jahr>“ und war so leicht mit der Steuererklärung zu verwechseln. */
export function reportName(report: { year: number; label?: string | null }): string {
  const label = report.label?.trim();
  return !label || label === `Steuererklärung ${report.year}` ? `Krypto-Report ${report.year}` : label;
}
