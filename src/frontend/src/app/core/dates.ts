/** Tag in deutscher Zeit, z. B. „16.01.2025“. Für die Steuer zählt der Tag in Deutschland, egal wo der Browser gerade ist. */
export function germanDay(iso: string): string {
  return new Date(iso).toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'Europe/Berlin' });
}

const moment = new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', timeZone: 'Europe/Berlin' });

/** Tag und Uhrzeit in deutscher Zeit, gleich wo der Browser steht. Die `date`-Pipe kennt keine Namen von Zeitzonen und nähme die des Rechners. */
export function berlinMoment(iso: string): string {
  return moment.format(new Date(iso));
}
