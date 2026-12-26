import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { KsApi, errorMessage } from '../api/ks-api';
import { ProfileCard, ProfileOverview } from '../api/models';

/** Reiter „Steuererklärung“: je Person oder Unternehmen eine Karte mit Steuer-ID, Konten und den Steuererklärungen je Jahr. */
@Component({
  selector: 'ks-profiles-page',
  imports: [DatePipe, FormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule],
  template: `
    <div class="head">
      <div class="page-head">
        <h1 i18n="@@profiles.title">Steuererklärung</h1>
        <p i18n="@@profiles.lead">
          Trage pro Jahr ein paar Zahlen ein und sieh sofort deine Erstattung. Krypto übernimmt die App aus deinen Konten.
        </p>
      </div>
      <a [matButton]="data()?.profiles?.length ? 'text' : 'filled'" routerLink="/steuererklaerung/profil/neu" class="new" data-testid="new-profile">
        <mat-icon>add</mat-icon> <ng-container i18n="@@profiles.new">Neues Profil</ng-container>
      </a>
    </div>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (data(); as d) {
      @if (d.unassignedAccounts.length) {
        <div class="banner warn" data-testid="unassigned"><mat-icon>link_off</mat-icon>
          <span class="grow"><ng-container i18n="@@profiles.unassigned">Noch keinem Profil zugeordnet:</ng-container> {{ names(d.unassignedAccounts) }}.
            <ng-container i18n="@@profiles.unassigned2">Wähle die Konten im passenden Profil aus.</ng-container></span>
        </div>
      }
      @if (d.profiles.length === 0) {
        <section class="panel empty" data-testid="empty">
          <mat-icon>badge</mat-icon>
          <h2 i18n="@@profiles.emptyTitle">Lege zuerst dein Profil an</h2>
          <p class="muted" i18n="@@profiles.emptyText">Name, Anschrift, Steuer-ID und IBAN. Das dauert etwa 3 Minuten und muss nur einmal sein.</p>
        </section>
      }
      <div class="cards">
        @for (p of d.profiles; track p.id) {
          <article class="card" [attr.data-testid]="'profile-' + p.id">
            <header>
              <span class="avatar"><mat-icon>{{ p.kind === 'Company' ? 'domain' : 'person' }}</mat-icon></span>
              <div class="grow">
                <h2>{{ p.displayName }}</h2>
                <span class="muted small">{{ p.kind === 'Company' ? (p.legalForm ?? 'Unternehmen') : 'Privatperson' }}</span>
              </div>
              <a matIconButton [routerLink]="['/steuererklaerung/profil', p.id]" aria-label="Profil bearbeiten" i18n-aria-label="@@profiles.edit" data-testid="edit"><mat-icon>edit</mat-icon></a>
            </header>

            @if (!p.readable) {
              <div class="banner error"><mat-icon>key_off</mat-icon><span class="grow" i18n="@@profiles.unreadable">Die Angaben lassen sich nicht entschlüsseln, weil der Schlüsselring fehlt.</span></div>
            } @else {
              <dl>
                @if (p.kind === 'Person') { <div><dt i18n="@@profiles.taxId">Steuer-ID</dt><dd data-testid="tax-id">{{ p.maskedTaxId ?? 'fehlt' }}</dd></div> }
                @if (p.maskedTaxNumber) { <div><dt i18n="@@profiles.taxNumber">Steuernummer</dt><dd>{{ p.maskedTaxNumber }}</dd></div> }
                @if (p.taxOffice) { <div><dt i18n="@@profiles.office">Finanzamt</dt><dd>{{ p.taxOffice }}</dd></div> }
                <div><dt i18n="@@profiles.accounts">Konten</dt><dd>{{ p.accounts.length ? names(p.accounts) : 'keine' }}</dd></div>
              </dl>
              @if (p.missing.length) {
                <a class="missing" [routerLink]="['/steuererklaerung/profil', p.id]" data-testid="missing"><mat-icon>info</mat-icon>
                  <span><ng-container i18n="@@profiles.missing">Es fehlt noch:</ng-container> {{ p.missing.join(', ') }}</span></a>
              }
            }

            @if (p.kind === 'Company') {
              <p class="muted small note" data-testid="company-note" i18n="@@profiles.company">
                Hier verwaltest du Steuernummern und Konten des Unternehmens. Die Steuererklärung für Unternehmen erstellt die App nicht, weil dort andere Regeln gelten.
              </p>
            } @else {
              @if (p.returns.length) {
                <ul class="returns">
                  @for (r of p.returns; track r.id) {
                    <li>
                      <a [routerLink]="['/steuererklaerung', r.id]" [attr.data-testid]="'return-' + r.year">
                        <strong>{{ r.year }}</strong>
                        @if (r.submittedAtUtc) { <span class="chip ok" i18n="@@profiles.submitted">abgegeben {{ r.submittedAtUtc | date: 'dd.MM.yyyy' }}</span> }
                        @else { <span class="chip" i18n="@@profiles.inProgress">in Arbeit</span> }
                        <span class="grow"></span><mat-icon>chevron_right</mat-icon>
                      </a>
                    </li>
                  }
                </ul>
              }
              @if (p.returns.length && adding() !== p.id) {
                @if (freeYears(p, d).length) {
                  <button matButton class="another" type="button" (click)="adding.set(p.id)" data-testid="another"><mat-icon>add</mat-icon> <ng-container i18n="@@profiles.another">Weiteres Jahr</ng-container></button>
                }
              } @else if (freeYears(p, d).length) {
                <div class="create">
                  <mat-form-field subscriptSizing="dynamic">
                    <mat-label i18n="@@profiles.year">Steuerjahr</mat-label>
                    <mat-select [ngModel]="yearFor(p, d)" (ngModelChange)="pickYear(p.id, $event)" data-testid="year">
                      @for (y of freeYears(p, d); track y) { <mat-option [value]="y">{{ y }}{{ y === d.years[0] ? ' (Vorschau)' : '' }}</mat-option> }
                    </mat-select>
                  </mat-form-field>
                  <button matButton="filled" type="button" (click)="create(p, yearFor(p, d))" [disabled]="busy()" data-testid="create" i18n="@@profiles.create">Steuererklärung starten</button>
                </div>
              }
            }
          </article>
        }
      </div>
    } @else if (!error()) {
      <mat-progress-bar mode="indeterminate" />
    }
  `,
  styles: `
    .head { display: flex; gap: 16px; align-items: flex-start; justify-content: space-between; flex-wrap: wrap; }
    .new { margin: 12px 0 16px; }
    @media (max-width: 600px) { .head { gap: 0; } .head .page-head { margin-bottom: 0; } }
    .empty { text-align: center; padding: 40px 24px; }
    .empty mat-icon { font-size: 48px; width: 48px; height: 48px; color: var(--mat-sys-primary); }
    .cards { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 340px), 1fr)); gap: 16px; align-items: start; }
    .card { background: var(--mat-sys-surface-container); border-radius: 16px; padding: 20px; display: grid; gap: 16px; }
    header { display: flex; align-items: center; gap: 12px; }
    h2 { font: var(--mat-sys-title-large); margin: 0; overflow-wrap: anywhere; }
    .avatar { display: grid; place-items: center; width: 44px; height: 44px; border-radius: 50%; background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); flex: none; }
    .grow { flex: 1; min-width: 0; }
    .small { font: var(--mat-sys-body-small); }
    dl { margin: 0; display: grid; gap: 6px; font: var(--mat-sys-body-medium); }
    dl div { display: flex; gap: 12px; justify-content: space-between; }
    dt { color: var(--mat-sys-on-surface-variant); }
    dd { margin: 0; text-align: right; overflow-wrap: anywhere; }
    .missing { display: flex; gap: 8px; align-items: flex-start; font: var(--mat-sys-body-medium); text-decoration: none; }
    .missing mat-icon { font-size: 20px; width: 20px; height: 20px; flex: none; }
    .note { margin: 0; }
    .banner { margin: 0; }
    .head + .banner { margin-bottom: 16px; }
    .returns { list-style: none; margin: 0; padding: 0; display: grid; gap: 8px; }
    .returns a { display: flex; align-items: center; gap: 12px; padding: 12px 12px 12px 16px; border-radius: 12px; background: var(--mat-sys-surface-container-high); color: inherit; text-decoration: none; }
    .returns a:hover { background: var(--mat-sys-surface-container-highest); }
    .another { justify-self: start; }
    .create { display: flex; gap: 12px; align-items: center; flex-wrap: wrap; }
    .create mat-form-field { width: 170px; }
  `,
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
