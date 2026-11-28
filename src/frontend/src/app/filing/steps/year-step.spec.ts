import { TestBed } from '@angular/core/testing';
import { YearStep } from './year-step';
import { FilingDraft } from '../filing-draft';
import { OverviewStore } from '../../api/overview-store';
import { el, flushOverview, setup } from '../../testing';

describe('YearStep', () => {
  it('bietet die letzten vier Jahre und alle Jahre mit Daten an und übernimmt die Auswahl', async () => {
    const { http, create } = setup(YearStep, [FilingDraft]);
    const fixture = create();
    TestBed.inject(OverviewStore).refresh();
    flushOverview(http, { years: [2019] });
    await fixture.whenStable();

    const now = new Date().getFullYear();
    const years = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.year strong')].map((s) => Number(s.textContent));
    expect(years).toEqual([2019, now - 3, now - 2, now - 1, now]);
    expect(el(fixture, 'year-2019')!.textContent).toContain('Daten vorhanden');

    (el(fixture, 'year-2019') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(TestBed.inject(FilingDraft).year()).toBe(2019);
    expect(TestBed.inject(FilingDraft).effectiveLabel()).toBe('Steuererklärung 2019');
  });
});
