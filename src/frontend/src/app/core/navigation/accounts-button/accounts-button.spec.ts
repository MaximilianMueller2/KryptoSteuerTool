import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { el, setup, text } from '../../../testing';
import { ConnectionStore } from '../../stores/connection-store';
import { UploadService } from '../../upload/upload-service';
import { AccountsButton } from './accounts-button';

describe('Weg zu den Konten in der Kopfzeile', () => {
  const [running, live] = [signal(false), signal<{ text: string; failed: boolean } | null>(null)];
  function open(url = '/') {
    running.set(false);
    live.set(null);
    const { create } = setup(AccountsButton, [{ provide: ConnectionStore, useValue: { running, live } }]);
    const upload = vi.spyOn(TestBed.inject(UploadService), 'open').mockResolvedValue();
    const fixture = create();
    fixture.componentRef.setInput('url', url);
    fixture.detectChanges();
    const drag = (type: string, files: File[], prevented = false) => {
      const e = new Event(type, { cancelable: true, bubbles: true });
      Object.assign(e, { dataTransfer: { types: files.length ? ['Files'] : ['text/plain'], files, items: [] } });
      if (prevented) e.preventDefault();
      document.dispatchEvent(e);
      fixture.detectChanges();
      return e;
    };
    return { fixture, upload, drag };
  }
  const file = new File(['x'], 'export.csv');

  it('führt immer zu den Konten, sagt wofür, und zeigt, wenn man dort ist', () => {
    const { fixture } = open();
    const link = el(fixture, 'nav-accounts')!;
    expect([link.getAttribute('href'), link.getAttribute('aria-current')]).toEqual(['/konten', null]);
    expect(text(fixture, 'nav-accounts')).toContain('Konten');
    expect(link.getAttribute('title')).toBe('Konten verbinden und Dateien hochladen');
    fixture.componentRef.setInput('url', '/konten/finden');
    fixture.detectChanges();
    expect(link.getAttribute('aria-current')).toBe('true');
  });

  it('zeigt den Stand des Abrufs mit Worten, nicht nur mit Farbe', () => {
    const { fixture } = open();
    live.set({ text: '2 Konten live', failed: false });
    fixture.detectChanges();
    expect(text(fixture, 'accounts-live')).toBe('2 Konten live');
    // Läuft alles, steht kein Zeichen am Knopf.
    expect(el(fixture, 'nav-accounts')!.querySelector('mat-icon')).toBeNull();
    live.set({ text: '2 Konten live', failed: true });
    fixture.detectChanges();
    expect(text(fixture, 'accounts-failed')).toContain('Abruf gestört');
    expect(el(fixture, 'accounts-failed')!.querySelector('mat-icon')?.textContent).toBe('sync_problem');
    expect(el(fixture, 'nav-accounts')!.getAttribute('title')).toContain('Abruf gestört');
    running.set(true);
    fixture.detectChanges();
    expect(text(fixture, 'accounts-running')).toContain('Aktualisiere');
  });

  it('nimmt Dateien an, die irgendwo in der App abgelegt werden', async () => {
    const { fixture, upload, drag } = open();
    expect(drag('dragover', [file]).defaultPrevented).toBe(true);
    expect(text(fixture, 'nav-accounts')).toContain('Hier loslassen');
    expect(drag('drop', [file]).defaultPrevented).toBe(true);
    await vi.waitFor(() => expect(upload).toHaveBeenCalledWith([{ file, path: 'export.csv' }]));
    expect(text(fixture, 'nav-accounts')).toContain('Konten');
  });

  it('lässt Text und Felder in Ruhe, die Dateien selbst annehmen', () => {
    const { upload, drag } = open();
    expect(drag('drop', []).defaultPrevented).toBe(false);
    drag('drop', [file], true);
    expect(upload).not.toHaveBeenCalled();
  });
});
