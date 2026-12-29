import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Connections } from '../api/models';
import { ConnectionStore } from './connection-store';

describe('ConnectionStore', () => {
  const view = (lastSyncAtUtc: string | null, running = false) => ({ running, accounts: [{ accountId: 'a', account: 'Börse', provider: 'bybit', running, lastSyncAtUtc, error: null, bookings: true, live: true }] }) as unknown as Connections;

  function open() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const [store, http] = [TestBed.inject(ConnectionStore), TestBed.inject(HttpTestingController)];
    const take = (v: Connections) => {
      store.reload();
      http.expectOne('/api/connections').flush(v);
    };
    return { store, take };
  }

  it('meldet neue Buchungen auch dann, wenn der Abruf zwischen zwei Nachfragen fertig wurde', () => {
    const { store, take } = open();
    take(view('2026-12-29T10:00:00Z'));
    take(view('2026-12-29T10:00:00Z'));
    expect(store.finished()).toBe(0);
    take(view('2026-12-29T10:05:00Z'));
    expect(store.finished()).toBe(1);
  });

  it('meldet einen beobachteten Abruf genau einmal', () => {
    const { store, take } = open();
    take(view(null, true));
    take(view('2026-12-29T10:05:00Z'));
    take(view('2026-12-29T10:05:00Z'));
    expect(store.finished()).toBe(1);
  });
});
