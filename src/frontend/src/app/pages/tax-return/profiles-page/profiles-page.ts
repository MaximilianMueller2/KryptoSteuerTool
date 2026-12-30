import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { ProfileCard, ProfileOverview } from '../../../core/api/models';

/** Das letzte abgeschlossene Jahr; das laufende steht nur als Vorschau zur Wahl. */
const lastFullYear = (d: ProfileOverview): number => d.years[1] ?? d.years[0];

/** Reiter „Steuererklärung“: je Person oder Unternehmen eine Karte mit Steuer-ID, Konten und den Steuererklärungen je Jahr. */
@Component({
  selector: 'ks-profiles-page',
  imports: [Alert, DatePipe, FormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MatSelectModule],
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
  protected readonly firstName = signal('');
  protected readonly lastName = signal('');
  protected readonly firstYear = signal<number | null>(null);
  protected readonly lastFullYear = lastFullYear;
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

  /** Erste Steuererklärung: Name und Jahr genügen, alles andere fragt die Strecke der Reihe nach. */
  protected begin(d: ProfileOverview): void {
    const [firstName, lastName] = [this.firstName().trim(), this.lastName().trim()];
    if (!firstName || !lastName) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.saveTaxProfile(null, { kind: 'Person', data: { firstName, lastName }, accountIds: d.unassignedAccounts.map((a) => a.id) }).pipe(switchMap((p) => this.api.createTaxReturn(p.id, this.firstYear() ?? lastFullYear(d)))).subscribe(this.toReturn);
  }

  protected create(p: ProfileCard, year: number): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.createTaxReturn(p.id, year).subscribe(this.toReturn);
  }

  private readonly toReturn = {
    next: (r: { id: string }) => void this.router.navigate(['/steuererklaerung', r.id]),
    error: (e: unknown) => {
      this.busy.set(false);
      this.error.set(errorMessage(e));
    },
  };
}
