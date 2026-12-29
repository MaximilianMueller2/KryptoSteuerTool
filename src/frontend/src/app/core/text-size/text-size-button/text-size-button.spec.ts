import { TestBed } from '@angular/core/testing';
import { TextSizeButton } from './text-size-button';

describe('TextSizeButton', () => {
  const clear = () => { localStorage.clear(); document.documentElement.style.fontSize = ''; };
  beforeEach(clear);
  afterEach(clear);

  const start = () => {
    TestBed.resetTestingModule();
    const fixture = TestBed.createComponent(TextSizeButton);
    fixture.detectChanges();
    const find = <T extends HTMLElement>(id: string) => (fixture.nativeElement as HTMLElement).querySelector<T>(`[data-testid="${id}"]`);
    return { fixture, find };
  };

  it('stellt die Schrift der ganzen Seite größer und merkt sich das', () => {
    let { fixture, find } = start();
    expect(document.documentElement.style.fontSize).toBe('');
    find('text-size-open')!.click();
    fixture.detectChanges();
    expect(find<HTMLInputElement>('text-size-normal')!.checked).toBe(true);
    find('text-size-sehr-gross')!.click();
    expect(document.documentElement.style.fontSize).toBe('125%');

    document.documentElement.style.fontSize = '';
    ({ fixture, find } = start());
    expect(document.documentElement.style.fontSize).toBe('125%');
    find('text-size-open')!.click();
    fixture.detectChanges();
    find('text-size-normal')!.click();
    // Ohne Angabe gilt wieder die Größe aus dem Browser.
    expect(document.documentElement.style.fontSize).toBe('');
  });

  it('bleibt nach der Wahl offen und schließt bei einem Klick daneben oder mit Escape', () => {
    const { fixture, find } = start();
    const open = () => { find('text-size-open')!.click(); fixture.detectChanges(); };
    open();
    find('text-size-gross')!.click();
    fixture.detectChanges();
    expect(find('text-size-panel')).not.toBeNull();
    document.body.click();
    fixture.detectChanges();
    expect(find('text-size-panel')).toBeNull();
    open();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(find('text-size-panel')).toBeNull();
  });

  it('nimmt eine unbekannte gemerkte Größe nicht an', () => {
    localStorage.setItem('ks-schriftgroesse', 'riesig');
    start();
    expect(document.documentElement.style.fontSize).toBe('');
  });
});
