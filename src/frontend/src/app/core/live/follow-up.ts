import { Observable } from 'rxjs';
import { poll } from './poll';

const AGAIN_MS = 2000;
/** Danach gilt auch eine unvollständige Antwort: Eine Quelle ist dann wohl gestört. */
const TRIES = 20;

/**
 * Das Backend wartet nie lange auf fremde Quellen und meldet lieber, dass noch etwas fehlt. Hier wird dann nachgefragt, bis alles da ist.
 * `partial`: Auch Unvollständiges schon zeigen. Zurück kommt die Funktion, die jede Antwort entgegennimmt.
 */
export function followUp<T>(open: (value: T) => boolean, request: () => Observable<T>, take: (value: T) => void, partial = true): (value: T) => void {
  let left = TRIES;
  let again = false;
  const accept = (value: T) => {
    again = open(value) && left-- > 0;
    if (!again) left = TRIES;
    if (!again || partial) take(value);
  };
  poll(AGAIN_MS, () => (again ? request() : null), accept);
  return accept;
}
