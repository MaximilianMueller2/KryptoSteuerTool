import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { el, setup, text } from '../../../testing';
import { Leave } from '../bank-steps/leave';
import { BankReturnPage } from './bank-return';

async function arrive(search: string) {
  const { http, create } = setup(BankReturnPage);
  const document = TestBed.inject(DOCUMENT);
  document.defaultView!.history.replaceState(null, '', '/zurueck' + search);
  const fixture = create();
  document.defaultView!.history.replaceState(null, '', '/');
  await fixture.whenStable();
  return { http, fixture };
}

describe('BankReturnPage', () => {
  it('schließt die Verbindung selbst ab und holt den ersten Kontostand', async () => {
    const { http, fixture } = await arrive('?state=s&code=c');
    expect(text(fixture, 'bank-return')).toContain('wird verbunden');
    const back = http.expectOne('/api/bank/return');
    expect(back.request.body).toEqual({ address: '?state=s&code=c' });
    back.flush({ accountId: 't1', bank: 'Trade Republic', outcome: 'Connected', message: null });
    http.expectOne('/api/accounts/t1/bank').flush({ nextFetchAtUtc: null });
    await fixture.whenStable();
    expect(text(fixture, 'bank-return')).toContain('Trade Republic ist verbunden');
    expect(text(fixture, 'bank-return')).toContain('wird gerade geholt');
    http.expectOne('/api/accounts/t1/bank/sync').flush({});
    await fixture.whenStable();
    expect(text(fixture, 'bank-return')).toContain('von selbst aktuell');
    expect(el(fixture, 'return-account')!.getAttribute('href')).toBe('/konten?konto=t1');
    expect(el(fixture, 'return-more')!.getAttribute('href')).toBe('/konten?art=bank');
  });

  it('fragt die Bank nach dem Erneuern nicht vor Ablauf der acht Stunden', async () => {
    const { http } = await arrive('?state=s&code=c');
    http.expectOne('/api/bank/return').flush({ accountId: 't1', bank: 'ING', outcome: 'Connected', message: null });
    http.expectOne('/api/accounts/t1/bank').flush({ nextFetchAtUtc: '2027-01-01T20:00:00Z' });
    http.expectNone('/api/accounts/t1/bank/sync');
  });

  it('führt ohne Freigabe zu dem einen Schritt, der fehlt, und danach wieder zur Bank', async () => {
    const { http, fixture } = await arrive('?state=s&code=c');
    const to = vi.spyOn(TestBed.inject(Leave), 'to').mockImplementation(() => undefined);
    http.expectOne('/api/bank/return').flush({ accountId: 't1', bank: 'Trade Republic', outcome: 'Unlinked', message: 'x' });
    await fixture.whenStable();
    expect(text(fixture, 'bank-unlinked')).toContain('Freigabe');
    (el(fixture, 'bank-start') as HTMLElement).click();
    const start = http.expectOne('/api/accounts/t1/bank/start');
    expect(start.request.body).toEqual({ bank: 'Trade Republic' });
    start.flush({ url: 'https://auth.example/neu', banks: [], returns: true });
    expect(to).toHaveBeenCalledWith('https://auth.example/neu');
  });

  it('nennt bei einem Abbruch den Grund und bietet einen neuen Anlauf', async () => {
    const { http, fixture } = await arrive('?state=s&error=access_denied');
    http.expectOne('/api/bank/return').flush({ accountId: 't1', bank: 'ING', outcome: 'Cancelled', message: 'Die Freigabe wurde abgebrochen.' });
    await fixture.whenStable();
    expect(text(fixture, 'return-reason')).toContain('abgebrochen');
    expect(el(fixture, 'return-again')).not.toBeNull();
  });

  it('schickt ohne Anmeldung nichts los', async () => {
    const { http, fixture } = await arrive('');
    http.expectNone('/api/bank/return');
    expect(text(fixture, 'return-failed')).toContain('Starte sie beim Konto');
  });
});
