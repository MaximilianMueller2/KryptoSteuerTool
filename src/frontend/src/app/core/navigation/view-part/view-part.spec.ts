import { Component, signal } from '@angular/core';
import { el, setup, showView, text } from '../../../testing';
import { PageView, currentParts, currentView, grouped, partsOf } from '../current-view';
import { ViewPart } from './view-part';

const VIEWS: PageView[] = [
  ...grouped('Überblick', [{ id: 'ueberblick', label: 'Überblick' }, { id: 'bilanz', label: 'Bilanz', question: 'Half das?' }]),
  ...grouped('Trend', [{ id: 'trend', label: 'Trend' }, { id: 'momentum', label: 'Momentum' }, { id: 'monate', label: 'Monate' }]),
  ...grouped('Leer', []),
  { id: 'allein', label: 'Allein' },
];

@Component({ imports: [ViewPart], template: '<b data-testid="current">{{ current() }}</b>@for (p of parts(); track p.id) {<ks-view-part #x [part]="p">@if (x.open()) {<i [attr.data-testid]="\'in-\' + p.id">Inhalt</i>}</ks-view-part>}' })
class Host {
  readonly views = signal(VIEWS);
  readonly current = currentView(() => this.views());
  readonly parts = currentParts(() => this.views());
}

describe('ViewPart', () => {
  const open = () => {
    const fixture = setup(Host).create();
    fixture.detectChanges();
    return fixture;
  };

  it('zeigt zwei Teile beide offen, den Überblick ohne Überschrift', () => {
    const f = open();
    expect(VIEWS.map((v) => v.label)).toEqual(['Überblick', 'Trend', 'Allein']);
    expect(partsOf(VIEWS).map((v) => v.id)).toEqual(['ueberblick', 'bilanz', 'trend', 'momentum', 'monate', 'allein']);
    expect([!!el(f, 'part-ueberblick'), !!el(f, 'in-ueberblick'), !!el(f, 'in-bilanz')]).toEqual([false, true, true]);
    expect(el(f, 'part-bilanz')!.querySelector('h2 button')).toBeNull();
    // Was man dort erfährt, steht am Info-Zeichen, nicht lose unter der Überschrift.
    expect(text(f, 'part-bilanz')).not.toContain('Half das?');
    el(f, 'part-bilanz')!.querySelector<HTMLElement>('[data-testid="page-info"]')!.click();
    f.detectChanges();
    expect(document.querySelector('[data-testid="page-info-text"]')!.textContent).toContain('Half das?');
  });

  it('öffnet über einen alten Verweis die richtige Ansicht und nur diesen Teil', async () => {
    const f = open();
    await showView(f, 'momentum');
    expect(text(f, 'current')).toBe('trend');
    expect([!!el(f, 'in-trend'), !!el(f, 'in-momentum')]).toEqual([false, true]);
    await showView(f, 'trend');
    expect([!!el(f, 'in-trend'), !!el(f, 'in-momentum')]).toEqual([true, false]);
    await showView(f, 'allein');
    expect([!!el(f, 'part-allein'), !!el(f, 'in-allein')]).toEqual([false, true]);
  });

  it('klappt auf Klick auf und bleibt offen, wenn neue Daten kommen', async () => {
    const f = open();
    await showView(f, 'trend');
    el(f, 'part-momentum')!.click();
    f.detectChanges();
    expect(el(f, 'part-momentum')!.getAttribute('aria-expanded')).toBe('true');
    f.componentInstance.views.set([...VIEWS]);
    f.detectChanges();
    expect(el(f, 'in-momentum')).not.toBeNull();
  });
});
