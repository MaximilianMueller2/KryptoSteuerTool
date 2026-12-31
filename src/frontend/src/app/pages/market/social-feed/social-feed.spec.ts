import { ActivatedRoute } from '@angular/router';
import { NewsItem } from '../../../core/api/news-api';
import { SocialView } from '../../../core/api/social-api';
import { newsItem, newsView } from '../../../core/news/testing';
import { el, setup, text } from '../../../testing';
import { SocialFeed } from './social-feed';

const view = (change: Partial<SocialView> = {}): SocialView => ({
  hasKey: true, accounts: [{ platform: 'X', handle: 'WatcherGuru', name: 'Watcher.Guru', checkedAtUtc: null, error: null, verified: null }, { platform: 'X', handle: 'weg', name: null, checkedAtUtc: null, error: 'Gibt es auf X nicht oder nicht öffentlich.', verified: null }],
  feeds: [{ handle: 'fed', name: 'US-Notenbank (Fed)', about: 'Zinsentscheide', site: 'https://www.federalreserve.gov/', on: true, error: null }],
  posts: [], dailyPosts: 50, readToday: 12, readMonth: 340, costUsd: 1.7, postUsd: 0.005, error: null, ...change,
});

describe('SocialFeed', () => {
  function open(first: SocialView, fragment: string | null = null, items: NewsItem[] = []) {
    const { http, create } = setup(SocialFeed, [{ provide: ActivatedRoute, useValue: { snapshot: { fragment } } }]);
    const fixture = create();
    fixture.detectChanges();
    const answer = (v: SocialView) => {
      http.expectOne('/api/social/refresh').flush(v);
      for (const r of http.match('/api/news/BTC')) if (!r.cancelled) r.flush(newsView({ items }));
      fixture.detectChanges();
    };
    answer(first);
    return { http, fixture, answer };
  }

  it('trennt Nachrichten von Meinungen und filtert nach Thema', () => {
    const items = [newsItem({ title: 'Mond bald!', isNews: false, topic: 'Other', tone: 'Open' }), newsItem({ title: '<b>fett</b>', topic: 'Conflict', tone: 'Bad' }), ...Array.from({ length: 9 }, (_, i) => newsItem({ title: `Meldung ${i}` }))];
    const { fixture } = open(view(), null, items);
    const posts = () => [...fixture.nativeElement.querySelectorAll('[data-testid="news-item"]')] as HTMLElement[];
    const choose = (id: string) => { el(fixture, id)!.click(); fixture.detectChanges(); };
    expect(posts()).toHaveLength(8);
    expect(posts()[0].querySelector('b')).toBeNull();
    expect(posts()[0].querySelector('a')!.rel).toBe('noopener noreferrer');
    choose('x-all');
    expect(posts()).toHaveLength(10);
    choose('topic-Conflict');
    expect(posts().map((p) => p.querySelector('a')!.textContent)).toEqual(['<b>fett</b>']);
    choose('topic-opinions');
    expect(posts().map((p) => p.querySelector('a')!.textContent)).toEqual(['Mond bald!']);
    expect(el(fixture, 'topic-Law')).toBeNull();
  });

  it('bietet lange Beiträge ganz an', () => {
    const { fixture } = open(view(), null, [newsItem({ text: 'x'.repeat(400) }), newsItem({ title: 'kurz', text: 'kurz' })]);
    expect(fixture.nativeElement.querySelectorAll('ks-news-items details')).toHaveLength(1);
  });

  it('richtet X ein und nennt vorher, dass es Geld kostet', async () => {
    const { http, fixture, answer } = open(view({ hasKey: false, accounts: [] }), 'x');
    expect(text(fixture, 'x')).toContain('etwa einen halben Cent je Beitrag');
    await fixture.whenStable();
    const field = el(fixture, 'x-key') as HTMLInputElement;
    field.value = ' geheim ';
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    el(fixture, 'x-save')!.click();
    http.expectOne((r) => r.url === '/api/social/key' && r.body.key === 'geheim').flush(null);
    answer(view());
    expect(el(fixture, 'x-key')).toBeNull();
  });

  it('verwaltet Konten und zeigt Verbrauch und fehlende Konten', () => {
    const { http, fixture, answer } = open(view());
    el(fixture, 'x-setup')!.click();
    fixture.detectChanges();
    expect(text(fixture, 'x-used')).toBe('Heute gelesen: 12. Letzte 30 Tage: 340, etwa 1,70 $.');
    expect(text(fixture, 'x')).toContain('Gibt es auf X nicht');
    fixture.nativeElement.querySelector('[data-testid="x-account"] button').click();
    http.expectOne({ method: 'DELETE', url: '/api/social/accounts/X/WatcherGuru' }).flush({ detail: 'Klappt nicht.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect(text(fixture, 'x-account-error')).toContain('Klappt nicht.');
    fixture.nativeElement.querySelector('[data-testid="x-account"] button').click();
    http.expectOne('/api/social/accounts/X/WatcherGuru').flush(null);
    answer(view({ accounts: [] }));
    expect(el(fixture, 'x-account')).toBeNull();
  });

  it('fügt Telegram-Kanäle ohne Schlüssel hinzu', async () => {
    const channel = { platform: 'Telegram' as const, handle: 'bloomberg', name: 'Bloomberg', checkedAtUtc: null, error: null, verified: true };
    const { http, fixture, answer } = open(view({ hasKey: false, accounts: [channel] }));
    el(fixture, 'x-setup')!.click();
    fixture.detectChanges();
    expect(text(fixture, 'telegram-account')).toContain('@bloomberg');
    expect(el(fixture, 'x-account')).toBeNull();
    await fixture.whenStable();
    const field = el(fixture, 'telegram-handle') as HTMLInputElement;
    field.value = 't.me/neu';
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    fixture.detectChanges();
    el(fixture, 'telegram-add')!.click();
    http.expectOne((r) => r.url === '/api/social/accounts' && r.body.platform === 'Telegram' && r.body.handle === 't.me/neu').flush(null);
    answer(view({ accounts: [channel, { ...channel, handle: 'neu', verified: false }] }));
    const rows = [...fixture.nativeElement.querySelectorAll('[data-testid="telegram-account"]')].map((r) => (r as HTMLElement).textContent);
    expect(rows).toHaveLength(2);
    expect(rows[0]).toContain('bestätigt');
    expect(rows[0]).not.toContain('nicht bestätigt');
    expect(rows[1]).toContain('nicht bestätigt');
  });

  it('hängt spätere Meldungen zum selben Vorgang an die schnellste', () => {
    const more = [{ title: 'Island leader ready to talk', name: 'Bloomberg', url: 'https://t.me/bloomberg/1', atUtc: new Date().toISOString() }];
    const { fixture } = open(view(), null, [newsItem({ title: 'Strikes hit island', more }), newsItem({ title: 'Allein' })]);
    expect(fixture.nativeElement.querySelectorAll('[data-testid="news-item"]')).toHaveLength(2);
    expect(fixture.nativeElement.querySelectorAll('[data-testid="news-related"]')).toHaveLength(1);
    expect(text(fixture, 'news-related')).toContain('Eine weitere Meldung dazu');
    expect(text(fixture, 'news-related')).toContain('Island leader ready to talk');
  });

  it('schaltet amtliche Quellen ab', () => {
    const { http, fixture, answer } = open(view());
    el(fixture, 'x-setup')!.click();
    fixture.detectChanges();
    el(fixture, 'feed-fed')!.querySelector('input')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/social/accounts/Feed/fed' }).flush(null);
    answer(view({ feeds: [{ ...view().feeds[0], on: false }] }));
    expect(el(fixture, 'feed-fed')!.querySelector('input')!.checked).toBe(false);
  });

  it('meldet ein leeres Guthaben und zeigt weiter, was gespeichert ist', () => {
    const { fixture } = open(view({ error: 'Das Guthaben bei X reicht nicht.' }), null, [newsItem()]);
    expect(text(fixture, 'x-failed')).toContain('Guthaben');
    expect(text(fixture, 'news-item')).toContain('Fed cuts');
  });
});
