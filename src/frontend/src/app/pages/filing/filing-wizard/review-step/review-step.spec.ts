import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ReviewStep } from './review-step';
import { FilingDraft } from '../../filing-draft';
import { el, flushOverview, setup, text } from '../../../../testing';

const accounts = [
  { id: 'tr', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE', subAccount: null },
  { id: 'w', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC', subAccount: null },
];
const item = (kind: string, actions: string[], tx: string) => ({
  id: `${kind}:${tx}`, kind, message: `Buchung zur Prüfung: Befund ${kind}`, transactionId: tx, assetId: null, accountId: 'tr', taxYear: 2025, actions,
});

function create() {
  const { http, create } = setup(ReviewStep, [FilingDraft]);
  TestBed.inject(FilingDraft).year.set(2025);
  const fixture = create();
  fixture.componentRef.setInput('active', true);
  return { http, fixture };
}

const review = (http: HttpTestingController) => http.expectOne((r) => r.url === '/api/review');

describe('ReviewStep', () => {
  it('lädt die Punkte des gewählten Jahres gruppiert und markiert eine Auszahlung als eigenen Transfer', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review' && r.params.get('year') === '2025').flush({
      open: [item('TransactionNeedsReview', ['acknowledge'], 't2'), item('UnmatchedTransferOut', ['transfer-to-own-account'], 't1')],
      decisions: [], openings: [],
    });
    await fixture.whenStable();

    const groups = [...(fixture.nativeElement as HTMLElement).querySelectorAll('section.group')].map((s) => s.getAttribute('data-testid'));
    expect(groups).toEqual(['group-UnmatchedTransferOut', 'group-TransactionNeedsReview']);
    expect(text(fixture, 'group-TransactionNeedsReview')).not.toContain('Buchung zur Prüfung');

    // Kein Ziel vorbelegt: erst wählen, dann bestätigen.
    expect((el(fixture, 'own-transfer') as HTMLButtonElement).disabled).toBe(true);
    (el(fixture, 'target-Bitget') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(el(fixture, 'target-Trade Republic')).toBeNull();
    (el(fixture, 'own-transfer') as HTMLButtonElement).click();
    const put = http.expectOne('/api/review/transfers/t1/own-account');
    expect(put.request.body).toEqual({ targetAccountId: 'w' });
    put.flush({});
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [], decisions: [{ transactionId: 't1', kind: 'TransferToOwnAccount', targetAccountId: 'w', note: null, createdAtUtc: '2026-11-28T10:00:00Z' }], openings: [] });
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'empty')).not.toBeNull();
    expect(text(fixture, 'decisions')).toContain('Bitget');
  });

  it('bestätigt alle Prüfbuchungen auf einmal und kürzt lange Gruppen', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [1, 2, 3, 4].map((n) => item('TransactionNeedsReview', ['acknowledge'], `t${n}`)), decisions: [], openings: [] });
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="item"]').length).toBe(3);
    (el(fixture, 'acknowledge-all') as HTMLButtonElement).click();
    [1, 2, 3, 4].forEach((n) => http.expectOne(`/api/review/transactions/t${n}/acknowledge`).flush({}));
    http.expectOne((r) => r.url === '/api/review').flush({ open: [], decisions: [], openings: [] });
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'empty')).not.toBeNull();
  });

  it('ermittelt fehlende Kurse zuerst selbst und fragt nur nach dem Rest', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    const sol = { ...item('MissingPrice', [], 't3'), symbol: 'SOL', quantity: 2, atUtc: '2025-06-05T09:00:00+00:00', account: 'Bitget' };
    review(http).flush({ open: [{ ...sol, id: 'u', symbol: 'USDT' }, sol], decisions: [], openings: [] });
    await fixture.whenStable();
    expect(el(fixture, 'fetching')).not.toBeNull();

    http.expectOne('/api/prices/fill').flush({ added: 1, problem: null });
    // Nur ein Versuch je Durchgang, auch wenn weiter Kurse fehlen.
    review(http).flush({ open: [sol, { ...item('AssetBlocked', [], 't3'), symbol: 'SOL' }], decisions: [], openings: [] });
    flushOverview(http);
    await fixture.whenStable();

    http.expectNone('/api/prices/fill');
    expect(text(fixture, 'headline')).toBe('2 SOL 05.06.2025, 11:00 Uhr · Bitget');
    expect(el(fixture, 'eur')).not.toBeNull();
    expect(el(fixture, 'price-problem')).toBeNull();
    // Die angehaltene Berechnung ist nur die Folge und zählt nicht als eigener Punkt.
    expect(text(fixture, 'lead')).toContain('1 Punkt');
    expect(el(fixture, 'group-AssetBlocked')).toBeNull();
    expect(text(fixture, 'blocked')).toContain('SOL');
  });

  it('nennt nicht erreichbare Quellen und bietet einen neuen Versuch und die EZB-Datei an', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    const open = { open: [item('MissingPrice', [], 't3')], decisions: [], openings: [] };
    review(http).flush(open);
    http.expectOne('/api/prices/fill').flush({ added: 0, problem: 'Nicht erreichbar: Binance.' });
    review(http).flush(open);
    await fixture.whenStable();

    expect(text(fixture, 'price-problem')).toContain('Binance');
    expect(el(fixture, 'ecb-file')).not.toBeNull();
    expect(text(fixture, 'group-MissingPrice')).toContain('Befund MissingPrice');
    (el(fixture, 'price-retry') as HTMLButtonElement).click();
    http.expectOne('/api/prices/fill').flush({ detail: 'Datenbank nicht erreichbar.' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(text(fixture, 'price-problem')).toContain('Datenbank');
    (el(fixture, 'price-retry') as HTMLButtonElement).click();
    http.expectOne('/api/prices/fill').flush({ added: 1, problem: null });
    review(http).flush({ open: [], decisions: [], openings: [] });
    flushOverview(http);
    await fixture.whenStable();
    expect(el(fixture, 'empty')).not.toBeNull();
  });

  it('fragt bei Coins von vor dem Export nach dem Kauf und schlägt den Kurs von damals vor', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    const opening = (symbol: string, estimateEur: number | null) => ({
      ...item('UnknownAcquisition', ['opening-balance'], symbol), transactionId: null, accountId: 'w', assetId: symbol.toLowerCase(), symbol, quantity: 30,
      atUtc: '2025-01-15T23:30:00+00:00', account: 'Bitget', estimateEur,
    });
    const usdt = {
      accountId: 'w', account: 'Bitget', assetId: 'usdt', symbol: 'USDT', quantity: 200, heldAtUtc: '2025-01-10T10:00:00Z', acquiredAtUtc: '2025-01-10T10:00:00Z',
      costEur: 194.1, basis: 'Automatic', priceSource: 'EZB', origin: 'BeforeExport',
    };
    review(http).flush({ open: [opening('XRP', 71.5), opening('SHIB', 2)], decisions: [], openings: [usdt] });
    await fixture.whenStable();
    http.expectNone('/api/prices/fill');

    expect(text(fixture, 'group-UnknownAcquisition')).toContain('Kurs vom 16.01.2025 nehmen (71,50 €)');
    expect(text(fixture, 'opening-USDT')).toContain('von der App ermittelt');
    expect(el(fixture, 'opening-revoke')).toBeNull();

    // Eigene Angabe: Ein unlesbarer Betrag wird nicht verschluckt.
    const type = async (id: string, value: string) => {
      const field = el(fixture, id) as HTMLInputElement;
      field.value = value;
      field.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    expect((el(fixture, 'opening-date') as HTMLInputElement).max).toBe('2025-01-16');
    await type('opening-date', '2023-05-01');
    await type('opening-cost', 'ca. 40');
    expect((el(fixture, 'opening-save') as HTMLButtonElement).disabled).toBe(true);
    await type('opening-cost', '40,50');
    (el(fixture, 'opening-save') as HTMLButtonElement).click();
    const put = http.expectOne((r) => r.url === '/api/review/openings/w/xrp');
    expect(put.request.body).toEqual({ acquiredOn: '2023-05-01', costEur: 40.5 });
    put.flush(null);
    review(http).flush({ open: [opening('SHIB', 2)], decisions: [], openings: [usdt, { ...usdt, assetId: 'xrp', symbol: 'XRP', basis: 'Stated' }] });
    await fixture.whenStable();

    (el(fixture, 'opening-take') as HTMLButtonElement).click();
    const take = http.expectOne((r) => r.url === '/api/review/openings/w/shib');
    expect(take.request.body).toEqual({});
    take.flush(null);
    review(http).flush({ open: [], decisions: [], openings: [{ ...usdt, assetId: 'xrp', symbol: 'XRP', basis: 'Stated' }] });
    await fixture.whenStable();

    (el(fixture, 'opening-revoke') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/review/openings/w/xrp').flush(null);
    review(http).flush({ open: [], decisions: [], openings: [] });
  });

  it('übernimmt den Kurs von damals für alle Coins auf einmal', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    const opening = (n: string, estimateEur: number | null) => ({
      ...item('UnknownAcquisition', ['opening-balance'], n), accountId: 'w', assetId: n, symbol: n, quantity: 1, atUtc: '2025-01-15T10:00:00Z', estimateEur,
    });
    const open = { open: [opening('a', 1), opening('b', 2), opening('c', null)], decisions: [], openings: [] };
    review(http).flush(open);
    // Für c fehlt ein Kurs: erst selbst suchen.
    http.expectOne('/api/prices/fill').flush({ added: 0, problem: null });
    review(http).flush(open);
    await fixture.whenStable();

    expect(text(fixture, 'take-all')).toContain('Für alle 2');
    (el(fixture, 'take-all') as HTMLButtonElement).click();
    http.expectOne((r) => r.url === '/api/review/openings/w/a').flush(null);
    http.expectOne((r) => r.url === '/api/review/openings/w/b').flush(null);
    http.expectNone((r) => r.url === '/api/review/openings/w/c');
  });

  it('erklärt später aufgetauchte Coins und verkaufte ohne Herkunft und nimmt dafür eine Antwort an', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    const xrp = { accountId: 'w', assetId: 'xrp', symbol: 'XRP', atUtc: '2024-11-19T10:00:00+00:00', account: 'Bitget' };
    const inflow = { ...item('UnknownInflow', ['opening-balance'], 't1'), ...xrp, quantity: 200, estimateEur: 180,
      message: 'Am 19.11.2024 stieg der Bestand laut Datei um 200 XRP. Kaufdatum und Kaufpreis fehlen. Es wird nie 0 EUR angenommen.' };
    const rest = { ...item('NegativeHolding', ['missing-coins'], 't2'), ...xrp, quantity: 40.05 };
    review(http).flush({ open: [inflow, rest], decisions: [], openings: [] });
    await fixture.whenStable();

    expect(text(fixture, 'group-UnknownInflow')).toContain('stieg der Bestand laut Datei um 200 XRP.');
    expect(text(fixture, 'group-UnknownInflow')).not.toContain('Es wird nie');
    (el(fixture, 'opening-take') as HTMLButtonElement).click();
    const take = http.expectOne((r) => r.url === '/api/review/openings/w/xrp');
    expect(take.request.urlWithParams).toContain('heldAt=2024-11-19T10:00:00%2B00:00');
    take.flush(null);
    review(http).flush({ open: [rest], decisions: [], openings: [] });
    await fixture.whenStable();

    // Die Spur lädt erst auf Klick und nennt Fund, Bestand laut Datei und die nächsten Schritte.
    (el(fixture, 'trail-open') as HTMLButtonElement).click();
    http.expectOne('/api/review/trail/t2/xrp').flush({
      symbol: 'XRP', account: 'Bitget', platform: 'Bitget', atUtc: xrp.atUtc, needed: 500, known: 459.95, missing: 40.05, sourceBefore: 500,
      clues: [{ kind: 'Deposit', atUtc: '2024-10-05T10:00:00Z', quantity: 40.05, text: 'Am 05.10.2024 wurden 40,05 XRP eingezahlt.', fits: true }],
      entries: [
        { atUtc: '2024-10-05T10:00:00Z', what: 'Einzahlung', change: 40.05, known: 459.95, atSource: 500, state: 'Open' },
        { atUtc: xrp.atUtc, what: 'Verkauf', change: -500, known: 459.95, atSource: null, state: 'Open' },
      ],
    });
    await fixture.whenStable();
    expect(text(fixture, 'trail-missing')).toContain('40,05 XRP');
    expect(text(fixture, 'trail-proof')).toContain('wirklich da');
    expect(text(fixture, 'trail-clue')).toContain('Die Menge passt.');
    expect(text(fixture, 'trail-steps')).toContain('rund um den 05.10.2024');
    expect(text(fixture, 'trail-steps')).toContain('Support-Ticket');
    expect((el(fixture, 'trail-table') as HTMLTableElement).tBodies[0].rows.length).toBe(2);

    (el(fixture, 'missing-zero') as HTMLButtonElement).click();
    const zero = http.expectOne((r) => r.url === '/api/review/openings/w/xrp');
    expect(zero.request.body).toEqual({ costEur: 0 });
  });

  it('führt bei fehlenden Exporten direkt zum Hochladen', async () => {
    const { http, fixture } = create();
    let asked = 0;
    fixture.componentInstance.toData.subscribe(() => asked++);
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [item('UnmatchedTransferIn', [], 't4')], decisions: [], openings: [] });
    await fixture.whenStable();

    (el(fixture, 'to-data') as HTMLButtonElement).click();
    expect(asked).toBe(1);
  });

  it('zeigt Fehler beim Speichern einer Entscheidung', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [item('UnmatchedTransferOut', ['transfer-to-own-account'], 't1')], decisions: [], openings: [] });
    await fixture.whenStable();

    (el(fixture, 'target-new') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect((el(fixture, 'new-name') as HTMLInputElement).value).toBe('');
    const name = el(fixture, 'new-name') as HTMLInputElement;
    name.value = 'Ledger';
    name.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    (el(fixture, 'own-transfer') as HTMLButtonElement).click();
    const put = http.expectOne('/api/review/transfers/t1/own-account');
    expect(put.request.body).toEqual({ newAccountName: 'Ledger' });
    put.flush({ detail: 'Zielkonto nicht gefunden.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('Zielkonto');
  });

  it('behält begonnene Eingaben, während nach einer Antwort weitere Kurse ermittelt werden', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    const sol = { ...item('MissingPrice', [], 't3'), symbol: 'SOL', quantity: 2, atUtc: '2025-06-05T09:00:00+00:00', account: 'Bitget' };
    const open = [sol, item('TransactionNeedsReview', ['acknowledge'], 't2')];
    review(http).flush({ open, decisions: [], openings: [] });
    http.expectOne('/api/prices/fill').flush({ added: 0, problem: null });
    review(http).flush({ open, decisions: [], openings: [] });
    await fixture.whenStable();
    const price = () => el(fixture, 'eur') as HTMLInputElement;
    price().value = '120,5';
    price().dispatchEvent(new Event('input'));
    (el(fixture, 'acknowledge') as HTMLButtonElement).click();
    http.expectOne('/api/review/transactions/t2/acknowledge').flush({});
    review(http).flush({ open: [sol], decisions: [], openings: [] });
    await fixture.whenStable();
    expect(el(fixture, 'fetching')).not.toBeNull();
    expect(price()?.value).toBe('120,5');
    http.expectOne('/api/prices/fill').flush({ added: 0, problem: null });
    review(http).flush({ open: [sol], decisions: [], openings: [] });
    flushOverview(http);
    await fixture.whenStable();
    expect(price().value).toBe('120,5');
  });

  it('zeigt nach einem Wechsel des Jahres nie die verspätete Liste des vorigen', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    const old = review(http);
    TestBed.inject(FilingDraft).year.set(2024);
    await fixture.whenStable();
    expect(old.cancelled).toBe(true);
    review(http).flush({ open: [], decisions: [], openings: [] });
    await fixture.whenStable();
    expect(el(fixture, 'empty')).not.toBeNull();
  });

  it('stellt den Coin aus dem Hinweis nach vorn und sagt, wenn er schon geklärt ist', async () => {
    const { http, create } = setup(ReviewStep, [FilingDraft]);
    const fixture = create();
    fixture.componentRef.setInput('active', true);
    fixture.componentRef.setInput('coin', 'XRP');
    await fixture.whenStable();
    const many = [1, 2, 3, 4, 5, 6, 7].map((n) => ({ ...item('TransactionNeedsReview', ['acknowledge'], `t${n}`), id: `i${n}`, symbol: n === 7 ? 'XRP' : 'ETH' }));
    review(http).flush({ open: [{ ...item('UnmatchedTransferOut', ['transfer-to-own-account'], 'x'), id: 'x', symbol: 'SOL' }, ...many], decisions: [], openings: [] });
    await fixture.whenStable();
    const first = (fixture.nativeElement as HTMLElement).querySelector('[data-testid=item]')!;
    expect([first.id, first.classList.contains('wanted'), first.parentElement!.children.length]).toEqual(['eintrag-coin', true, 3]);
    expect(el(fixture, 'wanted-done')).toBeNull();
    fixture.componentRef.setInput('coin', 'ADA');
    await fixture.whenStable();
    expect(text(fixture, 'wanted-done')).toContain('Zu ADA ist für');
  });

  it('zeigt Hinweise zu Futures, ohne sie als offen zu zählen', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    review(http).flush({ open: [item('MissingFutures', [], 't1')], decisions: [], openings: [] });
    await fixture.whenStable();
    expect(el(fixture, 'empty')).not.toBeNull();
    expect(text(fixture, 'data-hint')).toContain('Ein Teil deiner Futures-Geschichte fehlt');
    expect(fixture.nativeElement.querySelector('section.group')).toBeNull();
  });

  it('fasst viele Stellen zu einem Hinweis zum Aufklappen zusammen', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    const spans = Array.from({ length: 30 }, (_, n) => ({ fromUtc: n === 0 ? null : '2026-03-01T10:00:00+00:00', untilUtc: '2026-03-02T10:00:00+00:00', quantity: 0.5 }));
    review(http).flush({ open: [{ ...item('MissingFutures', [], 't1'), symbol: 'USDT', account: 'Bitget', spans }], decisions: [], openings: [] });
    await fixture.whenStable();
    const hints = (fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid=data-hint]');
    expect(hints.length).toBe(1);
    const details = el(fixture, 'data-hint-spans') as HTMLDetailsElement;
    expect([details.open, details.querySelector('summary')!.textContent!.trim(), details.querySelectorAll('li').length]).toEqual([false, 'Alle 30 Stellen', 30]);
    expect(details.querySelector('li')!.textContent).toContain('0,5 USDT');
    expect(details.querySelectorAll('li')[1].textContent!.replace(/\s+/g, ' ')).toContain('01.03.2026, 11:00 bis 02.03.2026, 11:00');
  });
});
