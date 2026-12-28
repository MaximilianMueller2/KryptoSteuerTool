import { TestBed } from '@angular/core/testing';
import { el, setup, text } from '../../../testing';
import { UploadService } from '../../upload/upload-service';
import { StaleNotice } from './stale-notice';

describe('Hinweis auf veraltete Daten', () => {
  const ledger = (days: number) => [{ accountId: 'a', account: 'Trade Republic', platform: 'TradeRepublic', transactionCount: 9, lastUpdatedUtc: new Date(Date.now() - days * 86_400_000).toISOString() }];

  it('nennt das Konto und führt direkt zum Hochladen', () => {
    const { http, create } = setup(StaleNotice);
    const open = vi.spyOn(TestBed.inject(UploadService), 'open').mockResolvedValue();
    const fixture = create();
    http.expectOne('/api/ledger').flush(ledger(100));
    fixture.detectChanges();
    expect(text(fixture, 'stale')).toContain('Trade Republic zuletzt vor 3 Monaten aktualisiert');
    el(fixture, 'stale-upload')!.click();
    expect(open).toHaveBeenCalled();
  });

  it('verschwindet, wenn es nichts Neues gab', () => {
    const { http, create } = setup(StaleNotice);
    const fixture = create();
    http.expectOne('/api/ledger').flush(ledger(100));
    fixture.detectChanges();
    el(fixture, 'stale-confirm')!.click();
    http.expectOne({ method: 'POST', url: '/api/ledger/a/checked' }).flush(null);
    http.expectOne('/api/ledger').flush([{ ...ledger(100)[0], checkedAtUtc: new Date().toISOString() }]);
    fixture.detectChanges();
    expect(el(fixture, 'stale')).toBeNull();
  });
});
