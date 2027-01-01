import { el, setup, text } from '../../../testing';
import { Licence } from '../../../core/api/models';
import { DataLicences } from './data-licences';

const row = (over: Partial<Licence>): Licence => ({ id: 'okx', name: 'OKX', data: 'Kurse', public: 'No', commercial: 'No', reason: 'Nur mit Zustimmung.', terms: 'https://beispiel.example', credit: null, basis: 'Read', shown: true, ...over });

async function page(use: 'Private' | 'Public') {
  const { http, create } = setup(DataLicences);
  const fixture = create();
  fixture.detectChanges();
  http.expectOne('/api/licences').flush({ use, sources: [row({}), row({ id: 'bitget', name: 'Bitget', public: 'Unclear', terms: null, basis: 'Open' }), row({ id: 'coinmetrics', name: 'Coin Metrics', public: 'Yes', credit: 'Coin Metrics (CC BY-NC 4.0)' })] });
  await fixture.whenStable();
  return fixture;
}

describe('DataLicences', () => {
  it('ordnet jede Quelle danach, wer ihre Zahlen sehen darf', async () => {
    const fixture = await page('Private');
    expect(text(fixture, 'licence-No')).toContain('OKX');
    expect(text(fixture, 'licence-Unclear')).toContain('Bitget');
    expect(text(fixture, 'licence-Unclear')).toContain('gilt als nicht erlaubt');
    expect(text(fixture, 'licence-Yes')).toContain('Nicht gewerblich');
    expect(text(fixture, 'licence-Yes')).toContain('CC BY-NC 4.0');
    expect(text(fixture, 'about-sources')).toContain('MSCI World');
    expect(el(fixture, 'licence-mode')).toBeNull();
  });

  it('nennt den Hinweis, den FRED im Wortlaut verlangt', async () => {
    expect(text(await page('Private'), 'about-sources')).toContain('This product uses the FRED® API but is not endorsed or certified by the Federal Reserve Bank of St. Louis.');
  });

  it('sagt bei einer öffentlichen Fassung, warum Kurse fehlen', async () => {
    expect(text(await page('Public'), 'licence-mode')).toContain('Gesperrte Quellen');
  });
});
