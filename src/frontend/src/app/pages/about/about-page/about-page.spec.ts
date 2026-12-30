import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AboutPage } from './about-page';

describe('AboutPage', () => {
  const page = () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(AboutPage);
    fixture.detectChanges();
    return (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${id}"]`)!.textContent!;
  };

  it('sagt, was die App nicht ist und wer verantwortlich bleibt', () => {
    const at = page();

    for (const word of ['Keine Steuerberatung', 'Keine Anlageberatung', 'Kein Handel', 'Kein Senden ans Finanzamt']) expect(at('about-not')).toContain(word);
    expect(at('about-yours')).toContain('bist du verantwortlich');
    expect(at('about-yours')).toContain('§ 153');
  });

  it('nennt die Quellen und den Hinweis, den FRED im Wortlaut verlangt', () => {
    const at = page();

    for (const name of ['OKX', 'CoinGecko', 'iShares', 'Coin Metrics', 'SEC', 'OECD']) expect(at('about-sources')).toContain(name);
    expect(at('about-sources')).toContain('This product uses the FRED® API but is not endorsed or certified by the Federal Reserve Bank of St. Louis.');
  });
});
