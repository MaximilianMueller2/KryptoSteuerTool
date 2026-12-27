import { WorldsView } from '../../../core/api/market-api';
import { Overview } from '../../../core/api/models';
import { el, flushOverview, setup, text } from '../../../testing';
import { worldsOf } from '../../market/testing';
import { StartPage } from './start-page';

const year = new Date().getFullYear() - 1;

describe('Startseite', () => {
  function open(overview: Partial<Overview> = {}, worlds: WorldsView = { worlds: worldsOf(), refreshing: false }) {
    const { http, create } = setup(StartPage);
    const fixture = create();
    flushOverview(http, overview);
    http.expectOne('/api/tax/filings').flush([]);
    http.expectOne('/api/tax-profiles').flush({ profiles: [], unassignedAccounts: [], years: [] });
    http.expectOne('/api/wealth').flush({ atUtc: '', totalEur: overview.transactions ? 1234.5 : 0, groups: overview.transactions ? [{ class: 'Crypto', valueEur: 1234.5, positions: [], withoutValue: [] }] : [], cashHints: [], problems: [] });
    http.expectOne('/api/market/worlds').flush(worlds);
    fixture.detectChanges();
    return { http, fixture, href: (id: string) => el(fixture, id)?.getAttribute('href') };
  }

  it('beginnt ohne Daten beim Hochladen und stellt zu jedem Bereich seine Frage', () => {
    const { fixture, href } = open();
    expect(text(fixture, 'next-step')).toContain('Lade zuerst deine Daten hoch');
    expect(href('next-step')).toBe('/konten');
    expect(text(fixture, 'start-accounts')).toContain('Noch keine Daten');
    expect(text(fixture, 'start-wealth')).toContain('Noch nichts eingetragen');
    expect(text(fixture, 'start-tax')).toContain('Was muss ich versteuern?');
    expect(['accounts', 'tax', 'wealth', 'now', 'indicators', 'forecast', 'coins'].map((id) => href(`start-${id}`))).toEqual(['/konten', '/steuer', '/cockpit', '/markt', '/markt/indikatoren', '/markt/prognose', '/coins']);
  });

  it('zeigt mit Daten den Stand und den nächsten Schritt', () => {
    const { fixture, href } = open({ years: [year], accounts: 1, transactions: 1234 });
    expect(text(fixture, 'next-step')).toContain(`Krypto prüfen (Steuerjahr ${year})`);
    expect(href('next-step')).toBe(`/meldung/neu?jahr=${year}`);
    expect(text(fixture, 'start-accounts')).toContain('1 Konto, 1.234 Buchungen');
    expect(text(fixture, 'start-tax')).toContain(`${year}: 1 von 3 Schritten erledigt`);
    expect(text(fixture, 'start-wealth')).toContain('1.235 €');
  });

  it('zeigt die Lage aller fünf Märkte und sagt, wo Daten fehlen', () => {
    const { fixture, href } = open();
    expect(text(fixture, 'mark-bitcoin')).toContain('gemischt');
    expect(text(fixture, 'mark-og')).toContain('bearish');
    expect(text(fixture, 'mark-alts')).toContain('keine Daten');
    expect(href('mark-stocks')).toBe('/markt/aktien');
  });

  it('fragt nur nach, solange Marktdaten laden', () => {
    vi.useFakeTimers();
    try {
      const { http } = open({}, { worlds: [], refreshing: true });
      vi.advanceTimersByTime(5000);
      http.expectOne('/api/market/worlds').flush({ worlds: worldsOf(), refreshing: false });
      vi.advanceTimersByTime(10_000);
      http.expectNone('/api/market/worlds');
    } finally {
      vi.useRealTimers();
    }
  });
});
