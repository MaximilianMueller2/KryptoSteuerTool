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
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { Account, ProfileCard, ProfileData, TaxProfileKind, keepsBookings } from '../../../core/api/models';
import { ProfileFieldBox } from '../profile-field/profile-field';
import { PERSON, ProfileField } from '../profile-fields';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

const COMPANY: { title: string; fields: ProfileField[] }[] = [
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

/** Was die zweite Person eines Paares meist gleich hat. Der Nachname wird nicht vermutet. */
const SHARED: (keyof ProfileData)[] = ['marriedSince', 'taxOffice', 'iban', 'street', 'houseNumber', 'postalCode', 'city', 'state'];

/** Steuerprofil anlegen oder bearbeiten: Stammdaten einmal eintragen, dann gelten sie für jedes Jahr. */
@Component({
  selector: 'ks-profile-page',
  imports: [PageInfo, Alert, ProfileFieldBox, FormsModule, RouterLink, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
  templateUrl: './profile-page.html',
  styleUrl: './profile-page.scss',
})
export class ProfilePage {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);

  private readonly route = inject(ActivatedRoute).snapshot;
  protected readonly id = this.route.paramMap.get('id');
  /** `?mit=`: Dieses neue Profil ist für die zweite Person eines Paares. */
  private readonly partnerOf = this.route.queryParamMap?.get('mit') ?? null;
  protected readonly kind = signal<TaxProfileKind>('Person');
  protected readonly values = signal<ProfileData>({});
  protected readonly accounts = signal<Account[]>([]);
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  /** Konten, die gerade zu einem anderen Profil gehören. */
  protected readonly takenBy = signal<Record<string, string>>({});
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly sections = computed(() => (this.kind() === 'Company' ? COMPANY : PERSON));
  private readonly profiles = signal<ProfileCard[]>([]);
  protected readonly married = computed(() => this.kind() === 'Person' && this.values().maritalStatus === 'married');
  protected readonly partners = computed(() => this.profiles().filter((p) => p.kind === 'Person' && p.id !== this.id && p.readable));

  constructor() {
    const fail = (e: unknown) => this.error.set(errorMessage(e));
    forkJoin([this.api.listAccounts(), this.api.taxProfiles()]).subscribe({
      next: ([all, overview]) => {
        const accounts = all.filter(keepsBookings);
        this.accounts.set(accounts);
        this.profiles.set(overview.profiles);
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
    } else if (this.partnerOf) {
      const partnerId = this.partnerOf;
      this.api.taxProfile(partnerId).subscribe({
        next: (p) => this.values.update((v) => ({
          ...Object.fromEntries(SHARED.filter((k) => p.data[k]).map((k) => [k, p.data[k]])), maritalStatus: 'married', partnerId, ...v,
        })),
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
      },
    });
  }

  protected remove(): void {
    if (!this.id || !confirm('Profil mit allen Steuererklärungen und Lohnbelegen darin löschen? Deine Konten und Buchungen bleiben erhalten.')) return;
    this.api.deleteTaxProfile(this.id).subscribe({ next: () => void this.router.navigate(['/steuererklaerung']), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
