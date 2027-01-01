import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PageViews } from '../page-views';
import { PageInfo } from './page-info';

@Component({ imports: [PageInfo], template: `<h1>Titel</h1><ks-page-info [views]="true">Was diese Seite zeigt.</ks-page-info>` })
class Host {}

describe('PageInfo', () => {
  const create = async () => {
    const f = TestBed.createComponent(Host);
    await f.whenStable();
    const button = f.nativeElement.querySelector('[data-testid="page-info"]') as HTMLButtonElement;
    return { f, button, text: () => document.querySelector('[data-testid="page-info-text"]')?.textContent ?? null };
  };

  it('zeigt den Text erst auf Antippen und schließt ihn wieder', async () => {
    const { f, button, text } = await create();
    expect(text()).toBeNull();
    button.click();
    await f.whenStable();
    expect(text()).toContain('Was diese Seite zeigt.');
    expect(button.getAttribute('aria-expanded')).toBe('true');
    button.click();
    await f.whenStable();
    expect(text()).toBeNull();
  });

  it('nennt, welche Frage jede Ansicht beantwortet', async () => {
    const { f, button, text } = await create();
    TestBed.inject(PageViews).shown.set([{ id: 'a', label: 'Überblick' }, { id: 'b', label: 'Vergleich', question: 'Was ist stärker?' }]);
    button.click();
    await f.whenStable();
    expect(text()).toContain('Vergleich');
    expect(text()).toContain('Was ist stärker?');
    expect(text()).not.toContain('Überblick');
  });
});
