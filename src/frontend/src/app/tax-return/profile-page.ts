import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { forkJoin } from 'rxjs';
import { KsApi, errorMessage } from '../api/ks-api';
import { Account, ProfileData, TaxProfileKind } from '../api/models';
import { MARITAL, RELIGIONS, STATES } from './catalog';

interface Field {
  key: keyof ProfileData;
  label: string;
  hint?: string;
  type?: 'date' | 'select';
  options?: [string, string][];
  autocomplete?: string;
}

const PERSON: { title: string; fields: Field[] }[] = [
  {
    title: 'Zu dir',
    fields: [
      { key: 'firstName', label: 'Vorname', autocomplete: 'given-name' },
      { key: 'lastName', label: 'Nachname', autocomplete: 'family-name' },
      { key: 'birthDate', label: 'Geburtsdatum', type: 'date' },
      { key: 'maritalStatus', label: 'Familienstand', type: 'select', options: MARITAL },
      { key: 'religion', label: 'Religion', type: 'select', options: RELIGIONS },
      { key: 'occupation', label: 'Beruf (optional)' },
    ],
  },
  {
    title: 'Steuer',
    fields: [
      { key: 'taxId', label: 'Steuer-ID', hint: '11 Ziffern, steht auf der Lohnsteuerbescheinigung' },
      { key: 'taxNumber', label: 'Steuernummer (optional)', hint: 'Steht auf dem letzten Steuerbescheid; beim ersten Mal leer lassen' },
      { key: 'taxOffice', label: 'Finanzamt (optional)' },
      { key: 'iban', label: 'IBAN', hint: 'Hierhin geht die Erstattung' },
    ],
  },
  {
    title: 'Anschrift',
    fields: [
      { key: 'street', label: 'Straße', autocomplete: 'address-line1' },
      { key: 'houseNumber', label: 'Hausnummer' },
      { key: 'postalCode', label: 'Postleitzahl', autocomplete: 'postal-code' },
      { key: 'city', label: 'Ort', autocomplete: 'address-level2' },
      { key: 'state', label: 'Bundesland', type: 'select', options: STATES },
    ],
  },
];

const COMPANY: { title: string; fields: Field[] }[] = [
  {
    title: 'Unternehmen',
    fields: [
      { key: 'companyName', label: 'Firmenname' },
      { key: 'legalForm', label: 'Rechtsform', type: 'select', options: ['Einzelunternehmen', 'GbR', 'UG', 'GmbH', 'Andere'].map((v) => [v, v]) },
      { key: 'taxNumber', label: 'Steuernummer' },
      { key: 'taxOffice', label: 'Finanzamt' },
      { key: 'vatId', label: 'USt-IdNr. (optional)' },
      { key: 'businessId', label: 'Wirtschafts-IdNr. (optional)' },
    ],
  },
  { title: 'Anschrift', fields: PERSON[2].fields },
];

/** Steuerprofil anlegen oder bearbeiten: Stammdaten einmal eintragen, dann gelten sie für jedes Jahr. */
@Component({
  selector: 'ks-profile-page',
  imports: [FormsModule, RouterLink, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
  template: `
    <div class="page-head">
      <a matButton routerLink="/steuererklaerung" class="back"><mat-icon>arrow_back</mat-icon> <ng-container i18n="@@profile.back">Steuererklärung</ng-container></a>
      @if (id) { <h1 i18n="@@profile.edit">Profil bearbeiten</h1> } @else { <h1 i18n="@@profile.new">Neues Profil</h1> }
      <p i18n="@@profile.lead">Einmal ausfüllen, dann übernimmt die App alles in jede Steuererklärung. Die Angaben bleiben auf deinem Rechner und liegen verschlüsselt in der Datenbank.</p>
    </div>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    <form (ngSubmit)="save()" data-testid="profile-form">
      @if (!id) {
        <mat-button-toggle-group class="kind" [value]="kind()" (change)="kind.set($event.value)" aria-label="Art des Profils" i18n-aria-label="@@profile.kind">
          <mat-button-toggle value="Person" data-testid="kind-person"><mat-icon>person</mat-icon> <ng-container i18n="@@profile.person">Privatperson</ng-container></mat-button-toggle>
          <mat-button-toggle value="Company" data-testid="kind-company"><mat-icon>domain</mat-icon> <ng-container i18n="@@profile.company">Unternehmen</ng-container></mat-button-toggle>
        </mat-button-toggle-group>
      }
      @if (kind() === 'Company') {
        <div class="banner info" data-testid="company-hint"><mat-icon>info</mat-icon>
          <span class="grow" i18n="@@profile.companyHint">Die App verwaltet hier Steuernummern und Konten. Eine Steuererklärung für Unternehmen erstellt sie nicht. Bist du Einzelunternehmer und handelst privat, lege dich als Privatperson an.</span>
        </div>
      }

      @for (s of sections(); track s.title) {
        <section class="panel">
          <h2>{{ s.title }}</h2>
          <div class="grid">
            @for (f of s.fields; track f.key) {
              <mat-form-field subscriptSizing="dynamic">
                <mat-label>{{ f.label }}</mat-label>
                @if (f.type === 'select') {
                  <mat-select [name]="f.key" [ngModel]="values()[f.key]" (ngModelChange)="set(f.key, $event)" [attr.data-testid]="'f-' + f.key">
                    @for (o of f.options; track o[0]) { <mat-option [value]="o[0]">{{ o[1] }}</mat-option> }
                  </mat-select>
                } @else {
                  <input matInput [type]="f.type ?? 'text'" [name]="f.key" [attr.autocomplete]="f.autocomplete ?? 'off'" [ngModel]="values()[f.key]"
                    (ngModelChange)="set(f.key, $event)" [attr.data-testid]="'f-' + f.key" />
                }
                @if (f.hint) { <mat-hint>{{ f.hint }}</mat-hint> }
              </mat-form-field>
            }
          </div>
        </section>
      }

      @if (accounts().length) {
        <section class="panel">
          <h2 i18n="@@profile.accounts">Welche Konten gehören dazu?</h2>
          <p class="sub" i18n="@@profile.accountsSub">Nur diese Börsen, Broker und Wallets zählen in der Steuererklärung. Ein Konto gehört immer zu einem Profil.</p>
          @for (a of accounts(); track a.id) {
            <mat-checkbox [name]="'account-' + a.id" [ngModel]="selected().has(a.id)" (ngModelChange)="toggle(a.id, $event)" [attr.data-testid]="'account-' + a.id">
              {{ a.name }} @if (takenBy()[a.id]; as other) { <span class="muted">({{ other }})</span> }
            </mat-checkbox>
          }
        </section>
      }

      <div class="actions">
        <button matButton="filled" type="submit" [disabled]="busy()" data-testid="save" i18n="@@profile.save">Speichern</button>
        <a matButton routerLink="/steuererklaerung" i18n="@@profile.cancel">Abbrechen</a>
        <span class="grow"></span>
        @if (id) { <button matButton type="button" class="danger" (click)="remove()" data-testid="delete"><mat-icon>delete</mat-icon> <ng-container i18n="@@profile.delete">Profil löschen</ng-container></button> }
      </div>
    </form>
  `,
  styles: `
    .back { margin-left: -12px; }
    .kind { margin-bottom: 16px; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 260px), 1fr)); gap: 16px; margin-top: 16px; align-items: start; }
    mat-button-toggle mat-icon { margin-right: 4px; vertical-align: middle; }
    .panel mat-checkbox { display: block; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
    .grow { flex: 1; }
  `,
})
export class ProfilePage {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);

  protected readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id');
  protected readonly kind = signal<TaxProfileKind>('Person');
  protected readonly values = signal<ProfileData>({});
  protected readonly accounts = signal<Account[]>([]);
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  /** Konten, die gerade zu einem anderen Profil gehören. */
  protected readonly takenBy = signal<Record<string, string>>({});
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly sections = computed(() => (this.kind() === 'Company' ? COMPANY : PERSON));

  constructor() {
    const fail = (e: unknown) => this.error.set(errorMessage(e));
    forkJoin([this.api.listAccounts(), this.api.taxProfiles()]).subscribe({
      next: ([accounts, overview]) => {
        this.accounts.set(accounts);
        const others = overview.profiles.filter((p) => p.id !== this.id);
        this.takenBy.set(Object.fromEntries(others.flatMap((p) => p.accounts.map((a) => [a.id, p.displayName]))));
        // Beim ersten Profil sind alle Konten vorausgewählt.
        if (!this.id && others.length === 0) this.selected.set(new Set(accounts.map((a) => a.id)));
      },
      error: fail,
    });
    if (this.id) {
      this.api.taxProfile(this.id).subscribe({
        next: (p) => {
          this.kind.set(p.kind);
          this.values.set(p.data);
          this.selected.set(new Set(p.accountIds));
        },
        error: fail,
      });
    }
  }

  protected set(key: keyof ProfileData, value: string | null): void {
    this.values.update((v) => ({ ...v, [key]: value || null }));
  }

  protected toggle(id: string, on: boolean): void {
    this.selected.update((s) => {
      const next = new Set(s);
      if (on) next.add(id);
      else next.delete(id);
      return next;
    });
  }

  protected save(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.saveTaxProfile(this.id, { kind: this.kind(), data: this.values(), accountIds: [...this.selected()] }).subscribe({
      next: () => void this.router.navigate(['/steuererklaerung']),
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
        window.scrollTo?.({ top: 0, behavior: 'smooth' });
      },
    });
  }

  protected remove(): void {
    if (!this.id || !confirm('Profil mit allen Steuererklärungen darin löschen? Deine Konten und Buchungen bleiben erhalten.')) return;
    this.api.deleteTaxProfile(this.id).subscribe({ next: () => void this.router.navigate(['/steuererklaerung']), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
