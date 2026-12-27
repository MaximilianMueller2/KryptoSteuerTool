import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ChartDef } from '../market-charts';
import { marketView } from '../testing';
import { MarketChart } from './market-chart';

describe('MarketChart ohne Daten', () => {
  const def = { id: 'm2', area: 'money', heading: 'US M2 Money Supply', help: '', source: 'fred-monthly', format: String, lines: () => [{ name: 'M2', values: [null, null] }] } as unknown as ChartDef;
  const text = (refreshing: boolean) => {
    const fixture = TestBed.createComponent(MarketChart);
    fixture.componentRef.setInput('view', marketView({ refreshing }));
    fixture.componentRef.setInput('def', def);
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).querySelector('[data-testid="chart-missing"]')?.textContent;
  };

  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([])] }));

  it('nennt das Schaubild und sagt, ob es noch lädt oder die Quelle fehlt', () => {
    expect(text(true)).toMatch(/US M2 Money Supply.*Wird noch geladen/);
    expect(text(false)).toMatch(/US M2 Money Supply.*nicht erreichbar/);
  });
});
