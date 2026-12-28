import { TestBed } from '@angular/core/testing';
import { el, setup, text } from '../../../testing';
import { UploadService } from '../upload-service';
import { UploadButton } from './upload-button';

describe('Hochladen von jeder Seite', () => {
  function open() {
    const { create } = setup(UploadButton);
    const upload = vi.spyOn(TestBed.inject(UploadService), 'open').mockResolvedValue();
    const fixture = create();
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

  it('öffnet das Fenster per Klick', () => {
    const { fixture, upload } = open();
    el(fixture, 'upload-open')!.click();
    expect(upload).toHaveBeenCalledWith();
  });

  it('nimmt Dateien an, die irgendwo in der App abgelegt werden', async () => {
    const { fixture, upload, drag } = open();
    expect(drag('dragover', [file]).defaultPrevented).toBe(true);
    expect(text(fixture, 'upload-open')).toContain('Hier loslassen');
    expect(drag('drop', [file]).defaultPrevented).toBe(true);
    await vi.waitFor(() => expect(upload).toHaveBeenCalledWith([{ file, path: 'export.csv' }]));
    expect(text(fixture, 'upload-open')).toContain('Hochladen');
  });

  it('lässt Text und Felder in Ruhe, die Dateien selbst annehmen', () => {
    const { upload, drag } = open();
    expect(drag('drop', []).defaultPrevented).toBe(false);
    drag('drop', [file], true);
    expect(upload).not.toHaveBeenCalled();
  });
});
