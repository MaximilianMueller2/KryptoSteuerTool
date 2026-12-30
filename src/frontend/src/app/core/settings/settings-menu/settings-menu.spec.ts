import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SettingsMenu } from './settings-menu';

describe('SettingsMenu', () => {
  const clear = () => { localStorage.clear(); document.documentElement.style.fontSize = ''; };
  beforeEach(clear);
  afterEach(clear);

  const start = () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(SettingsMenu);
    fixture.detectChanges();
    const find = <T extends HTMLElement>(id: string) => (fixture.nativeElement as HTMLElement).querySelector<T>(`[data-testid="${id}"]`);
    return { fixture, find };
  };

  it('stellt die Schrift der ganzen Seite größer und merkt sich das', () => {
    let { fixture, find } = start();
    expect(document.documentElement.style.fontSize).toBe('');
    find('settings-open')!.click();
    fixture.detectChanges();
    expect(find<HTMLInputElement>('text-size-normal')!.checked).toBe(true);
    find('text-size-sehr-gross')!.click();
    expect(document.documentElement.style.fontSize).toBe('125%');

    document.documentElement.style.fontSize = '';
    ({ fixture, find } = start());
    expect(document.documentElement.style.fontSize).toBe('125%');
    find('settings-open')!.click();
    fixture.detectChanges();
    find('text-size-normal')!.click();
    // Ohne Angabe gilt wieder die Größe aus dem Browser.
    expect(document.documentElement.style.fontSize).toBe('');
  });

  it('bleibt nach der Wahl offen und schließt bei einem Klick daneben oder mit Escape', () => {
    const { fixture, find } = start();
    const open = () => { find('settings-open')!.click(); fixture.detectChanges(); };
    open();
    find('text-size-gross')!.click();
    fixture.detectChanges();
    expect(find('settings-panel')).not.toBeNull();
    document.body.click();
    fixture.detectChanges();
    expect(find('settings-panel')).toBeNull();
    open();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(find('settings-panel')).toBeNull();
  });

  it('führt zu den Seiten, die man nur selten braucht', () => {
    const { fixture, find } = start();
    find('settings-open')!.click();
    fixture.detectChanges();
    expect([...find('settings-panel')!.querySelectorAll('a')].map((a) => a.getAttribute('href'))).toEqual(['/daten', '/ueber', '/status']);
  });

  it('nimmt eine unbekannte gemerkte Größe nicht an', () => {
    localStorage.setItem('ks-schriftgroesse', 'riesig');
    start();
    expect(document.documentElement.style.fontSize).toBe('');
  });
});
