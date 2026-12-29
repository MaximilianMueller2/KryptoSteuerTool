import { aftermath, ago, headlines, mood, moveText, newsOf, withoutFlags } from './news-readings';
import { newsItem, reaction } from './testing';

const at = (hours: number) => new Date(Date.now() - hours * 3_600_000).toISOString();

describe('Meldungen lesen', () => {
  it('nennt das Alter', () => {
    const now = Date.parse('2026-12-28T12:00:00Z');
    expect(['2026-12-28T11:59:40Z', '2026-12-28T11:18:00Z', '2026-12-28T00:00:00Z', '2026-12-27T01:00:00Z', '2026-12-26T01:00:00Z'].map((t) => ago(t, now))).toEqual(['gerade eben', 'vor 42 Min.', 'vor 12 Std.', 'vor 1 Tag', 'vor 2 Tagen']);
  });

  it('zieht eigene Coins und Marktbewegendes vor, zeigt aber nach Zeit', () => {
    const items = [
      newsItem({ title: 'Meinung', isNews: false, atUtc: at(0) }), newsItem({ title: 'Bunker', topic: 'Other', tone: 'Open', atUtc: at(1) }), newsItem({ title: 'Somalia', topic: 'Law', tone: 'Open', atUtc: at(2) }),
      newsItem({ title: 'Fed', atUtc: at(3) }), newsItem({ title: 'Solana', topic: 'Funds', coins: ['SOL'], atUtc: at(30) }), newsItem({ title: 'alt', atUtc: at(60) }),
    ];
    expect(headlines(items, ['SOL'], 2).map((i) => i.title)).toEqual(['Fed', 'Solana']);
    expect(headlines(items, [], 2).map((i) => i.title)).toEqual(['Somalia', 'Fed']);
  });

  it('zeigt je Coin, was ihn oder alle betrifft', () => {
    const items = [newsItem({ title: 'alle' }), newsItem({ title: 'eth', topic: 'Funds', coins: ['ETH'] }), newsItem({ title: 'btc-kurs', topic: 'Price', coins: ['BTC'] }), newsItem({ title: 'krieg', topic: 'Conflict', coins: ['BTC'] }), newsItem({ title: 'klatsch', topic: 'Other' })];
    expect(newsOf(items, 'SOL').map((i) => i.title)).toEqual(['alle', 'krieg']);
    expect(newsOf(items, 'BTC').map((i) => i.title)).toEqual(['alle', 'btc-kurs', 'krieg']);
  });

  it('nennt die Lage nur bei genug Meldungen gut oder schlecht', () => {
    expect([[1, 0], [2, 2], [5, 1], [1, 4]].map(([good, bad]) => mood({ good, bad, open: 9 }).word)).toEqual(['nichts Eindeutiges', 'gemischt', 'eher gut', 'eher schlecht']);
  });

  it('erkennt, ob schnelles Reagieren früher etwas brachte', () => {
    expect(aftermath(reaction()).lesson).toContain('keinen Vorteil');
    expect(aftermath(reaction({ after: [{ days: 1, up: 0.7, usual: 0.5 }] })).lesson).toContain('öfter aufwärts');
    expect(aftermath(reaction({ from: 0, cases: 0, after: [] })).note).toBe('Gewöhnlich, zuletzt schwankte der Kurs etwa 3,0 % am Tag.');
    expect(aftermath(reaction({ cases: 4, after: [] })).note).toContain('zu wenige');
  });

  it('gibt einer Bewegung, die auf null rundet, keine Richtung', () => {
    expect(moveText(newsItem({ move: { symbol: 'BTC', percent: 0.03 } }))).toBe('BTC ±0,0 %');
    expect(moveText(newsItem({ move: null }))).toBeNull();
  });

  it('lässt Flaggen am Anfang weg, weil Windows sie nur als Buchstaben zeigt', () => {
    expect(withoutFlags('🇺🇸🇨🇺 Bitcoin falls')).toBe('Bitcoin falls');
    expect(withoutFlags('US jobs 🚀')).toBe('US jobs 🚀');
  });
});
