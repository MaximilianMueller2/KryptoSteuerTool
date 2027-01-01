import { ComponentRef } from '@angular/core';
import { el, setup, text } from '../../testing';
import { ChoicePicker } from './choice';

describe('Auswahl zum Antippen', () => {
  function open(inputs: Record<string, unknown>) {
    const fixture = setup(ChoicePicker).create();
    const ref = fixture.componentRef as ComponentRef<ChoicePicker<string>>;
    for (const [key, value] of Object.entries({ options: [{ id: 'a', label: 'Eins' }, { id: 'b', label: 'Zwei' }], chosen: ['a'], prefix: 'x', ...inputs })) ref.setInput(key, value);
    fixture.detectChanges();
    const picked: string[] = [];
    ref.instance.picked.subscribe((p) => picked.push(p));
    return { fixture, picked };
  }

  it('sagt vorher, dass mehreres geht, und zeigt Kästchen', () => {
    const { fixture, picked } = open({ multiple: true, empty: 'Ohne Auswahl gilt alles.' });
    expect(text(fixture, 'x-several')).toBe('Mehreres möglich. Ohne Auswahl gilt alles.');
    expect(['x-a', 'x-b'].map((id) => [el(fixture, id)!.getAttribute('role'), el(fixture, id)!.getAttribute('aria-checked'), el(fixture, id)!.querySelector('.box')!.textContent])).toEqual([['checkbox', 'true', 'check_box'], ['checkbox', 'false', 'check_box_outline_blank']]);
    el(fixture, 'x-b')!.click();
    expect(picked).toEqual(['b']);
  });

  it('zeigt bei einer einzigen Antwort weder Kästchen noch Hinweis', () => {
    const { fixture } = open({});
    expect(el(fixture, 'x-several')).toBeNull();
    expect(fixture.nativeElement.querySelector('.box')).toBeNull();
    expect(el(fixture, 'x-a')!.getAttribute('aria-pressed')).toBe('true');
    expect(el(fixture, 'x-b')!.getAttribute('aria-pressed')).toBe('false');
  });
});
