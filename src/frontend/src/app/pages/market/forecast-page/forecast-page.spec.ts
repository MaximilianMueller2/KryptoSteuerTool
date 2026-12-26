import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { forecastView, waveOf } from '../testing';
import { ForecastPage } from './forecast-page';

describe('ForecastPage', () => {
  let fixture: ComponentFixture<ForecastPage>;
  let http: HttpTestingController;
  const text = () => (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  const at = (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${id}"]`)?.textContent?.replace(/\s+/g, ' ');

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ForecastPage);
    fixture.detectChanges();
  });

  it('zeigt sofort den gespeicherten Stand und rechnet nach dem Abruf neu', () => {
    http.expectOne('/api/bitcoin/forecast').flush(forecastView());
    fixture.detectChanges();
    expect(at('horizons')).toContain('in 1 Jahr100 $ bis 400 $');
    expect(at('levels')).toContain('500 $ bisheriges Hochunter 1 %2 %9 %');
    expect(at('check')).toContain('in 30 Tagen 82 %');
    expect(at('wave-record')).toContain('17 von 20');
    expect(text()).toContain('läuft gerade');

    http.expectOne('/api/bitcoin/refresh').flush({});
    http.expectOne('/api/bitcoin/forecast').flush(forecastView({ waves: [] }));
    fixture.detectChanges();
    expect(at('no-wave')).toContain('keine Zählung');
  });

  it('sagt, wenn sich Zählungen widersprechen', () => {
    http.expectOne('/api/bitcoin/forecast').flush(forecastView({ waves: [waveOf(), waveOf({ swing: 0.1, up: false })] }));
    fixture.detectChanges();
    expect(text()).toContain('widersprechen sich');
  });

  it('meldet fehlende Kurse und bietet einen neuen Versuch an', () => {
    http.expectOne('/api/bitcoin/forecast').flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/bitcoin/refresh').flush(null, { status: 502, statusText: 'Bad Gateway' });
    fixture.detectChanges();
    expect(text()).toContain('fehlen die Kurse');

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.banner button')!.click();
    http.expectOne('/api/bitcoin/forecast').flush(forecastView());
    fixture.detectChanges();
    expect(at('horizons')).toBeDefined();
  });

  it('behält den gespeicherten Stand, wenn neue Kurse nicht erreichbar sind', () => {
    http.expectOne('/api/bitcoin/forecast').flush(forecastView());
    http.expectOne('/api/bitcoin/refresh').flush(null, { status: 502, statusText: 'Bad Gateway' });
    fixture.detectChanges();
    expect(at('horizons')).toBeDefined();
    expect(text()).toContain('letzten gespeicherten Stand');
  });
});
