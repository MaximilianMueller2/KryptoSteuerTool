import { TestBed } from '@angular/core/testing';
import { Pickable, ValuePick, find } from './value-pick';

const VALUES: Pickable[] = [
  { id: 'world', name: 'Aktien weltweit', note: 'MSCI World', group: 'Welt' }, { id: 'us', name: 'S&P 500', note: 'Die 500 größten US-Firmen', group: 'Nordamerika' }, { id: 'midcap', name: 'S&P MidCap 400', group: 'Nordamerika' },
  { id: 'dax', name: 'DAX', note: 'Die 40 größten Firmen', group: 'Europa' }, { id: 'germany', name: 'Deutschland', note: 'ähnlich wie DAX und MDAX', group: 'Europa' }, { id: 'france', name: 'Frankreich', note: 'ähnlich wie der CAC 40', group: 'Europa' },
];
const ids = (query: string): string[] => find(VALUES, query).map((v) => v.id);

describe('ValuePick', () => {
  it('findet Indizes egal wie man sie schreibt', () => {
    for (const q of ['s&p 500', 'SP500', 'sp 500', 'S P 500']) expect(ids(q)).toEqual(['us']);
    expect(ids('dax')).toEqual(['dax', 'germany']);
    expect(ids('cac')).toEqual(['france']);
    expect(ids('europa')).toEqual(['dax', 'germany', 'france']);
    expect(ids('größten us')).toEqual(['us']);
    expect(ids('')).toHaveLength(VALUES.length);
    expect(ids('xyz')).toEqual([]);
  });

  it('nennt den gewählten Wert, sucht beim Tippen und meldet die Wahl', async () => {
    const fixture = TestBed.createComponent(ValuePick);
    fixture.componentRef.setInput('label', 'Aktienmarkt');
    fixture.componentRef.setInput('values', VALUES);
    fixture.componentRef.setInput('value', 'dax');
    const picked: string[] = [];
    fixture.componentInstance.picked.subscribe((id) => picked.push(id));
    await fixture.whenStable();
    const input = (fixture.nativeElement as HTMLElement).querySelector('input')!;
    expect(input.value).toBe('DAX');

    input.click();
    await fixture.whenStable();
    expect(document.querySelectorAll('mat-option')).toHaveLength(VALUES.length);
    input.value = 'cac';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    const options = document.querySelectorAll<HTMLElement>('mat-option');
    expect([...options].map((o) => o.querySelector('.value-name')?.textContent)).toEqual(['Frankreich']);
    options[0].click();
    await fixture.whenStable();
    expect(picked).toEqual(['france']);
    expect(input.value).toBe('DAX');
  });
});
