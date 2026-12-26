import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { HealthApi, HealthResponse } from '../api/health-api';

type HealthState =
  | { kind: 'loading' }
  | { kind: 'loaded'; report: HealthResponse }
  | { kind: 'unreachable' };

@Component({
  selector: 'ks-health-page',
  imports: [MatButtonModule, MatIconModule],
  template: `
    <div class="page-head">
      <h1 i18n="@@health.pageTitle">Systemstatus</h1>
      <p i18n="@@health.lead">Hier siehst du, ob Backend und Datenbank laufen.</p>
    </div>
    <section class="panel">
      @switch (state().kind) {
        @case ('loading') {
          <p i18n="@@health.loading">Prüfe die Verbindung …</p>
        }
        @case ('unreachable') {
          <p data-testid="api-status" class="line"><mat-icon class="bad">cancel</mat-icon> <span i18n="@@health.unreachable">Backend nicht erreichbar</span></p>
        }
        @default {
          @if (report(); as r) {
            <p data-testid="api-status" class="line">
              <mat-icon [class.bad]="r.status !== 'Healthy'">{{ r.status === 'Healthy' ? 'check_circle' : 'cancel' }}</mat-icon>
              <span><ng-container i18n="@@health.api">Backend</ng-container> {{ r.status === 'Healthy' ? 'läuft' : 'meldet ein Problem' }}</span>
            </p>
            <p data-testid="db-status" class="line">
              <mat-icon [class.bad]="r.database !== 'Up'">{{ r.database === 'Up' ? 'check_circle' : 'cancel' }}</mat-icon>
              <span><ng-container i18n="@@health.database">Datenbank</ng-container> {{ r.database === 'Up' ? 'läuft' : 'nicht erreichbar' }}</span>
            </p>
            <p class="muted version"><ng-container i18n="@@health.version">Version</ng-container> {{ r.version }}</p>
          }
        }
      }
      <button matButton="outlined" (click)="refresh()" i18n="@@health.refresh">Erneut prüfen</button>
    </section>
  `,
  styles: `
    .line { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; }
    .line mat-icon { color: var(--ks-ok); }
    .line mat-icon.bad { color: var(--mat-sys-error); }
    .version { font: var(--mat-sys-body-small); overflow-wrap: anywhere; }
  `,
})
export class HealthPage {
  private readonly api = inject(HealthApi);

  protected readonly state = signal<HealthState>({ kind: 'loading' });

  constructor() {
    this.refresh();
  }

  protected report(): HealthResponse | null {
    const current = this.state();
    return current.kind === 'loaded' ? current.report : null;
  }

  protected refresh(): void {
    this.state.set({ kind: 'loading' });
    this.api.getHealth().subscribe({
      next: (report) => this.state.set({ kind: 'loaded', report }),
      error: () => this.state.set({ kind: 'unreachable' }),
    });
  }
}
