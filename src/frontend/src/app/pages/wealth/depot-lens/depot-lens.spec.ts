import { DepotView } from '../../../core/api/wealth-api';
import { el, setup, text } from '../../../testing';
import { DepotLens, spread } from './depot-lens';

const share = (name: string, weight: number) => ({ name, weight });
const depot = (over: Partial<DepotView> = {}): DepotView => ({
  valueEur: 2000, analysedEur: 1600, count: 3, effective: 12.4,
  firms: [
    { id: 'apple', name: 'Apple', country: 'USA', sector: 'Technologie', valueEur: 800, weight: 50, via: [{ name: 'Welt-Fonds', valueEur: 700 }, { name: 'Apple', valueEur: 100 }] },
    ...Array.from({ length: 9 }, (_, i) => ({ id: null, name: `Firma ${i}`, country: 'USA', sector: 'Industrie', valueEur: 10, weight: 1, via: [{ name: 'Welt-Fonds', valueEur: 10 }] })),
  ],
  countries: [share('USA', 80), share('Deutschland', 20)], sectors: [share('Technologie', 60), share('Industrie', 40)],
  world: { effective: 109, countries: [share('USA', 65.3)], sectors: [share('Technologie', 30)] },
  overlaps: [{ first: 'Welt-Fonds', second: 'USA-Fonds', percent: 71 }], funds: [{ name: 'Welt-Fonds', index: 'FTSE All-World', exact: false, day: '2026-12-24' }],
  others: [{ name: 'Goldbarren', valueEur: 400, why: 'Metal' }, { name: 'Altfonds', valueEur: null, why: 'NoPrice' }], ...over,
});

async function open(d: DepotView | null) {
  const { http, create } = setup(DepotLens);
  const fixture = create();
  fixture.componentRef.setInput('stamp', 1);
  fixture.detectChanges();
  http.expectOne('/api/wealth/depot').flush(d);
  await fixture.whenStable();
  return { http, fixture };
}

describe('Blick durch die Fonds', () => {
  it('nennt Streuung, größte Firma und Land im Vergleich zum Weltmarkt', async () => {
    const { fixture } = await open(depot());
    expect(text(fixture, 'depot-spread')).toMatch(/Auf wenige Firmen.*wie auf 12 gleich große Firmen \(Weltmarkt: 109\)/);
    expect(text(fixture, 'depot-firm')).toMatch(/Apple 50,0.%.*steckt in 2 deiner Positionen/);
    expect(text(fixture, 'depot-country')).toMatch(/USA 80,0.%.*Weltmarkt: 65,3/);
  });

  it('zeigt je Firma, über welche Positionen sie im Depot steckt', async () => {
    const { fixture } = await open(depot());
    const list = el(fixture, 'depot-firms') as HTMLElement;
    expect(list.querySelectorAll('details')).toHaveLength(8);
    expect(list.querySelector('.via')!.textContent).toMatch(/Welt-Fonds700 €Apple100 €/);
    (el(fixture, 'depot-more') as HTMLElement).click();
    await fixture.whenStable();
    expect(list.querySelectorAll('details')).toHaveLength(10);
  });

  it('sagt, was nicht mitgezählt ist und welche Fonds sich gleichen', async () => {
    const { fixture } = await open(depot());
    expect(text(fixture, 'depot-others')).toMatch(/GoldbarrenEdelmetall, keine Firma400 €AltfondsKein Kurs bekannt–/i);
    expect(text(fixture, 'depot-overlaps')).toMatch(/71.%Welt-Fonds und USA-Fonds/);
    expect(text(fixture, 'depot-funds')).toContain('ungefähr nach FTSE All-World');
  });

  it('rechnet neu, wenn sich der Wert der Wertpapiere ändert', async () => {
    const { http, fixture } = await open(depot({ firms: [] }));
    expect(el(fixture, 'depot-firms')).toBeNull();
    fixture.componentRef.setInput('stamp', 2);
    await fixture.whenStable();
    http.expectOne('/api/wealth/depot').flush('', { status: 500, statusText: 'Fehler' });
    await fixture.whenStable();
    expect(text(fixture, 'depot')).toContain('letzten Stand');
  });

  it('bleibt ohne Wertpapiere leer', async () => {
    const { fixture } = await open(null);
    expect(el(fixture, 'depot')).toBeNull();
    expect([10, 30, 60].map(spread)).toEqual(['Auf wenige Firmen', 'Auf einige Firmen', 'Auf viele Firmen']);
  });
});
