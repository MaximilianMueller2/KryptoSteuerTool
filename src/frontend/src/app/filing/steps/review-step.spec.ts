import { TestBed } from '@angular/core/testing';
import { ReviewStep } from './review-step';
import { FilingDraft } from '../filing-draft';
import { el, flushOverview, setup, text } from '../../testing';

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

  it('erklärt bei fehlenden Kursen, wohin man zurückgehen muss', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush(accounts);
    http.expectOne((r) => r.url === '/api/review').flush({ open: [item('MissingPrice', [], 't3')], decisions: [] });
    await fixture.whenStable();

    expect(text(fixture, 'hint')).toContain('Euro-Kurse');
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
