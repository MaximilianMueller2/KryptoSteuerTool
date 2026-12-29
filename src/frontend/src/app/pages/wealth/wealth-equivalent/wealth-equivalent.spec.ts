import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { el, text } from '../../../testing';
import { EQUIVALENTS } from './equivalents';
import { WealthEquivalent } from './wealth-equivalent';

const wealth = (eur: number | null, over: Partial<WealthView> = {}): WealthView => ({
  atUtc: '2026-12-26T10:00:00Z', totalEur: eur ?? 0, cashHints: [], problems: [],
  groups: [{
    class: 'Cash', valueEur: eur ?? 0, withoutValue: [],
    positions: [{ class: 'Cash', name: 'Konto', symbol: null, accountId: 'a1', account: 'Bank', quantity: null, priceEur: null, valueEur: eur, valuedOn: null, costEur: null, basis: 'Manual', uncertain: false, assetId: null, possessionId: null, coin: null, coinPerUnit: null }],
  }],
  ...over,
});
const past = (...values: number[]): WealthHistoryView => ({ start: '2026-12-20', withoutPrice: [], incomplete: false, classes: [{ class: 'Cash', values, gain: null }] });

@Component({ imports: [WealthEquivalent], template: '<ks-wealth-equivalent [view]="view()" [history]="history()" />' })
class Host {
  readonly view = signal(wealth(100));
  readonly history = signal<WealthHistoryView | null>(null);
}

async function open(v: WealthView, history: WealthHistoryView | null = null) {
  const fixture = TestBed.createComponent(Host);
  const set = async (next: WealthView, h?: WealthHistoryView) => {
    fixture.componentInstance.view.set(next);
    if (h) fixture.componentInstance.history.set(h);
    await fixture.whenStable();
  };
  fixture.componentInstance.history.set(history);
  await set(v);
  const click = async (id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  return { fixture, set, click, name: () => text(fixture, 'equivalent-name') };
}

const [a, b] = [EQUIVALENTS[3], EQUIVALENTS[4]];
const border = Math.sqrt(a.eur * b.eur);

describe('Gegenwert: Karte', () => {
  beforeEach(() => localStorage.clear());

  it('zeigt Bild, Name, Preis und Verhältnis zur Summe der Seite und sagt, dass es nur ein Vergleich ist', async () => {
    const { fixture, name } = await open(wealth(b.eur));
    expect(name()).toBe(b.as);
    expect(text(fixture, 'equivalent')).toContain('Dein Vermögen entspricht ungefähr');
    expect(text(fixture, 'equivalent')).toContain('keine Kaufempfehlung');
    expect(text(fixture, 'equivalent-price')).toContain('rund');
    const img = el(fixture, 'equivalent-photo') as HTMLImageElement;
    expect(img.getAttribute('src')).toBe(`vergleich/${b.id}.webp`);
    expect(img.getAttribute('loading')).toBe('lazy');
    expect(img.alt).toBe(b.photo.alt);
    expect(fixture.nativeElement.querySelectorAll('img').length).toBe(1);
  });

  it('zeigt nichts ohne bekannten Wert, bei Schulden und bei sehr kleinen Beträgen', async () => {
    const { fixture, set } = await open(wealth(null));
    for (const v of [null, 0, -20_000, 50]) {
      await set(wealth(v));
      expect(el(fixture, 'equivalent')).toBeNull();
      expect(el(fixture, 'equivalent-show')).toBeNull();
    }
  });

  it('wechselt bei laufenden Kursen nicht hin und her, bei einem deutlichen Unterschied aber schon', async () => {
    const { set, name } = await open(wealth(a.eur));
    for (const f of [1.02, 0.98, 1.05]) {
      await set(wealth(border * f));
      expect(name()).toBe(a.as);
    }
    await set(wealth(b.eur));
    expect(name()).toBe(b.as);
  });

  it('zeigt nach dem Neuladen denselben Gegenstand, weil der Verlauf nachgespielt wird', async () => {
    expect((await open(wealth(border * 1.04), past(a.eur, border * 1.03))).name()).toBe(a.as);
  });

  it('wechselt nicht, solange Kurse fehlen', async () => {
    const { set, name } = await open(wealth(b.eur));
    await set(wealth(a.eur / 3, { refreshing: true }));
    expect(name()).toBe(b.as);
  });

  it('blättert zu anderen Gegenständen; neue Kurse und ein neuer Verlauf setzen die Wahl nicht zurück', async () => {
    const { click, set, name } = await open(wealth(b.eur));
    await click('equivalent-next');
    const chosen = name();
    expect(chosen).not.toBe(b.as);
    await set(wealth(b.eur * 1.01), past(b.eur, b.eur * 1.01));
    expect(name()).toBe(chosen);
  });

  it('lässt sich ausblenden und merkt sich nur das, nie den Gegenstand', async () => {
    const first = await open(wealth(b.eur));
    await first.click('equivalent-next');
    expect(localStorage.length).toBe(0);
    await first.click('equivalent-hide');
    expect(el(first.fixture, 'equivalent')).toBeNull();
    expect(Object.values(localStorage)).toEqual(['aus']);
    const second = await open(wealth(b.eur));
    expect(el(second.fixture, 'equivalent')).toBeNull();
    await second.click('equivalent-show');
    expect(second.name()).toBe(b.as);
    expect(localStorage.length).toBe(0);
  });
});
