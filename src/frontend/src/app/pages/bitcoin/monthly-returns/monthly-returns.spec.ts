import { el, setup, text } from '../../../testing';
import { MonthlyReturns } from './monthly-returns';

describe('MonthlyReturns', () => {
  const table = (id: string, name: string, change: number) => ({
    id, name, provider: 'P', website: 'https://p.example/', months: [2021, 2022, 2026].map((year) => ({ year, month: 12, change: year === 2026 ? -0.04 : change, running: year === 2026 })),
  });

  it('zeigt Tabelle, Durchschnitt und den laufenden Monat, je Wert und Art der Jahre', () => {
    const { http, create } = setup(MonthlyReturns);
    const fixture = create();
    fixture.detectChanges();
    http.expectOne('/api/market/returns').flush({ refreshing: false, tables: [table('btc', 'Bitcoin', 0.1), table('ndx', 'Nasdaq 100', -0.02)] });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Bitcoin im Dezember: im Schnitt +10,0 %, im Plus in 2 von 2 Jahren. In diesem Monat bisher −4,0 %.');
    expect(fixture.nativeElement.querySelectorAll('tbody tr').length).toBe(3);

    const pick = (id: string, value: string) => {
      const select = el(fixture, id) as HTMLSelectElement;
      select.value = value;
      select.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    pick('ret-asset', 'ndx');
    pick('ret-years', 'midterm');
    expect(fixture.nativeElement.querySelectorAll('tbody tr').length).toBe(2);
    expect(text(fixture, 'returns')).toMatch(/Schnitt.*−2,0.*Im Plus.*0\/1/);
  });

  it('fragt nach, solange der Server noch lädt', () => {
    vi.useFakeTimers();
    try {
      const { http, create } = setup(MonthlyReturns);
      const fixture = create();
      fixture.detectChanges();
      http.expectOne('/api/market/returns').flush({ refreshing: true, tables: [] });
      vi.advanceTimersByTime(5000);
      http.expectOne('/api/market/returns').flush({ refreshing: true, tables: [table('btc', 'Bitcoin', 0.1)] });
      fixture.destroy();
      vi.advanceTimersByTime(60_000);
      http.expectNone('/api/market/returns');
    } finally {
      vi.useRealTimers();
    }
  });
});
