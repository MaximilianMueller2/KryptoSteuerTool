import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { By } from '@angular/platform-browser';
import { TestBed } from '@angular/core/testing';
import { el, text } from '../../../testing';
import { forecastView, scenarioOf } from '../testing';
import { WaveScenarios } from './wave-scenarios';

describe('WaveScenarios', () => {
  const open = async (view = forecastView()) => {
    const fixture = TestBed.createComponent(WaveScenarios);
    fixture.componentRef.setInput('view', view);
    await fixture.whenStable();
    return fixture;
  };

  it('zeichnet das Primärszenario durchgezogen, das Sekundärszenario gestrichelt', async () => {
    const f = await open();
    expect(f.nativeElement.querySelectorAll('.arrow:not(.dashed)')).toHaveLength(2);
    expect(f.nativeElement.querySelectorAll('.arrow.dashed')).toHaveLength(1);
    expect([...f.nativeElement.querySelectorAll('[data-testid="box-title"]')].map((t: Element) => t.textContent!.replaceAll('\u00a0', ' '))).toEqual(['62 % 240 – 300 $', '28 % 120 – 140 $']);
  });

  it('nennt je Szenario Chance, Kurs und Zeitraum und was offen bleibt', async () => {
    const f = await open();
    expect(text(f, 'scenario-0')).toContain('Am wahrscheinlichsten');
    expect(text(f, 'scenario-0')).toContain('März bis Juni 2024');
    expect(text(f, 'scenario-1')).toContain('Auch möglich');
    expect(text(f, 'scenario-open')).toContain('10');
    expect(text(f, 'scenario-record')).toContain('70 früheren Fällen');
  });

  it('trennt, was das Szenario ausmacht, von dem, was danach üblich ist', async () => {
    const f = await open();
    expect(text(f, 'scenario-0')).toMatch(/ohne vorher unter 140.\$ zu fallen.*240.*Danach möglich.*200/s);
    expect(text(f, 'scenario-1')).not.toContain('Danach möglich');
  });

  it('zeichnet beim Sekundärszenario keinen Schritt danach', async () => {
    const [first, second] = scenarioOf().scenarios;
    const later = { ...first.steps[0], from: 180, to: 210, chance: 0.25, early: '2024-07-01', middle: '2024-08-01', late: '2024-09-01' };
    const view = forecastView();
    const f = await open({ ...view, outlook: { ...view.outlook, scenarios: [scenarioOf({ scenarios: [first, { ...second, steps: [...second.steps, later] }] })] } });
    expect(f.nativeElement.querySelectorAll('.arrow.dashed')).toHaveLength(1);
  });

  it('wechselt zwischen Wochen und Monaten', async () => {
    const f = await open();
    el(f, 'scale-weeks')!.querySelector('button')!.click();
    await f.whenStable();
    expect(text(f, 'scenario-open')).toContain('in 4 Monaten');
  });

  it('kommt ohne klares Szenario aus', async () => {
    const view = forecastView();
    const f = await open({ ...view, outlook: { ...view.outlook, scenarios: [scenarioOf({ scenarios: [] })] } });
    expect(el(f, 'scenario-0')).toBeNull();
    expect(f.nativeElement.textContent).toContain('kein klarer Weg');
  });

  it('folgt dem Verlauf mit Schwüngen, nennt Widerstände und zeigt den Korridor', async () => {
    const view = forecastView();
    const [first, ...rest] = view.outlook.scenarios.find((s) => s.id === 'months')!.scenarios;
    const route = {
      points: [{ day: view.outlook.day, price: view.outlook.price, level: null, goal: false }, { day: '2024-02-01', price: 220, level: 220, goal: false }, { day: '2024-03-01', price: 205, level: null, goal: false }, { day: '2024-05-01', price: 260, level: null, goal: true }],
      every: 30, low: [200, 190, 180, 185], high: [200, 230, 260, 290],
    };
    const f = await open({ ...view, outlook: { ...view.outlook, scenarios: [scenarioOf({ scenarios: [{ ...first, route }, ...rest], levels: [{ price: 220, turns: 3 }] })] } });
    expect(f.nativeElement.querySelector('.arrow:not(.dashed)').getAttribute('d').split('L')).toHaveLength(4);
    expect(f.nativeElement.querySelector('.area')).not.toBeNull();
    expect(f.nativeElement.textContent).toContain('Widerstand 220');
    expect(text(f, 'scenario-keys')).toContain('8 von 10');
    expect(text(f, 'scenario-keys')).toContain('Zweitwahrscheinlichster Weg');
  });

  it('behält Zeitraum und Ausschnitt, wenn neue Kurse eintreffen, und zeigt bei einem anderen Coin dessen Ausschnitt', async () => {
    const f = await open();
    el(f, 'scale-weeks')!.querySelector('button')!.click();
    await f.whenStable();
    const chart = () => f.debugElement.query(By.directive(TimeChart)).componentInstance as TimeChart;
    const standard = chart().choice();
    chart().choice.set({ span: { from: 5, to: 25 } });
    await f.whenStable();

    f.componentRef.setInput('view', structuredClone(forecastView()));
    await f.whenStable();
    expect(text(f, 'scenario-open')).toContain('in 4 Monaten');
    expect(chart().choice()).toEqual({ span: { from: 5, to: 25 } });

    f.componentRef.setInput('view', forecastView({ coin: { symbol: 'ETH', name: 'Ethereum' } }));
    await f.whenStable();
    expect(text(f, 'scenario-open')).toContain('in 4 Monaten');
    expect(chart().choice()).toEqual(standard);
  });
});
