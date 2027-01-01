import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { el, setup, showView } from '../../../testing';
import { PageViews } from '../page-views';
import { ViewTabs } from './view-tabs';

const VIEWS = [{ id: 'eins', label: 'Eins', question: 'Was ist eins?' }, { id: 'zwei', label: 'Zwei', tone: 'good' as const }];

describe('ViewTabs', () => {
  let fixture: ComponentFixture<ViewTabs>;

  beforeEach(async () => {
    const { create } = await setup(ViewTabs);
    fixture = create();
    fixture.componentRef.setInput('views', VIEWS);
    fixture.componentRef.setInput('current', 'eins');
    fixture.detectChanges();
  });

  it('nennt alle Ansichten, markiert die gewählte und sagt, was man dort erfährt', () => {
    expect(el(fixture, 'view-eins')!.getAttribute('aria-current')).toBe('page');
    expect(el(fixture, 'view-zwei')!.getAttribute('aria-current')).toBeNull();
    expect(el(fixture, 'view-zwei')!.querySelector('.dot.good')).not.toBeNull();
    expect(el(fixture, 'view-eins')!.getAttribute('title')).toBe('Was ist eins?');
    expect(TestBed.inject(PageViews).shown()).toEqual(VIEWS);
    fixture.destroy();
    expect(TestBed.inject(PageViews).shown()).toEqual([]);
  });

  it('hält die Ansicht in der Adresse und lässt andere Angaben dort stehen', async () => {
    await TestBed.inject(Router).navigate([], { queryParams: { coin: 'ETH' } });
    await showView(fixture, 'zwei');
    expect(el(fixture, 'view-zwei')!.getAttribute('href')).toBe('/?coin=ETH&ansicht=zwei');
    // Die erste Ansicht ist die Vorgabe und braucht keine Angabe.
    expect(el(fixture, 'view-eins')!.getAttribute('href')).toBe('/?coin=ETH');
  });

  it('springt nur an den Anfang der neuen Ansicht, wenn man schon darunter ist', () => {
    const start = (fixture.nativeElement as HTMLElement).firstElementChild as HTMLElement;
    const jump = vi.fn();
    let top = 200;
    start.scrollIntoView = jump;
    start.getBoundingClientRect = () => ({ top }) as DOMRect;
    fixture.componentRef.setInput('current', 'zwei');
    fixture.detectChanges();
    expect(jump).not.toHaveBeenCalled();
    top = -500;
    fixture.componentRef.setInput('current', 'eins');
    fixture.detectChanges();
    expect(jump).toHaveBeenCalledOnce();
  });
});
