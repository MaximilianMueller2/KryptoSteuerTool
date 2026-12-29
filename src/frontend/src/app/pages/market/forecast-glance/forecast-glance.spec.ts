import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { el, text } from '../../../testing';
import { ForecastView } from '../../../core/api/forecast-api';
import { coinView, forecastView, grindOf } from '../testing';
import { ForecastGlance } from './forecast-glance';

describe('ForecastGlance', () => {
  const open = async (view: ForecastView) => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(ForecastGlance);
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('model', view.outlook.models[0]);
    await fixture.whenStable();
    return fixture;
  };
  const plain = (value: string | null | undefined) => value?.replace(/\s+/g, ' ');

  it('beantwortet die Hauptfragen und führt zur jeweiligen Ansicht', async () => {
    const f = await open(forecastView());
    expect(plain(text(f, 'glance-spannen'))).toMatch(/55 %.*Mitte der Prognose 200 \$/);
    expect(plain(text(f, 'glance-zyklus'))).toMatch(/Tief dieses Zyklus.*150 \$.*62 % Chance/);
    expect(plain(text(f, 'glance-signale'))).toMatch(/Boden.*2\/3.*Top.*0\/1/);
    expect(plain(text(f, 'glance-kaufen'))).toMatch(/ab 180 \$.*−10 % bis dahin/);
    expect(el(f, 'glance-kaufen')!.getAttribute('href')).toContain('ansicht=kaufen');
  });

  it('sagt bei anderen Coins, wie stark sie Bitcoin folgen', async () => {
    const view = forecastView({ signals: null });
    const f = await open({ ...view, buy: { ...view.buy!, trust: 'None' }, outlook: { ...view.outlook, cycle: null, beta: 1.4 } });
    expect(plain(text(f, 'glance-gruende'))).toMatch(/× 1,4.*um 10 %.*um 14 %/);
    expect(el(f, 'glance-zyklus')).toBeNull();
    expect(el(f, 'glance-signale')).toBeNull();
    expect(text(f, 'glance-kaufen')).toContain('keine verlässliche');
  });

  it('warnt vor zermürbenden Phasen', async () => {
    const f = await open(coinView());
    expect(plain(text(f, 'glance-grind'))).toMatch(/64 % Chance.*Solana fiele dann meist um 28 %/);
    expect(el(f, 'glance-grind')!.getAttribute('href')).toContain('ansicht=zyklus');
    f.componentRef.setInput('view', coinView({ grind: grindOf({ phase: 'Correction', fromHigh: -0.21 }) }));
    await f.whenStable();
    expect(plain(text(f, 'glance-grind'))).toMatch(/läuft.*21 % unter seinem Hoch/);
  });
});
