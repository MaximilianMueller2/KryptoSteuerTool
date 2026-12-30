import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { ProfileCard, ProfileOverview } from '../../../core/api/models';

/** Reiter „Steuererklärung“: je Person oder Unternehmen eine Karte mit Steuer-ID, Konten und den Steuererklärungen je Jahr. */
@Component({
  selector: 'ks-profiles-page',
  imports: [Alert, DatePipe, FormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule],
  templateUrl: './profiles-page.html',
  styleUrl: './profiles-page.scss',
})
export class ProfilesPage {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);

  protected readonly data = signal<ProfileOverview | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  /** Profil, für das gerade ein weiteres Jahr angelegt wird. */
  protected readonly adding = signal<string | null>(null);
  private readonly picked = signal<Record<string, number>>({});

  constructor() {
    this.api.taxProfiles().subscribe({ next: (d) => this.data.set(d), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected names(accounts: { name: string }[]): string {
    return accounts.map((a) => a.name).join(', ');
  }

  protected freeYears(p: ProfileCard, d: ProfileOverview): number[] {
    return d.years.filter((y) => !p.returns.some((r) => r.year === y));
  }

  /** Vorgabe ist das letzte abgeschlossene Jahr, für das es noch keine Steuererklärung gibt. */
  protected yearFor(p: ProfileCard, d: ProfileOverview): number {
    const free = this.freeYears(p, d);
    const picked = this.picked()[p.id];
    return free.includes(picked) ? picked : (free.find((y) => y < d.years[0]) ?? free[0]);
  }

  protected pickYear(id: string, year: number): void {
    this.picked.update((v) => ({ ...v, [id]: year }));
  }

  protected create(p: ProfileCard, year: number): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.createTaxReturn(p.id, year).subscribe({
      next: (r) => void this.router.navigate(['/steuererklaerung', r.id]),
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
