/** Tag in deutscher Zeit, z. B. „16.01.2025“. Für die Steuer zählt der Tag in Deutschland, egal wo der Browser gerade ist. */
export function germanDay(iso: string): string {
  return new Date(iso).toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'Europe/Berlin' });
}
