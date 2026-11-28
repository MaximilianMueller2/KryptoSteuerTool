import { ReviewPage } from './review-page';
import { el, flushOverview, setup, text } from '../testing';

const accounts = [
  { id: 'tr', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE', subAccount: null },
  { id: 'w', name: 'Wallet', type: 'Wallet', platform: 'Wallet', country: null, subAccount: null },
];
const item = (kind: string, actions: string[], tx: string) => ({
  id: `${kind}:${tx}`, kind, message: `Befund ${kind}`, transactionId: tx, assetId: null, accountId: 'tr', taxYear: 2026, actions,
});

describe('ReviewPage', () => {
  it('gruppiert Befunde mit Erklärung und markiert eine Auszahlung als eigenen Transfer', async () => {
    const { http, create } = setup(ReviewPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne('/api/review').flush({
      open: [item('TransactionNeedsReview', ['acknowledge'], 't2'), item('UnmatchedTransferOut', ['transfer-to-own-account'], 't1')],
      decisions: [],
    });
    flushOverview(http);
    await fixture.whenStable();

    const groups = [...(fixture.nativeElement as HTMLElement).querySelectorAll('section.panel')].map((s) => s.getAttribute('data-testid'));
    expect(groups).toEqual(['group-UnmatchedTransferOut', 'group-TransactionNeedsReview']);
    expect(text(fixture, 'group-UnmatchedTransferOut')).toContain('Auszahlungen ohne Ziel');
    expect(text(fixture, 'group-UnmatchedTransferOut')).toContain('steuerfrei');

    (el(fixture, 'own-transfer') as HTMLButtonElement).click();
    const put = http.expectOne('/api/review/transfers/t1/own-account');
    expect(put.request.body).toEqual({ targetAccountId: 'w' });
    put.flush({ transactionId: 't1', kind: 'TransferToOwnAccount', targetAccountId: 'w', note: null, createdAtUtc: '2026-10-20T10:00:00Z' });
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne('/api/review').flush({
      open: [],
      decisions: [{ transactionId: 't1', kind: 'TransferToOwnAccount', targetAccountId: 'w', note: null, createdAtUtc: '2026-10-20T10:00:00Z' }],
    });
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'empty')).not.toBeNull();
    expect(text(fixture, 'decisions')).toContain('Transfer auf eigenes Konto');
    expect(text(fixture, 'decisions')).toContain('Wallet');
  });

  it('bestätigt alle Prüfbuchungen auf einmal', async () => {
    const { http, create } = setup(ReviewPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne('/api/review').flush({
      open: [item('TransactionNeedsReview', ['acknowledge'], 't1'), item('TransactionNeedsReview', ['acknowledge'], 't2')],
      decisions: [],
    });
    flushOverview(http);
    await fixture.whenStable();

    expect(text(fixture, 'acknowledge-all')).toContain('Alle 2');
    (el(fixture, 'acknowledge-all') as HTMLButtonElement).click();
    http.expectOne('/api/review/transactions/t1/acknowledge').flush({});
    http.expectOne('/api/review/transactions/t2/acknowledge').flush({});
    http.expectOne('/api/review').flush({ open: [], decisions: [] });
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'empty')).not.toBeNull();
  });

  it('verlinkt bei fehlenden Kursen auf die Kursseite', async () => {
    const { http, create } = setup(ReviewPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne('/api/review').flush({ open: [item('MissingPrice', [], 't3')], decisions: [] });
    flushOverview(http);
    await fixture.whenStable();

    const link = el(fixture, 'group-MissingPrice')!.querySelector('a') as HTMLAnchorElement;
    expect(link.getAttribute('href')).toBe('/kurse');
  });

  it('zeigt Fehler beim Speichern einer Entscheidung', async () => {
    const { http, create } = setup(ReviewPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne('/api/review').flush({ open: [item('UnmatchedTransferOut', ['transfer-to-own-account'], 't1')], decisions: [] });
    flushOverview(http);
    await fixture.whenStable();

    (el(fixture, 'own-transfer') as HTMLButtonElement).click();
    http.expectOne('/api/review/transfers/t1/own-account').flush({ detail: 'Zielkonto nicht gefunden.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('Zielkonto');
  });

  it('kürzt lange Gruppen auf drei Einträge und zeigt auf Wunsch alle', async () => {
    const { http, create } = setup(ReviewPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne('/api/review').flush({
      open: [1, 2, 3, 4, 5].map((n) => ({ ...item('TransactionNeedsReview', ['acknowledge'], `t${n}`), message: `Buchung zur Prüfung: Vorgang ${n}` })),
      decisions: [],
    });
    flushOverview(http);
    await fixture.whenStable();

    const items = () => (fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="item"]');
    expect(items().length).toBe(3);
    expect(items()[0].textContent).not.toContain('Buchung zur Prüfung');
    expect(text(fixture, 'acknowledge-all')).toContain('Alle 5');

    (el(fixture, 'show-all-TransactionNeedsReview') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(items().length).toBe(5);
  });
});
