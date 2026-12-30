import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { FactorMap } from './factor-map';
import { studyOf, verdictOf } from './factor-table';

describe('Geprüfte Faktoren', () => {
  it('wertet nur, was in beiden Zeiträumen spürbar half', () => {
    const f = (first: number | null, second: number) => verdictOf({ name: 'x', about: '', first, second });
    expect([f(-2, -1), f(-3.3, 7.5), f(-0.3, -0.3), f(null, -2), f(1, 2)]).toEqual(['both', 'once', 'never', 'once', 'never']);
  });

  // Der einleitende Satz behauptet das; ändert eine neue Messung etwas daran, muss auch er sich ändern.
  it('kein Faktor half bisher in beiden Zeiträumen', () => {
    for (const kind of ['stocks', 'commodities'] as const) expect(studyOf(kind).groups.flatMap((g) => g.factors).filter((f) => verdictOf(f) === 'both')).toEqual([]);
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
