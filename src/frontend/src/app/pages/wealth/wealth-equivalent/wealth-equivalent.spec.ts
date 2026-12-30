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
  return { fixture, set, click, names: () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('.bars .name')].map((e) => e.textContent!.trim()) };
}

const [a, b] = [EQUIVALENTS[3], EQUIVALENTS[4]];
const border = Math.sqrt(a.eur * b.eur);
/** Namen der Karte, wenn dieser Preis am nächsten liegt; das Vermögen steht der Größe nach dazwischen. */
const names = (nearest: number, eur: number) => [...EQUIVALENTS.slice(nearest - 1, nearest + 2), { name: 'Dein Vermögen', eur }].sort((x, y) => x.eur - y.eur).map((e) => e.name);

describe('Größenordnung: Karte', () => {
  beforeEach(() => localStorage.clear());

  it('zeigt das Vermögen zwischen bekannten Preisen und nennt Quellen und Zweck', async () => {
    const { fixture, names: shown } = await open(wealth(b.eur * 1.1));
    expect(shown()).toEqual(names(4, b.eur * 1.1));
    expect(fixture.nativeElement.querySelectorAll('.own')).toHaveLength(1);
    expect(fixture.nativeElement.querySelectorAll('img')).toHaveLength(0);
    expect(text(fixture, 'equivalent-sources')).toContain('keine Kaufempfehlung');
    expect(el(fixture, 'equivalent-sources')!.querySelectorAll('a')).toHaveLength(3);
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
    const { set, names: shown } = await open(wealth(a.eur));
    for (const f of [1.02, 0.98, 1.05]) {
      await set(wealth(border * f));
      expect(shown()).toEqual(names(3, border * f));
    }
    await set(wealth(b.eur * 1.1));
    expect(shown()).toEqual(names(4, b.eur * 1.1));
  });

  it('zeigt nach dem Neuladen dieselben Preise, weil der Verlauf nachgespielt wird', async () => {
    expect((await open(wealth(border * 1.04), past(a.eur, border * 1.03))).names()).toEqual(names(3, border * 1.04));
  });

  it('wechselt nicht, solange Kurse fehlen', async () => {
    const { set, names: shown } = await open(wealth(b.eur * 1.1));
    await set(wealth(a.eur / 3, { refreshing: true }));
    expect(shown()).toEqual(names(4, a.eur / 3));
  });

  it('lässt sich ausblenden und merkt sich nur das, nie die Auswahl', async () => {
    const first = await open(wealth(b.eur * 1.1));
    expect(localStorage.length).toBe(0);
    await first.click('equivalent-hide');
    expect(el(first.fixture, 'equivalent')).toBeNull();
    expect(Object.values(localStorage)).toEqual(['aus']);
    const second = await open(wealth(b.eur * 1.1));
    expect(el(second.fixture, 'equivalent')).toBeNull();
    await second.click('equivalent-show');
    expect(second.names()).toEqual(names(4, b.eur * 1.1));
    expect(localStorage.length).toBe(0);
  });
});
