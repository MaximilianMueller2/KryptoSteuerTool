import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { FactorMap } from './factor-map';
import { studyOf, verdictOf } from './factor-table';

describe('Geprüfte Faktoren', () => {
  it('wertet nur, was in beiden Zeiträumen spürbar half', () => {
    const f = (first: number | null, second: number) => verdictOf({ name: 'x', about: '', first, second });
    expect([f(-2, -1), f(-3.3, 7.5), f(-0.3, -0.3), f(null, -2), f(1, 2)]).toEqual(['both', 'once', 'never', 'once', 'never']);
  });

  // Die einleitenden Sätze behaupten das; ändert eine neue Messung etwas daran, müssen auch sie sich ändern.
  it('nennt in der Einleitung, wie viele Faktoren geprüft sind und wie viele zweimal halfen', () => {
    const of = (kind: 'stocks' | 'commodities') => studyOf(kind).groups.flatMap((g) => g.factors);
    const helped = (kind: 'stocks' | 'commodities') => of(kind).filter((f) => verdictOf(f) === 'both');
    expect(helped('stocks')).toEqual([]);
    expect(studyOf('stocks').lead).toContain(`Keiner von ${of('stocks').length} `);
    expect(helped('commodities').length).toBe(5);
    expect(studyOf('commodities').lead).toContain(`Von ${of('commodities').length} geprüften Faktoren machten fünf`);
  });

  it('sagt zu jedem Faktor, der zweimal half, was daraus wurde; nur die Öllager zählen', () => {
    const helped = studyOf('commodities').groups.flatMap((g) => g.factors).filter((f) => verdictOf(f) === 'both');
    expect(helped.every((f) => f.use)).toBe(true);
    expect(helped.filter((f) => f.use!.startsWith('zählt')).map((f) => f.name)).toEqual(['Öllager der USA']);
  });

  it('zeigt jeden Faktor mit beiden Messwerten und dem Ergebnis', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(FactorMap);
    fixture.componentRef.setInput('kind', 'stocks');
    await fixture.whenStable();
    const text = (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
    expect(text).toContain('Keiner von 20 geprüften Faktoren');
    expect(text).toMatch(/Kurzfristige Zinsen\s*−2,8 %\s*\+8,3 %\s*half einmal/);
    expect(text).toContain('geänderte Gewinnschätzungen');
  });
});
