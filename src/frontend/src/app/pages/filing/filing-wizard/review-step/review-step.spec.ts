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

describe('ReviewStep', () => {
  it('lädt die Punkte des gewählten Jahres gruppiert und markiert eine Auszahlung als eigenen Transfer', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review' && r.params.get('year') === '2025').flush({
      open: [item('TransactionNeedsReview', ['acknowledge'], 't2'), item('UnmatchedTransferOut', ['transfer-to-own-account'], 't1')],
      decisions: [],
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
    http.expectOne((r) => r.url === '/api/review').flush({ open: [], decisions: [{ transactionId: 't1', kind: 'TransferToOwnAccount', targetAccountId: 'w', note: null, createdAtUtc: '2026-11-28T10:00:00Z' }] });
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'empty')).not.toBeNull();
    expect(text(fixture, 'decisions')).toContain('Bitget');
  });

  it('bestätigt alle Prüfbuchungen auf einmal und kürzt lange Gruppen', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [1, 2, 3, 4].map((n) => item('TransactionNeedsReview', ['acknowledge'], `t${n}`)), decisions: [] });
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="item"]').length).toBe(3);
    (el(fixture, 'acknowledge-all') as HTMLButtonElement).click();
    [1, 2, 3, 4].forEach((n) => http.expectOne(`/api/review/transactions/t${n}/acknowledge`).flush({}));
    http.expectOne((r) => r.url === '/api/review').flush({ open: [], decisions: [] });
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'empty')).not.toBeNull();
  });

  it('lädt bei fehlenden Kursen zuerst selbst die EZB-Kurse und fragt nur nach dem Rest', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    const sol = { ...item('MissingPrice', [], 't3'), symbol: 'SOL', quantity: 2, atUtc: '2025-06-05T09:00:00+00:00', account: 'Bitget' };
    http.expectOne((r) => r.url === '/api/review').flush({ open: [{ ...sol, id: 'u', symbol: 'USDT' }, sol], decisions: [] });
    await fixture.whenStable();
    expect(el(fixture, 'fetching')).not.toBeNull();

    http.expectOne('/api/prices/ecb/fetch').flush({ rates: 6500, assets: ['USDT'], pricesStored: 6500, warning: null });
    // Nur ein Versuch je Durchgang, auch wenn weiter Kurse fehlen.
    http.expectOne((r) => r.url === '/api/review').flush({ open: [sol, { ...item('AssetBlocked', [], 't3'), symbol: 'SOL' }], decisions: [] });
    flushOverview(http);
    await fixture.whenStable();

    http.expectNone('/api/prices/ecb/fetch');
    expect(text(fixture, 'headline')).toBe('2 SOL 05.06.2025, 11:00 Uhr · Bitget');
    expect(el(fixture, 'eur')).not.toBeNull();
    // Die angehaltene Berechnung ist nur die Folge und zählt nicht als eigener Punkt.
    expect(text(fixture, 'lead')).toContain('1 Punkt');
    expect(el(fixture, 'group-AssetBlocked')).toBeNull();
    expect(text(fixture, 'blocked')).toContain('SOL');
  });

  it('bietet ohne Verbindung zur EZB einen neuen Versuch und die Datei an', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [item('MissingPrice', [], 't3')], decisions: [] });
    http.expectOne('/api/prices/ecb/fetch').flush({ detail: 'Zeitüberschreitung' }, { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();

    expect(text(fixture, 'ecb-error')).toContain('Zeitüberschreitung');
    expect(el(fixture, 'ecb-file')).not.toBeNull();
    expect(text(fixture, 'group-MissingPrice')).toContain('Befund MissingPrice');
    (el(fixture, 'ecb-retry') as HTMLButtonElement).click();
    http.expectOne('/api/prices/ecb/fetch').flush({ rates: 1, assets: [], pricesStored: 1, warning: null });
    http.expectOne((r) => r.url === '/api/review').flush({ open: [], decisions: [] });
    flushOverview(http);
    await fixture.whenStable();
    expect(el(fixture, 'empty')).not.toBeNull();
  });

  it('führt bei fehlenden Exporten direkt zum Hochladen', async () => {
    const { http, fixture } = create();
    let asked = 0;
    fixture.componentInstance.toData.subscribe(() => asked++);
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [item('UnmatchedTransferIn', [], 't4')], decisions: [] });
    await fixture.whenStable();

    (el(fixture, 'to-data') as HTMLButtonElement).click();
    expect(asked).toBe(1);
  });

  it('zeigt Fehler beim Speichern einer Entscheidung', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [item('UnmatchedTransferOut', ['transfer-to-own-account'], 't1')], decisions: [] });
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
});
