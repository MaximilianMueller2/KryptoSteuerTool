import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { AboutPage } from './about-page';

describe('AboutPage', () => {
  const page = () => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(AboutPage);
    fixture.detectChanges();
    return (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${id}"]`)!.textContent!;
  };

  it('sagt, was die App nicht ist und wer verantwortlich bleibt', () => {
    const at = page();

    for (const word of ['Keine Steuerberatung', 'Keine Anlageberatung', 'Kein Handel', 'Kein Senden ans Finanzamt']) expect(at('about-not')).toContain(word);
    expect(at('about-yours')).toContain('bist du verantwortlich');
    expect(at('about-yours')).toContain('§ 153');
  });
});
