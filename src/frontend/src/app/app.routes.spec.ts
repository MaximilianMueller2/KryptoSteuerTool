import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { NAV_AREAS, linkOf, pagesOf } from './core/navigation/areas';

describe('Adressen', () => {
  /** Dieselben Adressen, aber ohne die Seiten zu laden. */
  async function goes(from: string): Promise<string> {
    TestBed.configureTestingModule({ providers: [provideRouter(routes.map((r) => (r.redirectTo === undefined ? { path: r.path, pathMatch: r.pathMatch, canActivate: r.canActivate, children: [] } : r)))] });
    const router = TestBed.inject(Router);
    await router.navigateByUrl(from);
    return router.url;
  }

  it.each([
    ['/markt/bitcoin?ansicht=money', '/markt/krypto/lage?ansicht=money'], ['/markt/og-coins', '/markt/krypto/lage/og-coins'], ['/markt/altcoins', '/markt/krypto/lage/altcoins'],
    ['/markt/aktien', '/markt/aktien/lage'], ['/markt/rohstoffe', '/markt/rohstoffe/lage'], ['/markt/krypto', '/markt/krypto/lage'], ['/markt/indikatoren#zyklus', '/markt/krypto/indikatoren#zyklus'],
    ['/markt/prognose?coin=SOL&ansicht=kaufen', '/markt/krypto/prognose?coin=SOL&ansicht=kaufen'], ['/markt/ki', '/markt/krypto/prognose'], ['/coins', '/markt/krypto/coins'], ['/coins/BTC', '/markt/krypto/coins/BTC'],
    ['/markt/coins/BTC', '/markt/krypto/coins/BTC'], ['/bitcoin', '/markt/krypto/indikatoren'],
    ['/konten#bestand', '/cockpit#bestand'], ['/konten#hochladen', '/konten#hochladen'],
  ])('leitet %s weiter und behält die Angaben', async (from, to) => {
    expect(await goes(from)).toBe(to);
  });

  it('kennt jedes Ziel des Menüs', async () => {
    const paths = routes.filter((r) => r.redirectTo === undefined).map((r) => `/${r.path}`);
    for (const t of NAV_AREAS.flatMap(pagesOf)) expect(paths, t.label).toContain(linkOf(t));
  });
});
