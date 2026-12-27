import { ActivatedRoute } from '@angular/router';
import { SocialPost, SocialView } from '../../../core/api/social-api';
import { el, setup, text } from '../../../testing';
import { SocialFeed } from './social-feed';

const post = (i: number): SocialPost => ({ platform: 'X', handle: 'WatcherGuru', name: 'Watcher.Guru', atUtc: '2026-12-26T18:00:00Z', text: `Meldung ${i}`, url: `https://x.com/WatcherGuru/status/${i}` });
const view = (change: Partial<SocialView> = {}): SocialView => ({
  hasKey: true, accounts: [{ platform: 'X', handle: 'WatcherGuru', name: 'Watcher.Guru', checkedAtUtc: null, error: null }, { platform: 'X', handle: 'weg', name: null, checkedAtUtc: null, error: 'Gibt es auf X nicht oder nicht öffentlich.' }],
  posts: [], dailyPosts: 50, readToday: 12, readMonth: 340, costUsd: 1.7, postUsd: 0.005, error: null, ...change,
});

describe('SocialFeed', () => {
  function open(first: SocialView, fragment: string | null = null) {
    const { http, create } = setup(SocialFeed, [{ provide: ActivatedRoute, useValue: { snapshot: { fragment } } }]);
    const fixture = create();
    fixture.detectChanges();
    const answer = (v: SocialView) => {
      http.expectOne('/api/social/refresh').flush(v);
      fixture.detectChanges();
    };
    answer(first);
    return { http, fixture, answer };
  }

  it('zeigt die neuesten Beiträge als Text mit sicherem Verweis und den Rest auf Wunsch', () => {
    const { fixture } = open(view({ posts: [{ ...post(0), text: '<b>fett</b>' }, ...Array.from({ length: 11 }, (_, i) => post(i + 1))] }));
    const posts = () => fixture.nativeElement.querySelectorAll('[data-testid="x-post"]') as NodeListOf<HTMLElement>;
    expect(posts()).toHaveLength(5);
    expect(posts()[0].querySelector('b')).toBeNull();
    expect(posts()[0].querySelector('a')!.rel).toBe('noopener noreferrer');
    el(fixture, 'x-all')!.click();
    fixture.detectChanges();
    expect(posts()).toHaveLength(12);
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
    answer(view({ posts: [post(1)] }));
    expect(el(fixture, 'x-key')).toBeNull();
    expect(text(fixture, 'x-post')).toContain('Meldung 1');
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

  it('liest Telegram ohne Schlüssel und kürzt lange Beiträge', async () => {
    const channel = { platform: 'Telegram' as const, handle: 'AshCryptoTG', name: 'Ash Crypto', checkedAtUtc: null, error: null };
    const { http, fixture, answer } = open(view({ hasKey: false, accounts: [channel], posts: [{ ...post(1), platform: 'Telegram', name: 'Ash Crypto', url: 'https://t.me/AshCryptoTG/1', text: 'x'.repeat(400) }, post(2)] }));
    expect(text(fixture, 'x-post')).toContain('Ash Crypto auf Telegram, 26.12.');
    expect(fixture.nativeElement.querySelectorAll('.long')).toHaveLength(1);
    el(fixture, 'x-setup')!.click();
    fixture.detectChanges();
    expect(text(fixture, 'telegram-account')).toContain('@AshCryptoTG');
    expect(el(fixture, 'x-account')).toBeNull();
    await fixture.whenStable();
    const field = el(fixture, 'telegram-handle') as HTMLInputElement;
    field.value = 't.me/neu';
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    fixture.detectChanges();
    el(fixture, 'telegram-add')!.click();
    http.expectOne((r) => r.url === '/api/social/accounts' && r.body.platform === 'Telegram' && r.body.handle === 't.me/neu').flush(null);
    answer(view({ accounts: [channel, { ...channel, handle: 'neu' }] }));
    expect(fixture.nativeElement.querySelectorAll('[data-testid="telegram-account"]')).toHaveLength(2);
  });

  it('meldet ein leeres Guthaben und zeigt weiter, was gespeichert ist', () => {
    const { fixture } = open(view({ error: 'Das Guthaben bei X reicht nicht.', posts: [post(1)] }));
    expect(text(fixture, 'x-failed')).toContain('Guthaben');
    expect(text(fixture, 'x-post')).toContain('Meldung 1');
  });
});
