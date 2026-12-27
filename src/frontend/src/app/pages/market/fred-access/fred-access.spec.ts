import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FRED, FredStatus } from '../../../core/api/fred-api';
import { FredAccess } from './fred-access';

describe('FredAccess', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<FredAccess>;
  const el = (id: string) => (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>(`[data-testid="${id}"]`);
  const source = (error: string | null, provider = FRED) => [{ id: 'fed-rate', provider, website: 'https://fred.stlouisfed.org/', checkedAtUtc: null, error }];

  async function open(status: Partial<FredStatus>, error: string | null = 'Nicht erreichbar'): Promise<void> {
    fixture.componentRef.setInput('sources', source(error));
    await fixture.whenStable();
    http.expectOne('/api/fred').flush({ hasKey: false, rejected: false, retryAtUtc: null, ...status });
    await fixture.whenStable();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [FredAccess], providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(FredAccess);
  });

  afterEach(() => http.verify());

  it('bietet bei einer Störung ohne Schlüssel die Einrichtung an und lädt danach neu', async () => {
    let changed = 0;
    fixture.componentInstance.changed.subscribe(() => changed++);
    await open({ retryAtUtc: '2026-12-27T19:00:00Z' });
    expect(el('fred-setup')?.textContent).toMatch(/aktualisiert\.\s+Ein kostenloser Schlüssel behebt das\./);
    expect(el('fred-retry')).not.toBeNull();

    const input = el('fred-key') as HTMLInputElement;
    input.value = ' abc ';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    (el('fred-save') as HTMLButtonElement).click();
    const wrong = http.expectOne('/api/fred/key');
    expect(wrong.request.body).toEqual({ key: 'abc' });
    wrong.flush({ detail: 'FRED kennt diesen Schlüssel nicht.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(el('fred-error')?.textContent).toContain('kennt diesen Schlüssel nicht');

    (el('fred-save') as HTMLButtonElement).click();
    http.expectOne('/api/fred/key').flush(null);
    http.expectOne('/api/fred').flush({ hasKey: true, rejected: false, retryAtUtc: null });
    await fixture.whenStable();
    expect(changed).toBe(1);
    expect(el('fred-setup')).toBeNull();
    expect(el('fred-down')).toBeNull();
    expect(el('fred-notice')?.textContent).toContain('not endorsed or certified');
  });

  it('schweigt, solange alles läuft', async () => {
    await open({}, null);
    expect(fixture.nativeElement.textContent.trim()).toBe('');
  });

  it('meldet einen abgelehnten Schlüssel und öffnet die Einrichtung', async () => {
    await open({ hasKey: true, rejected: true });
    expect(el('fred-setup')?.hasAttribute('open')).toBe(true);
    expect(el('fred-setup')?.textContent).toContain('nimmt deinen Schlüssel nicht mehr an');
  });
});
