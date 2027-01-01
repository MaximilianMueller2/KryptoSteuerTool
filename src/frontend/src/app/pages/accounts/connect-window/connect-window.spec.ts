import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { el, setup, text } from '../../../testing';
import { ConnectData, ConnectWindow } from './connect-window';

const tr = { id: 't1', name: 'Trade Republic', type: 'Broker' as const, platform: 'TradeRepublic', country: 'DE', subAccount: null, identifier: 'Depot 123' };

async function open(data: Partial<ConnectData> = {}) {
  const changed = vi.fn();
  const close = vi.fn();
  const { http, create } = setup(ConnectWindow, [{ provide: MAT_DIALOG_DATA, useValue: { changed, ...data } }, { provide: MatDialogRef, useValue: { close } }]);
  const fixture = create();
  await fixture.whenStable();
  const click = async (id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  const type = async (id: string, value: string) => {
    const input = el(fixture, id) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  /** Tippt in die Suche und liefert die Einträge der Liste (sie liegt außerhalb des Fensters). */
  const search = async (query: string) => {
    el(fixture, 'provider-search')!.dispatchEvent(new Event('focusin'));
    await type('provider-search', query);
    return Array.from(document.querySelectorAll<HTMLElement>('mat-option'));
  };
  const pick = async (query: string, option: string) => {
    (await search(query)).find((o) => o.dataset['testid'] === option)!.click();
    await fixture.whenStable();
  };
  const enter = async () => {
    el(fixture, 'provider-search')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true }));
    await fixture.whenStable();
  };
  return { http, fixture, changed, close, click, type, search, pick, enter };
}

describe('ConnectWindow', () => {
  it('ermittelt Art und Land selbst, legt das Konto an und schlägt den automatischen Weg vor', async () => {
    const { http, fixture, changed, click, type, search, pick } = await open();
    const options = await search('byb');
    expect(options.map((o) => o.dataset['testid'])).toEqual(['provider-Bybit', 'provider-custom']);
    expect(options[0].querySelector('img')?.getAttribute('src')).toBe('logos/bybit.svg');
    await pick('ByBit', 'provider-Bybit');
    expect(text(fixture, 'step-note')).toBe('Schritt 2 von 5');
    expect(text(fixture, 'chosen-type')).toBe('Kryptobörse · Österreich');
    expect((el(fixture, 'form-name') as HTMLInputElement).value).toBe('Bybit');
    await type('form-identifier', ' 4711 ');
    await click('form-save');

    const post = http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts');
    expect(post.request.body).toEqual({ name: 'Bybit', type: 'Exchange', platform: 'Bybit', country: 'AT', subAccount: null, identifier: '4711' });
    post.flush({ ...post.request.body, id: 'y1' });
    await fixture.whenStable();
    expect(changed).toHaveBeenCalledWith(expect.objectContaining({ id: 'y1' }));
    expect(text(fixture, 'guide-note')).toContain('getrennte Plattformen');
    expect(el(fixture, 'way-api')!.getAttribute('aria-pressed') ?? el(fixture, 'way-api')!.getAttribute('aria-checked')).toBe('true');
    await click('next');
    http.expectOne('/api/accounts/y1/bybit');
  });

  it('zeigt auf dem Weg der Datei erst, wo sie steht, und nimmt sie dann an', async () => {
    const { fixture, click } = await open({ account: { ...tr, id: 'o1', name: 'OKX', type: 'Exchange', platform: 'OKX' }, part: 'connect' });
    // Ehrlich: Einen Key von OKX kann die App nicht verwenden, deshalb gibt es keine Wahl.
    expect(text(fixture, 'step-note')).toBe('Schritt 1 von 2');
    expect(el(fixture, 'template')?.getAttribute('href')).toBe('vorlagen/buchungen.csv');
    await click('next');
    expect(el(fixture, 'batch-drop')).not.toBeNull();
    await click('back');
    expect(el(fixture, 'template')).not.toBeNull();
  });

  it('nimmt mit der Eingabetaste den genauen Namen und rät sonst nichts', async () => {
    const { fixture, search, enter } = await open();
    // Kraken oder Kraken Futures? Erst der ganze Name ist eindeutig.
    for (const half of ['bit', 'krak']) {
      await search(half);
      await enter();
      expect(el(fixture, 'form-name')).toBeNull();
    }
    await search('kraken');
    await enter();
    expect((el(fixture, 'form-name') as HTMLInputElement).value).toBe('Kraken');
  });

  it('nimmt mit der Eingabetaste den einzigen Treffer auch beim halben Namen', async () => {
    const { fixture, search, enter } = await open();
    await search('coinb');
    await enter();
    expect(text(fixture, 'chosen-type')).toBe('Kryptobörse · Luxemburg');
  });

  it('fragt nur bei unbekannten Anbietern nach der Art und erklärt den Unterschied', async () => {
    const { http, fixture, click, type, pick } = await open();
    await pick('Meine Paperwallet', 'provider-custom');
    expect(text(fixture, 'step-title')).toBe('Was ist Meine Paperwallet?');
    expect(text(fixture, 'kind-Exchange')).toContain('kaufst und tauschst du Kryptowerte direkt');
    expect(text(fixture, 'kind-Broker')).toContain('Aktien und ETFs');
    await click('kind-Wallet');
    expect(text(fixture, 'account-form')).toContain('niemals Seed-Phrase');
    await type('form-name', '');
    expect((el(fixture, 'form-save') as HTMLButtonElement).disabled).toBe(true);
    await click('form-cancel');
    expect(el(fixture, 'kind-Wallet')).not.toBeNull();
    await click('kind-Wallet');
    await type('form-name', 'Tresor');
    await type('form-identifier', 'bc1qxyz');
    await click('form-save');
    expect(http.expectOne('/api/accounts').request.body).toEqual({ name: 'Tresor', type: 'Wallet', platform: 'Meine Paperwallet', country: null, subAccount: null, identifier: 'bc1qxyz' });
  });

  it('nimmt den Anbieter aus dem Finder und sucht auf Wunsch nur nach Banken', async () => {
    expect(text((await open({ preset: 'Kraken' })).fixture, 'chosen-type')).toContain('Kryptobörse');
    TestBed.resetTestingModule();
    const { fixture } = await open({ only: 'Bank' });
    expect(text(fixture, 'step-title')).toBe('Welche Bank?');
    el(fixture, 'provider-search')!.dispatchEvent(new Event('focusin'));
    await fixture.whenStable();
    expect(document.querySelector('[data-testid="bank-ING"]')).not.toBeNull();
    expect(document.querySelector('mat-option[data-testid^="provider-"]')).toBeNull();
  });

  it('fragt bei einer Bank nicht nach dem Weg, es gibt nur einen', async () => {
    const { http, fixture, click } = await open({ preset: 'ING', only: 'Bank' });
    await click('form-save');
    const post = http.expectOne('/api/accounts');
    post.flush({ ...post.request.body, id: 'i1' });
    await fixture.whenStable();
    http.expectOne('/api/accounts/i1/bank');
    expect(el(fixture, 'way-bank')).toBeNull();
  });

  it('ändert die Angaben und zeigt einen Namenskonflikt, ohne etwas zu verlieren', async () => {
    const { http, fixture, close, click, type } = await open({ account: tr, part: 'edit' });
    expect((el(fixture, 'form-identifier') as HTMLInputElement).value).toBe('Depot 123');
    await type('form-name', 'Bitget');
    await click('form-save');
    const patch = http.expectOne((r) => r.method === 'PATCH' && r.url === '/api/accounts/t1');
    expect(patch.request.body).toEqual({ name: 'Bitget', type: 'Broker', country: 'DE', subAccount: '', identifier: 'Depot 123' });
    patch.flush({ detail: 'Ein Konto „Bitget“ existiert bereits.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).ownerDocument.body.textContent).toContain('existiert bereits');
    expect((el(fixture, 'form-name') as HTMLInputElement).value).toBe('Bitget');
    expect(close).not.toHaveBeenCalled();
  });
});
