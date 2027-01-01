import { TestBed } from '@angular/core/testing';
import { el, text } from '../../../testing';
import { StepFrame } from './step-frame';

async function show(inputs: Record<string, unknown>) {
  const fixture = TestBed.createComponent(StepFrame);
  const set = async (values: Record<string, unknown>) => {
    for (const [name, value] of Object.entries(values)) fixture.componentRef.setInput(name, value);
    await fixture.whenStable();
  };
  await set({ heading: 'Erstens', key: 'a', ...inputs });
  document.body.appendChild(fixture.nativeElement);
  return { fixture, set };
}

describe('StepFrame', () => {
  it('sagt, wie weit man ist, und springt beim nächsten Schritt zu dessen Überschrift', async () => {
    const { fixture, set } = await show({ step: 1, steps: 4 });
    expect(text(fixture, 'step-note')).toBe('Schritt 1 von 4');
    expect(document.activeElement).not.toBe(el(fixture, 'step-title'));
    await set({ heading: 'Zweitens', key: 'b', step: 2 });
    expect(fixture.nativeElement.querySelector('[role="progressbar"]').getAttribute('aria-valuenow')).toBe('50');
    expect(document.activeElement).toBe(el(fixture, 'step-title'));
  });

  it('zeigt ohne Schritte keinen Fortschritt', async () => {
    const { fixture } = await show({});
    expect(el(fixture, 'step-note')).toBeNull();
    expect(text(fixture, 'step-title')).toBe('Erstens');
  });
});
