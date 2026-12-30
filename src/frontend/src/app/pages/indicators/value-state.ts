import { Signal, computed, effect, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Observable, catchError, distinctUntilChanged, finalize, map, of, startWith, switchMap, tap } from 'rxjs';
import { FactorView, IndicatorApi, IndicatorView, SignalRecord } from '../../core/api/indicator-api';
import { LastSeen } from '../../core/live/remembered';
import type { ClassId } from '../../core/navigation/areas';
import { poll } from '../../core/live/poll';
import { IndicatorStore } from './indicator-store';

/** Letzter Tag einer Ansicht, wie ihn auch der Überblick der Klasse nennt. */
const lastDay = (v: IndicatorView | null): string => (v ? new Date(Date.parse(v.start) + (v.days.at(-1) ?? 0) * 86_400_000).toISOString().slice(0, 10) : '');

interface Asked { value: string; day: string }
interface Loaded { view: IndicatorView | null; failed: boolean }
export interface ValueState { view: Signal<IndicatorView | null>; /** Bewertung, Stimmung und Umfeld; bei Coins immer `null`. */ factors: Signal<FactorView | null>; failed: Signal<boolean>; /** Zeugnisse, die zu diesem Wert gehören. */ records: Signal<SignalRecord[]>; retry: () => void }

/** Neue Schlusskurse kommen einmal am Tag, beim ersten Start fehlende Coins nach und nach. */
const REFRESH_MS = 60_000;

/** Indikatoren eines Werts: zeigt sofort den letzten Stand und lädt neu, wenn ein anderer gewählt ist oder es einen neuen Kurs gibt. */
export function valueState(kind: Signal<ClassId>, id: Signal<string>): ValueState {
  const [api, store, seen] = [inject(IndicatorApi), inject(IndicatorStore), inject(LastSeen).values];
  const tries = signal(0);
  const board = computed(() => store.board(kind()));
  const day = computed(() => board()?.assets.find((a) => a.id === id().toLowerCase())?.day ?? '');

  // Der Überblick kommt meist erst nach der ersten Anfrage; nennt er denselben Tag, wäre eine zweite umsonst.
  let waiting = false;
  const same = (a: Asked, b: Asked): boolean => a.value === b.value && (a.day === b.day || (!a.day && waiting) || b.day === lastDay(loaded().view));
  const fetch = ({ value }: Asked): Observable<Loaded> => {
    const [k, i] = value.split('/');
    waiting = true;
    const name = `indicators/${k}/${i}`;
    const before: Loaded = { view: (seen.get(name) as IndicatorView | undefined) ?? null, failed: false };
    return store.view(k as ClassId, i).pipe(tap((v) => seen.set(name, v)), finalize(() => (waiting = false)), map((view): Loaded => ({ view, failed: false })), catchError(() => of<Loaded>({ ...before, failed: !before.view })), startWith(before));
  };
  const loaded: Signal<Loaded> = toSignal(toObservable(computed<Asked>(() => ({ value: `${kind()}/${id().toLowerCase()}/${tries()}`, day: day() }))).pipe(distinctUntilChanged(same), switchMap(fetch)), { initialValue: { view: null, failed: false } });

  // Beim ersten Start kommen die langen Reihen nach und nach; solange etwas fehlt, fragt die Seite nach.
  const rounds = signal(0);
  const fetchFactors = (key: string): Observable<FactorView | null> => {
    const [k, i] = key.split('/');
    if (k === 'crypto') return of(null);
    const name = `factors/${k}/${i}`;
    const before = (seen.get(name) as FactorView | undefined) ?? null;
    return api.factors(k as ClassId, i).pipe(tap((f) => seen.set(name, f)), catchError(() => of(before)), startWith(before));
  };
  const factors = toSignal(toObservable(computed(() => `${kind()}/${id().toLowerCase()}/${rounds()}`)).pipe(distinctUntilChanged(), switchMap(fetchFactors)), { initialValue: null });

  effect(() => store.load(kind()));
  poll(REFRESH_MS, () => {
    store.load(kind());
    if (kind() !== 'crypto' && (!factors() || factors()!.missing.length)) rounds.update((n) => n + 1);
    return null;
  }, () => undefined);
  return {
    view: computed(() => loaded().view), factors, failed: computed(() => loaded().failed), records: computed(() => (loaded().view?.monthly ? board()?.monthRecords : board()?.records) ?? []), retry: () => tries.update((n) => n + 1),
  };
}
