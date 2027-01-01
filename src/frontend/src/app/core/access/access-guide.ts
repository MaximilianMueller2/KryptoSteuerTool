import { Observable } from 'rxjs';

/** Ein Zugang, den der Nutzer einmal einrichtet: was er bringt, wo man ihn holt, was man einträgt. */
export interface AccessGuide {
  /** Kurzer Name für den Fortschritt und den Kopf des Fensters. */
  name: string;
  /** Erster Schritt: etwas auf einer fremden Seite holen. Fehlt er, beginnt es mit dem Eintragen. */
  get?: { heading: string; lead: string; todo: string[]; site: { url: string; label: string }; facts: string[] };
  enter: { heading: string; lead: string; label: string; type: 'password' | 'email'; placeholder?: string; facts: string[] };
  save: (value: string) => Observable<unknown>;
  /** Was nach dem Speichern gilt. */
  done: { heading: string; lead: string };
}
