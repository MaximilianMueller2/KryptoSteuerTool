import { provideRouter } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { clearSignalOf, forecastView } from '../testing';
import { ClearSignals } from './clear-signals';

describe('ClearSignals', () => {
  const render = (inputs: Record<string, unknown> = {}) => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(ClearSignals);
    for (const [name, value] of Object.entries({ view: forecastView().signals, ...inputs })) fixture.componentRef.setInput(name, value);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return { host, at: (id: string) => host.querySelector(`[data-testid="${id}"]`)?.textContent?.replace(/\s+/g, ' ').trim() };
  };

  it('trennt Boden und Top und hebt aktive Signale hervor', () => {
    const { host, at } = render();
    expect(at('signals-today')).toContain('2 von 3 Boden-Signalen, 0 von 1 Top-Signalen aktiv.');
    expect(at('signals-bottom')).toContain('Boden2 von 3');
    expect(at('signal-realized-price')).toMatch(/aktiv seit 20\.01\.2024.*94 bis 100 % der Fälle \(6 Phasen\)/);
    expect(at('signal-puell-low')).toContain('zuletzt 28.12.2022');
    expect(at('signal-rhodl')).toContain('noch nie');
    expect(host.querySelectorAll('li.on')).toHaveLength(2);
  });

  it('sagt offen, dass sich die Wirkung der Rotation umgekehrt hat', () => {
    expect(render().at('signals-rotation')).toMatch(/Gerade nicht auffällig ?zuletzt auffällig am 09\.10\.2023.*Bis 2018: in 98 % .*Seit 2019: in 8 %.*Die Wirkung hat sich umgekehrt/);
  });

  it('nennt fehlende Daten statt eines Neins', () => {
    expect(render({ view: { signals: [clearSignalOf({ active: null, since: null })] } }).at('signal-realized-price')).toContain('gerade keine Daten');
  });

  it('passt für den Überblick in eine Zeile mit Verweis', () => {
    const { host, at } = render({ brief: true });
    expect(at('signals-brief')).toContain('eher für einen Boden');
    expect(host.querySelector('a')?.getAttribute('href')).toContain('ansicht=signale');
    expect(host.querySelector('.panel')).toBeNull();
  });
});
