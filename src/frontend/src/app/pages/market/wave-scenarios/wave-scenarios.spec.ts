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

  it('zeichnet das Primärszenario durchgezogen, alles Weitere gestrichelt', async () => {
    const f = await open();
    expect(f.nativeElement.querySelectorAll('.arrow:not(.dashed)')).toHaveLength(1);
    expect(f.nativeElement.querySelectorAll('.arrow.dashed').length).toBeGreaterThan(0);
    expect([...f.nativeElement.querySelectorAll('[data-testid="box-title"]')].map((t: Element) => t.textContent!.replaceAll('\u00a0', ' '))).toEqual(['62 % 240 – 300 $', '28 % 120 – 140 $']);
  });

  it('nennt je Szenario Chance, Kurs und Zeitraum und was offen bleibt', async () => {
    const f = await open();
    expect(text(f, 'scenario-0')).toContain('Primär');
    expect(text(f, 'scenario-0')).toContain('März bis Juni 2024');
    expect(text(f, 'scenario-1')).toContain('Sekundär');
    expect(text(f, 'scenario-open')).toContain('10');
    expect(text(f, 'scenario-record')).toContain('70 früheren Fällen');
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
});
