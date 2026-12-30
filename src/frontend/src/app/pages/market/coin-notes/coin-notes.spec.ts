import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { text } from '../../../testing';
import { analysisOf } from '../testing';
import { CoinNotes } from './coin-notes';

describe('CoinNotes', () => {
  const open = async (symbol: string, createdAtUtc = new Date().toISOString(), hasKey = true) => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const f = TestBed.createComponent(CoinNotes);
    f.componentRef.setInput('symbol', symbol);
    f.componentRef.setInput('name', symbol);
    TestBed.inject(HttpTestingController).expectOne((r) => r.url.endsWith('/api/ai')).flush({ providers: [{ id: 'claude', name: 'Claude', hasKey }], analyses: [analysisOf({ createdAtUtc })], records: [], posts: null, running: false, error: null, renewal: 'Off' });
    await f.whenStable();
    return text(f, 'coin-notes');
  };

  it('zeigt das Ereignis dieses Coins mit Quelle', async () => expect(await open('SOL')).toMatch(/negativ.*Große Freigabe.*a\.example/));
  it('sagt, wenn für den Coin nichts gefunden wurde', async () => expect(await open('XRP')).toContain('kein belegtes Ereignis'));
  it('zeigt nach zwei Wochen nichts mehr', async () => expect(await open('SOL', '2024-01-01T00:00:00Z')).toContain('keine aktuelle KI-Analyse'));
  it('erklärt ohne KI, was fehlt', async () => expect(await open('SOL', '2024-01-01T00:00:00Z', false)).toContain('Verbindest du'));
});
