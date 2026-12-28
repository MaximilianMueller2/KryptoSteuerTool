import { EquityList } from '../../../core/api/equities-api';
import { el, setup, text } from '../../../testing';
import { equityCard } from '../testing';
import { EquitiesPage } from './equities-page';

const list = (over: Partial<EquityList> = {}): EquityList => ({ items: [equityCard(), equityCard({ id: 'klein', name: 'Klein', weight: null, priceEur: null })], total: 4000, sec: { hasContact: false, error: null }, ...over });
const wait = (ms: number) => new Promise((done) => setTimeout(done, ms));

describe('EquitiesPage', () => {
  async function open(depot: object | null = null) {
    const { http, create } = setup(EquitiesPage);
    const fixture = create();
    fixture.detectChanges();
    await wait(5);
    http.expectOne('/api/wealth/depot').flush(depot);
    http.expectOne('/api/equities').flush(list());
    fixture.detectChanges();
    return { http, fixture };
  }

  it('zeigt die größten Firmen mit Kurs und Anteil und führt zum Check', async () => {
    const { fixture } = await open();
    const row = el(fixture, 'equity-muster')!;
    expect(row.getAttribute('href')).toBe('/markt/aktien/check/muster');
    expect(text(fixture, 'equity-muster')).toContain('1,5 % der Weltbörse');
    expect(text(fixture, 'equity-muster')).toContain('80,00');
    expect(text(fixture, 'equity-klein')).not.toContain('Weltbörse');
    expect(el(fixture, 'own')).toBeNull();
    expect(el(fixture, 'sec-setup')?.hasAttribute('open')).toBe(false);
  });

  it('nennt die eigenen Firmen zuerst, aber nur auffindbare', async () => {
    const { fixture } = await open({ firms: [{ id: 'muster', name: 'Muster' }, { id: null, name: 'Unbekannt' }] });
    expect(text(fixture, 'own')).toContain('Muster');
    expect(text(fixture, 'own')).not.toContain('Unbekannt');
  });

  it('sucht nach dem Tippen und erklärt, wenn nichts passt', async () => {
    const { http, fixture } = await open();
    const input = el(fixture, 'search') as HTMLInputElement;
    for (const value of ['S', 'SAP ']) {
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    }
    await wait(250);
    http.expectOne('/api/equities?q=SAP').flush(list({ items: [] }));
    fixture.detectChanges();
    expect(el(fixture, 'none')).not.toBeNull();
  });

  it('bleibt nach einem Fehler bedienbar', async () => {
    const { http, fixture } = await open();
    (fixture.componentInstance as unknown as { load(): void }).load();
    fixture.detectChanges();
    await wait(5);
    http.expectOne('/api/equities').flush(null, { status: 500, statusText: 'x' });
    fixture.detectChanges();
    expect(el(fixture, 'error')).not.toBeNull();
    expect(el(fixture, 'list')).not.toBeNull();
  });
});
