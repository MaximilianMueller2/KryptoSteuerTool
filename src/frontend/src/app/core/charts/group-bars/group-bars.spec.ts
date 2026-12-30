import { el, setup } from '../../../testing';
import { BarGroup, GroupBars } from './group-bars';

describe('Säulen im Vergleich', () => {
  it('hängt Negatives unter die Nulllinie und nennt nur gezeigte Reihen', async () => {
    const fixture = setup(GroupBars).create();
    const groups: BarGroup[] = [{ key: 'a', label: 'Jan', bars: [{ series: 0, value: 0.3 }, { series: 1, value: -0.1 }], text: 'Januar' }, { key: 'b', label: 'Feb', bars: [{ series: 0, value: 0 }], text: 'Februar' }];
    fixture.componentRef.setInput('groups', groups);
    fixture.componentRef.setInput('series', [{ name: 'Vorher', color: 'red' }, { name: 'Nachher', color: 'blue' }, { name: 'Fehlt', color: 'green' }]);
    fixture.componentRef.setInput('format', String);
    fixture.componentRef.setInput('selected', 'b');
    const picked: string[] = [];
    fixture.componentInstance.picked.subscribe((k) => picked.push(k));
    await fixture.whenStable();
    const place = [...el(fixture, 'group-a')!.querySelectorAll<HTMLElement>('.bar')].map((b) => [Math.round(parseFloat(b.style.top)), Math.round(parseFloat(b.style.height)), b.classList.contains('down')]);
    expect(place).toEqual([[0, 75, false], [75, 25, true]]);
    expect([...(fixture.nativeElement as HTMLElement).querySelectorAll('.legend li')].map((l) => l.textContent)).toEqual(['Vorher', 'Nachher']);
    expect(el(fixture, 'group-b')!.getAttribute('aria-pressed')).toBe('true');
    el(fixture, 'group-a')!.click();
    expect(picked).toEqual(['a']);
  });
});
