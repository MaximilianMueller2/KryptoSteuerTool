import { NewsItem, NewsTone, NewsTopic, NewsView, Reaction } from '../api/news-api';
import { formatNumber } from '../charts/scales';

export const TOPICS: Record<NewsTopic, { label: string; icon: string }> = {
  Rates: { label: 'Zinsen & Geld', icon: 'account_balance' }, Conflict: { label: 'Krieg & Zölle', icon: 'public' }, Law: { label: 'Gesetze', icon: 'gavel' }, Funds: { label: 'Große Käufer', icon: 'account_balance_wallet' },
  Security: { label: 'Angriffe & Pannen', icon: 'gpp_maybe' }, Economy: { label: 'Wirtschaft', icon: 'factory' }, Price: { label: 'Kurs', icon: 'show_chart' }, Other: { label: 'Sonstiges', icon: 'article' },
};
export const TONES: Record<NewsTone, { label: string; icon: string } | null> = { Good: { label: 'eher gut für Kurse', icon: 'thumb_up' }, Bad: { label: 'eher schlecht für Kurse', icon: 'thumb_down' }, Open: null };

const HOUR = 3_600_000;
/** Auf eine Stelle gerundet; was dabei null wird, hat keine Richtung. */
const signedPercent = (v: number) => `${direction(v) > 0 ? '+' : direction(v) < 0 ? '−' : '±'}${formatNumber(Math.abs(v), 1)} %`;
export const direction = (v: number): number => (Math.abs(v) < 0.05 ? 0 : Math.sign(v));

/** „vor 5 Min.“, „vor 3 Std.“, „vor 1 Tag“, „vor 2 Tagen“. */
export function ago(atUtc: string, now = Date.now()): string {
  const minutes = Math.max(0, Math.floor((now - Date.parse(atUtc)) / 60_000));
  if (minutes < 1) return 'gerade eben';
  if (minutes < 60) return `vor ${minutes} Min.`;
  if (minutes < 24 * 60) return `vor ${Math.floor(minutes / 60)} Std.`;
  return minutes < 48 * 60 ? 'vor 1 Tag' : `vor ${Math.floor(minutes / 1440)} Tagen`;
}

/** Auswahl nach Wichtigkeit: Coins, Zinsen und alles mit klarer Richtung, dann der Rest; jeder Tag Alter kostet eine Stufe. Angezeigt wird sie nach Zeit. */
export function headlines(items: NewsItem[], max: number, now = Date.now()): NewsItem[] {
  const rank = (i: NewsItem) => (i.topic === 'Other' ? 3 : i.coins.length || i.topic === 'Rates' || i.tone !== 'Open' ? 1 : 2) + Math.floor((now - Date.parse(i.atUtc)) / (24 * HOUR));
  const fresh = items.filter((i) => i.isNews);
  const picked = fresh.map((item, at) => ({ item, at })).sort((a, b) => rank(a.item) - rank(b.item) || a.at - b.at).slice(0, max);
  return picked.sort((a, b) => a.at - b.at).map((p) => p.item);
}

/** Meldungen zu einem Coin: solche, die ihn nennen, und solche, die alle betreffen. */
export const newsOf = (items: NewsItem[], symbol: string): NewsItem[] => items.filter((i) => i.isNews && (i.coins.includes(symbol) || (i.coins.length === 0 && i.topic !== 'Other') || (i.topic !== 'Price' && i.topic !== 'Other' && i.coins.includes('BTC'))));

export function mood({ good, bad }: NewsView['balance']): { word: string; tone: 'good' | 'bad' | 'neutral' } {
  if (good + bad < 3 || Math.abs(good - bad) <= 1) return { word: good + bad < 3 ? 'nichts Eindeutiges' : 'gemischt', tone: 'neutral' };
  return good > bad ? { word: 'eher gut', tone: 'good' } : { word: 'eher schlecht', tone: 'bad' };
}

const percent = (share: number) => `${Math.round(share * 100)} %`;

/** Was auf ähnliche Bewegungen folgte, im Vergleich zum Üblichen. Unterschiede unter 10 Punkten sind Zufall und kein Grund zu handeln. */
export function aftermath(r: Reaction): { move: string; tone: 'good' | 'bad' | ''; note: string; rows: { label: string; up: string; share: number; usual: string; usualShare: number }[]; lesson: string } {
  const rows = r.after.map((a) => ({ label: a.days === 1 ? 'nach 1 Tag' : `nach ${a.days} Tagen`, up: percent(a.up), share: a.up * 100, usual: percent(a.usual), usualShare: a.usual * 100 }));
  const gaps = r.after.map((a) => a.up - a.usual);
  const lesson = gaps.every((g) => Math.abs(g) < 0.1) ? 'Kaum anders als an gewöhnlichen Tagen: Wer sofort reagierte, hatte früher keinen Vorteil.' : gaps.filter((g) => Math.abs(g) >= 0.1).every((g) => g > 0) ? 'Früher ging es danach etwas öfter aufwärts als sonst.' : gaps.filter((g) => Math.abs(g) >= 0.1).every((g) => g < 0) ? 'Früher ging es danach etwas öfter abwärts als sonst.' : 'Früher ging es danach mal öfter auf-, mal öfter abwärts als sonst.';
  const note = !r.from ? `Gewöhnlich, zuletzt schwankte der Kurs etwa ${formatNumber(r.usual, 1)} % am Tag.` : rows.length ? `Ungewöhnlich stark: ${r.cases} ähnliche Tage seit Beginn der Kurse.` : 'Ungewöhnlich stark, für einen Vergleich gab es zu wenige ähnliche Tage.';
  return { move: signedPercent(r.percent), tone: direction(r.percent) > 0 ? 'good' : direction(r.percent) < 0 ? 'bad' : '', note, rows, lesson };
}

export const moveText = (i: NewsItem): string | null => (i.move ? `${i.move.symbol} ${signedPercent(i.move.percent)}` : null);

/** Flaggen zeigt Windows nur als Buchstaben wie „US“; der Text nennt das Land ohnehin. */
export const withoutFlags = (title: string): string => title.replace(/[\u{1F1E6}-\u{1F1FF}]+\s*/gu, '').trim() || title;
