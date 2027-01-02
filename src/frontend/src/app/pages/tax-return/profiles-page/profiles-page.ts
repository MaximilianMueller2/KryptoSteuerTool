import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { EMPTY, catchError, concatMap, from, map, switchMap } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { ProfileCard, ProfileOverview, ReturnListItem } from '../../../core/api/models';
import { PageInfo } from '../../../core/navigation/page-info/page-info';
import { StepFrame } from '../../../core/steps/step-frame/step-frame';

/** Das letzte abgeschlossene Jahr; das laufende steht nur als Vorschau zur Wahl. */
const lastFullYear = (d: ProfileOverview): number => d.years[1] ?? d.years[0];

/** Reiter „Steuererklärung“: je Person oder Unternehmen eine Karte mit Steuer-ID, Konten und den Steuererklärungen je Jahr. */
@Component({
  selector: 'ks-profiles-page',
  imports: [PageInfo, Alert, DatePipe, DecimalPipe, FormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MatSelectModule, StepFrame],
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
  /** Voraussichtliches Ergebnis noch nicht abgegebener Jahre; kommt nach, weil dafür gerechnet wird. */
  private readonly expected = signal<Record<string, { refund: number; joint: boolean }>>({});
  private readonly destroyed = inject(DestroyRef);
  private readonly picked = signal<Record<string, number>>({});

  constructor() {
    this.api.taxProfiles().subscribe({ next: (d) => { this.data.set(d); this.estimate(d); }, error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  /** Eine Rechnung nach der anderen, damit die Übersicht den Rechner nicht belastet. Fällt eine aus, fehlt nur ihr Betrag. */
  private estimate(d: ProfileOverview): void {
    const open = d.profiles.flatMap((p) => p.returns).filter((r) => !r.submittedAtUtc && !!r.progress);
    from(open).pipe(
      concatMap((r) => this.api.taxReturn(r.id).pipe(map((v) => ({ id: r.id, estimate: v.estimate })), catchError(() => EMPTY))),
      takeUntilDestroyed(this.destroyed),
    ).subscribe(({ id, estimate }) => {
      if (estimate) this.expected.update((e) => ({ ...e, [id]: { refund: estimate.refund, joint: estimate.persons === 2 } }));
    });
  }

  /** Erstattung oder Nachzahlung eines Jahres; null, solange es nichts zu nennen gibt. */
  protected outcome(r: ReturnListItem): { amount: number; label: string } | null {
    const known = r.submittedAtUtc ? ((r.refund ?? null) === null ? null : { refund: r.refund!, joint: !!r.joint }) : this.expected()[r.id];
    if (!known) return null;
    const what = known.refund < 0 ? 'Nachzahlung' : 'Erstattung';
    return { amount: Math.abs(known.refund), label: `${r.assessed ? what + ' laut Bescheid' : known.refund < 0 ? 'Voraussichtliche Nachzahlung' : 'Voraussichtliche Erstattung'}${known.joint ? ', gemeinsam' : ''}` };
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
