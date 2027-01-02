import { AccountLedgerStatus, Connection } from '../../../core/api/models';
import { WealthPlace, WealthPosition, WealthView } from '../../../core/api/wealth-api';
import { germanDay } from '../../../core/dates';
import { StaleAccount, ago, freshAt } from '../../../core/freshness/stale-accounts';
import { apiOf, platformLabel, providerOf } from '../../accounts/account-catalog';
import { classInfo, dayIn, isOutdated, mergeCoins } from '../wealth-classes';

const DAY_MS = 86_400_000;

/** `live`: hält sich selbst aktuell; `warn`: hier fehlt etwas; `plain`: Stand aus Datei oder eigener Angabe. */
export type Tone = 'live' | 'warn' | 'plain';
/** Was den Stand verbessert: Abruf prüfen, neuen Export holen, Konto verbinden, eigene Angabe erneuern. */
export type Step = 'check' | 'upload' | 'connect' | 'review';

export interface Place {
  key: string;
  accountId: string | null;
  name: string;
  /** Anbieter für das Logo; leer bei selbst Eingetragenem. */
  provider: string;
  logo?: string;
  icon: string;
  /** `null`: kein Wert bekannt. */
  valueEur: number | null;
  /** Anteil an allem, was einen Wert hat, in Prozent. */
  share: number;
  /** So viele Positionen haben keinen Kurs und fehlen im Wert. */
  unpriced: number;
  /** Größte zuerst. */
  positions: WealthPosition[];
  tone: Tone;
  stand: string;
  step: Step | null;
}

export interface Places { places: Place[]; empty: Place[]; /** Anteil am Vermögen, der sich selbst aktuell hält, in Prozent. */ live: number; debt: boolean }

const time = new Intl.DateTimeFormat('de-DE', { hour: '2-digit', minute: '2-digit', timeZone: 'Europe/Berlin' });

/** „heute 09:12“, sonst „28.12.2026“. */
export function momentText(iso: string, now: number): string {
  const day = germanDay(iso);
  return day === germanDay(new Date(now).toISOString()) ? `heute ${time.format(new Date(iso))}` : day;
}

/** Wo das Vermögen liegt: je Konto und je eigenem Eintrag ein Ort, der größte zuerst. Schulden liegen nirgends und zählen nicht mit. */
export function placesOf(view: WealthView, ledger: AccountLedgerStatus[], stale: StaleAccount[], connections: Connection[], now: number): Places {
  const positions = view.groups.filter((g) => g.class !== 'Debt').flatMap((g) => g.positions);
  const known = new Set((view.places ?? []).map((p) => p.accountId));
  const all: Place[] = [
    ...(view.places ?? []).map((p) => {
      const provider = providerOf(p.platform, p.type);
      return {
        key: p.accountId, accountId: p.accountId, name: p.account, provider: platformLabel(p.platform, p.type) || p.account, logo: provider.logo, icon: '',
        ...sum(positions.filter((x) => x.accountId === p.accountId)), ...standOf(p, ledger.find((l) => l.accountId === p.accountId), stale.find((s) => s.id === p.accountId), connections.find((c) => c.accountId === p.accountId), readable(p, positions), now),
      };
    }),
    ...positions.filter((p) => !p.accountId || !known.has(p.accountId)).map((p) => ({
      key: p.possessionId ?? `${p.account}:${p.name}`, accountId: null, name: p.name, provider: '', icon: classInfo(p.class).icon, ...sum([p]),
      ...ownStand(p, now),
    })),
  ];
  const total = all.reduce((s, p) => s + Math.max(0, p.valueEur ?? 0), 0);
  const shared = all.map((p) => ({ ...p, share: total > 0 ? (Math.max(0, p.valueEur ?? 0) / total) * 100 : 0 })).sort((a, b) => (b.valueEur ?? -1) - (a.valueEur ?? -1) || a.name.localeCompare(b.name));
  return {
    places: shared.filter((p) => p.positions.length > 0), empty: shared.filter((p) => p.positions.length === 0),
    live: shared.filter((p) => p.tone === 'live').reduce((s, p) => s + p.share, 0), debt: view.groups.some((g) => g.class === 'Debt'),
  };
}

function ownStand(p: WealthPosition, now: number): Pick<Place, 'tone' | 'stand' | 'step'> {
  if (p.metal) return p.valuedOn || p.valueEur === null ? { tone: 'plain', stand: p.valuedOn ? `Kurs vom ${germanDay(p.valuedOn)}` : 'Kurs gerade nicht erreichbar', step: null } : { tone: 'live', stand: 'laufender Kurs', step: null };
  const old = isOutdated(p, dayIn(now));
  return { tone: old ? 'warn' : 'plain', stand: p.valuedOn ? `eingetragen am ${germanDay(p.valuedOn)}` : 'heute eingetragen', step: old ? 'review' : null };
}

function sum(positions: WealthPosition[]): Pick<Place, 'valueEur' | 'unpriced' | 'positions' | 'share'> {
  const values = positions.flatMap((p) => p.valueEur ?? []);
  return { valueEur: values.length ? values.reduce((s, v) => s + v, 0) : null, unpriced: positions.length - values.length, positions: mergeCoins(positions), share: 0 };
}

/** Netze, deren Stand die App aus der Blockchain liest. */
const CHAIN_COINS = ['BTC', 'ETH', 'SOL'];
/** Ob das Verbinden einer Wallet etwas bringt: bei anderen Coins nie, bei einer leeren schon. */
const readable = (p: WealthPlace, positions: WealthPosition[]) => {
  const own = positions.filter((x) => x.accountId === p.accountId);
  return p.type === 'Wallet' && (own.length === 0 || own.some((x) => CHAIN_COINS.includes(x.symbol ?? '')));
};

function standOf(p: WealthPlace, ledger: AccountLedgerStatus | undefined, stale: StaleAccount | undefined, connection: Connection | undefined, readableWallet: boolean, now: number): Pick<Place, 'tone' | 'stand' | 'step'> {
  const fresh = ledger && freshAt(ledger);
  const file = fresh ? `laut Export ${ago((now - Date.parse(fresh)) / DAY_MS)}` : p.lastBookingUtc ? `laut Buchungen bis ${germanDay(p.lastBookingUtc)}` : 'noch keine Daten';
  if (connection?.error) return { tone: 'warn', stand: `${connection.provider === 'scalable' ? 'Abruf gestört' : 'gerade nicht erreichbar'}, Stand ${p.atUtc ? momentText(p.atUtc, now) : file}`, step: 'check' };
  if (p.type === 'Bank' && p.source === 'Bookings') return { tone: 'plain', stand: connection ? 'noch nicht abgerufen' : 'noch nicht verbunden', step: connection ? 'check' : 'connect' };
  const able = readableWallet || !!apiOf(p.platform) || !!providerOf(p.platform, p.type).script;
  const upload = stale && stale.reason !== 'failed';
  switch (p.source) {
    case 'Live': return { tone: 'live', stand: 'live', step: null };
    case 'Stored': return { tone: 'plain', stand: `Stand ${momentText(p.atUtc!, now)}`, step: null };
    case 'CashLive': return { tone: upload ? 'warn' : 'plain', stand: `Guthaben ${momentText(p.atUtc!, now)}${p.lastBookingUtc ? `, Depot ${file}` : ''}`, step: upload ? 'upload' : null };
    default:
      if (!p.lastBookingUtc) return { tone: 'plain', stand: file, step: able ? 'connect' : 'upload' };
      return { tone: upload ? 'warn' : 'plain', stand: file, step: connection ? (upload ? 'upload' : null) : apiOf(p.platform) || readableWallet ? 'connect' : upload ? 'upload' : providerOf(p.platform, p.type).script ? 'connect' : null };
  }
}
