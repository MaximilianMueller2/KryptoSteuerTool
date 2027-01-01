import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { el, setup, text } from '../../../testing';
import { AccountsHelp } from './accounts-help';

async function show(query: string) {
  const { create } = setup(AccountsHelp);
  await TestBed.inject(Router).navigateByUrl('/' + query);
  const fixture = create();
  await fixture.whenStable();
  return fixture;
}

describe('AccountsHelp', () => {
  it('erklärt ohne Anbieter den Weg in drei Schritten', async () => {
    const fixture = await show('');
    expect(text(fixture, 'help-general')).toContain('Konto hinzufügen');
    expect(text(fixture, 'help-phone')).toContain('OneDrive');
  });

  it('sagt bei Scalable, dass es automatisch geht, und nicht das Gegenteil', async () => {
    const fixture = await show('?anbieter=Scalable%20Capital&art=Broker');
    expect(text(fixture, 'help-way')).toContain('jede Stunde');
    expect(text(fixture, 'help-way')).toContain('Trennen');
    expect(el(fixture, 'help-manual')).toBeNull();
  });

  it('nennt die Datei, den Schlüssel und wer etwas sieht', async () => {
    const fixture = await show('?anbieter=Bybit&art=Exchange');
    expect(text(fixture, 'help-file')).toContain('Transaction Log');
    expect(text(fixture, 'help-way')).toContain('Read-Only');
    expect(text(fixture, 'help-way')).toContain('Nur die Börse selbst');
  });

  it('unterscheidet Depot und Bankkonto desselben Hauses', async () => {
    expect(el(await show('?anbieter=ING&art=Bank'), 'help-file')).toBeNull();
    TestBed.resetTestingModule();
    expect(el(await show('?anbieter=ING&art=Broker'), 'help-file')).not.toBeNull();
  });

  it('ist ehrlich, wo es keinen Abruf gibt', async () => {
    expect(text(await show('?anbieter=OKX&art=Exchange'), 'help-way')).toContain('noch nicht nutzen');
    TestBed.resetTestingModule();
    expect(text(await show('?anbieter=Dorfbroker&art=Broker'), 'help-manual')).toContain('Das geht bei diesem Anbieter nicht');
  });
});
