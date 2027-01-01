import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { HealthApi, HealthResponse } from '../../core/api/health-api';
import { PageInfo } from '../../core/navigation/page-info/page-info';

type HealthState =
  | { kind: 'loading' }
  | { kind: 'loaded'; report: HealthResponse }
  | { kind: 'unreachable' };

@Component({
  selector: 'ks-health-page',
  imports: [PageInfo, MatButtonModule, MatIconModule],
  templateUrl: './health-page.html',
  styleUrl: './health-page.scss',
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
