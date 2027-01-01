import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { el, setup, text } from '../../../testing';
import { AccessGuide } from '../access-guide';
import { AccessWindow } from './access-window';

const guide = (change: Partial<AccessGuide> = {}): AccessGuide => ({
  name: 'Probedienst',
  get: { heading: 'Schlüssel holen', lead: 'Den gibt es dort.', todo: ['Anmelden', 'Kopieren'], site: { url: 'https://dienst.example/', label: 'Seite öffnen' }, facts: ['Kostenlos.'] },
  enter: { heading: 'Hier einfügen', lead: '', label: 'Schlüssel', type: 'password', facts: ['Bleibt auf deinem Rechner.'] },
  save: () => of(null),
  done: { heading: 'Fertig eingerichtet', lead: 'Die Daten kommen jetzt.' },
  ...change,
});

async function open(data: AccessGuide) {
  const close = vi.fn();
  const fixture = setup(AccessWindow, [{ provide: MAT_DIALOG_DATA, useValue: data }, { provide: MatDialogRef, useValue: { close } }]).create();
  await fixture.whenStable();
  const click = async (id: string) => {
    el(fixture, id)!.click();
    await fixture.whenStable();
  };
  const type = async (value: string) => {
    const field = el(fixture, 'access-value') as HTMLInputElement;
    field.value = value;
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  return { fixture, close, click, type };
}

describe('Fenster für einen Zugang', () => {
  it('führt vom Holen über das Einfügen bis fertig und meldet den Erfolg', async () => {
    const save = vi.fn(() => of(null));
    const { fixture, close, click, type } = await open(guide({ save }));
    expect(text(fixture, 'step-note')).toBe('Schritt 1 von 2');
    expect(text(fixture, 'access-todo')).toContain('Anmelden');
    const site = el(fixture, 'access-site') as HTMLAnchorElement;
    expect([site.getAttribute('href'), site.target, site.rel]).toEqual(['https://dienst.example/', '_blank', 'noopener noreferrer']);
    await click('next');
    expect(text(fixture, 'step-title')).toBe('Hier einfügen');
    expect((el(fixture, 'access-value') as HTMLInputElement).type).toBe('password');
    expect((el(fixture, 'access-save') as HTMLButtonElement).disabled).toBe(true);
    await click('back');
    expect(text(fixture, 'step-title')).toBe('Schlüssel holen');
    await click('next');
    await type(' geheim ');
    await click('access-save');
    expect(save).toHaveBeenCalledExactlyOnceWith('geheim');
    expect(text(fixture, 'step-title')).toBe('Fertig eingerichtet');
    await click('access-close');
    expect(close).toHaveBeenCalledExactlyOnceWith(true);
  });

  it('bleibt bei einer Ablehnung beim Eintragen und behält die Eingabe', async () => {
    const { fixture, click, type } = await open(guide({ save: () => throwError(() => new Error('Nicht angenommen.')) }));
    await click('next');
    await type('falsch');
    await click('access-save');
    expect(el(fixture, 'access-error')).not.toBeNull();
    expect((el(fixture, 'access-value') as HTMLInputElement).value).toBe('falsch');
    expect(el(fixture, 'access-done')).toBeNull();
  });

  it('fragt eine einzelne Angabe ohne Umweg, und „Später“ ändert nichts', async () => {
    const { fixture, close, click } = await open(guide({ get: undefined }));
    expect(el(fixture, 'step-note')).toBeNull();
    expect(text(fixture, 'step-title')).toBe('Hier einfügen');
    await click('later');
    expect(close).toHaveBeenCalledExactlyOnceWith(false);
  });
});
