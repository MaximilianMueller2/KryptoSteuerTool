const HOUR = 3_600_000;

/** Eine Analyse, die noch keinen Tag alt ist, wird nicht aus Versehen noch einmal bezahlt. `true`: starten. */
export function payAgain(last: string | null | undefined, now = Date.now()): boolean {
  const hours = last ? (now - Date.parse(last)) / HOUR : Infinity;
  if (hours >= 24) return true;
  const age = hours < 1 ? 'weniger als eine Stunde' : hours < 2 ? 'eine Stunde' : `${Math.floor(hours)} Stunden`;
  return confirm(`Die letzte Prüfung ist erst ${age} alt und zählt noch. Eine neue kann beim Anbieter wieder Geld kosten. Trotzdem neu prüfen?`);
}
