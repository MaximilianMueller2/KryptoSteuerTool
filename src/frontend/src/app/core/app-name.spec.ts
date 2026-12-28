import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router, TitleStrategy, provideRouter } from '@angular/router';
import { routes } from '../app.routes';
import { AppTitle } from './app-name';

describe('Name der App', () => {
  it('steht im Titel des Browsers hinter dem Namen der Seite', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: 'konten', title: 'Konten', children: [] }, { path: 'ohne', children: [] }]), { provide: TitleStrategy, useClass: AppTitle }] });
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/konten');
    expect(TestBed.inject(Title).getTitle()).toBe('Konten – Benouly FA');
    await router.navigateByUrl('/ohne');
    expect(TestBed.inject(Title).getTitle()).toBe('Benouly FA – Total Financial Control');
  });

  it('steht nicht noch einmal in den Routen', () => {
    for (const r of routes) if (typeof r.title === 'string') expect(r.title, r.path).not.toMatch(/Benouly|Krypto-Steuer/);
  });
});
