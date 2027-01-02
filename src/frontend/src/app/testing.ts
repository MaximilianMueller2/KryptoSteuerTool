import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Provider, Type } from '@angular/core';
import { ComponentFixture } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Overview } from './core/api/models';

export function setup<T>(component: Type<T>, providers: Provider[] = []): { http: HttpTestingController; create: () => ComponentFixture<T> } {
  TestBed.configureTestingModule({ imports: [component], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), ...providers] });
  return { http: TestBed.inject(HttpTestingController), create: () => TestBed.createComponent(component) };
}

/** Wechselt die Ansicht wie ein Klick im Menü der Seite. */
export async function showView(fixture: ComponentFixture<unknown>, id: string): Promise<void> {
  await TestBed.inject(Router).navigate([], { queryParams: { ansicht: id }, queryParamsHandling: 'merge' });
  fixture.detectChanges();
}

export function el(fixture: ComponentFixture<unknown>, testId: string): HTMLElement | null {
  return (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${testId}"]`);
}

export function text(fixture: ComponentFixture<unknown>, testId: string): string {
  return el(fixture, testId)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
}

export const emptyOverview: Overview = {
  accounts: 0, transactions: 0, years: [], imports: [], prices: 0, ecbRatesUntil: null, openFindings: 0, missingPrices: 0, findingsByKind: {},
  accountStats: [],
};

/** Beantwortet alle offenen Abrufe der Übersicht (die Seiten aktualisieren sie nach Änderungen). */
export function flushOverview(http: HttpTestingController, overview: Partial<Overview> = {}): void {
  http.match('/api/overview').forEach((r) => r.flush({ ...emptyOverview, ...overview }));
}

/** Das gerade geöffnete Schritt-Fenster; es liegt außerhalb der Seite und lädt erst beim Öffnen. */
export async function stepWindow() {
  const window = () => document.querySelector<HTMLElement>('.step-window')!;
  const find = (id: string) => vi.waitFor(() => {
    const found = window()?.querySelector<HTMLButtonElement | HTMLInputElement>(`[data-testid="${id}"]`);
    if (!found || found.disabled) throw new Error(`Fehlt im Fenster: ${id}`);
    return found;
  });
  // Das Fenster steht schon da, bevor sein Inhalt gezeichnet ist.
  await vi.waitFor(() => expect(window()?.querySelector('ks-step-frame')?.textContent?.trim()).toBeTruthy());
  return {
    window,
    press: async (id: string) => (await find(id)).click(),
    type: async (value: string) => {
      const field = (await find('access-value')) as HTMLInputElement;
      field.value = value;
      field.dispatchEvent(new Event('input'));
    },
  };
}
