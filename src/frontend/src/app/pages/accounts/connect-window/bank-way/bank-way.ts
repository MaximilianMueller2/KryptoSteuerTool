import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { errorMessage } from '../../../../core/api/ks-api';
import { BankStatus } from '../../../../core/api/models';
import { ValuePick } from '../../../../core/navigation/value-pick/value-pick';
import { StepFrame } from '../../../../core/steps/step-frame/step-frame';
import { SyncRuns } from '../sync-runs/sync-runs';
import { Way } from '../way';
import { Leave } from './leave';

/** Adresse, auf die der Browser nach der Anmeldung springt. Im Betrieb mit Docker führt sie in die App zurück, sonst wird sie eingefügt. */
export const RETURN_URL = 'https://localhost/zurueck';
/** Übersicht der eigenen Anwendungen bei Enable Banking; dort steht „Link accounts“. */
export const LINK_URL = 'https://enablebanking.com/cp/applications';
/** So lange vor Ablauf erinnert die App ans Erneuern. */
const REMIND_DAYS = 14;

interface Key { applicationId: string; privateKey: string }
type Step = 'service' | 'app' | 'link' | 'key' | 'login';

/**
 * Bankkonto oder Trade Republic verbinden: Anmeldung auf der Seite der Bank statt API-Key, vermittelt von Enable Banking. Beim ersten Konto
 * kommt die einmalige Einrichtung dort dazu. Ohne eigenen Vertrag gibt der Dienst nur Konten heraus, die dort einmal freigegeben sind;
 * eine Schnittstelle dafür gibt es nicht, und die Anmeldung aus der App heraus ersetzt die Freigabe nicht.
 */
@Component({
  selector: 'ks-bank-way',
  imports: [DatePipe, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, StepFrame, SyncRuns, ValuePick],
  templateUrl: './bank-way.html',
  styleUrl: '../way.scss',
})
export class BankWay extends Way {
  private readonly site = inject(Leave);

  protected readonly returnUrl = RETURN_URL;
  protected readonly linkUrl = LINK_URL;
  protected readonly status = signal<BankStatus | null>(null);
  protected readonly copied = signal(false);
  protected readonly fresh = signal(false);
  /** Anmeldeseite der Bank, nur wenn der Browser danach nicht von selbst zurückfindet. */
  protected readonly loginUrl = signal<string | null>(null);
  protected readonly address = signal('');
  /** Banken zur Auswahl, wenn der Name nicht eindeutig ist („Sparkasse“). */
  protected readonly banks = signal<string[]>([]);
  protected readonly choices = computed(() => this.banks().map((name) => ({ id: name, name })));
  /** Gewählte Schlüsseldatei; sie bleibt bis zur Wahl der Bank nur hier im Speicher. */
  private key?: Key;
  /** Ob der Schlüssel schon vor dem ersten Schritt da war; die Zahl der Schritte ändert sich unterwegs nicht. */
  private readonly knownBefore = signal(true);
  private readonly at = signal<Step | null>(null);

  /** Beim Broker fehlt das Depot; bei einer Bank ist das Guthaben schon alles. */
  protected readonly broker = computed(() => this.account().type !== 'Bank');
  protected readonly bank = computed(() => this.status()?.bank ?? (this.name() === 'Andere Bank' ? 'deiner Bank' : this.name()));

  private readonly order = computed<Step[]>(() => (this.knownBefore() ? ['link', 'login'] : ['service', 'app', 'link', 'key', 'login']));
  private readonly current = computed<Step>(() => {
    const at = this.at();
    return at && this.order().includes(at) ? at : this.order()[0];
  });
  protected readonly view = computed(() => {
    const s = this.status();
    if (this.banks().length) return 'choose';
    // Auch nach einem Neuladen der Seite geht es dort weiter, wo man aufgehört hat.
    if (this.loginUrl() || s?.waiting) return 'login';
    return s?.configured ? 'connected' : this.current();
  });
  protected readonly confirming = computed(() => !!this.loginUrl() || !!this.status()?.waiting);
  protected readonly steps = computed(() => (this.view() === 'connected' ? 0 : this.before() + this.order().length));
  protected readonly step = computed(() => this.before() + 1 + Math.max(0, this.order().indexOf(this.view() === 'choose' ? 'login' : (this.view() as Step))));
  protected readonly canBack = computed(() => this.view() !== 'login' || !this.confirming() ? this.order().indexOf(this.view() as Step) > 0 || this.backable() : false);

  protected readonly heading = computed(() => {
    switch (this.view()) {
      case 'service': return 'Beim Bankdienst anmelden';
      case 'app': return 'Dort eine Anwendung anlegen';
      case 'link': return `${this.bank()} freigeben`;
      case 'key': return 'Schlüsseldatei auswählen';
      case 'choose': return 'Bei welcher Bank genau ist dein Konto?';
      case 'login': return `Bei ${this.bank()} anmelden`;
      default: return this.fresh() ? `${this.bank()} ist verbunden` : `Verbindung zu ${this.bank()}`;
    }
  });
  protected readonly lead = computed(() => {
    switch (this.view()) {
      case 'service': return 'Banken geben Umsätze nur über zugelassene Dienste heraus. Enable Banking ist einer davon und für eigene Konten ohne Vertrag nutzbar. Das richtest du nur einmal ein, jede weitere Bank geht danach in zwei Schritten.';
      case 'link': return 'Damit erlaubst du dem Dienst, dein eigenes Konto zu lesen. Das ist bei jeder Bank einmal nötig.';
      case 'key': return 'Sie liegt in deinen Downloads, endet auf „.pem“ und hat einen langen Namen aus Ziffern und Buchstaben.';
      default: return '';
    }
  });

  /** Nach Ablauf der Freigabe fragt die App nicht mehr, dann wäre jede Uhrzeit falsch. */
  protected readonly expired = computed(() => {
    const until = this.status()?.validUntil;
    return !!until && new Date(until).getTime() <= Date.now();
  });
  protected readonly endsSoon = computed(() => {
    const until = this.status()?.validUntil;
    return !!until && new Date(until).getTime() - Date.now() < REMIND_DAYS * 86_400_000;
  });

  constructor() {
    super();
    effect(() => {
      this.account();
      this.connections.finished();
      untracked(() => this.load());
    });
  }

  private load(): void {
    const first = !this.status();
    this.api.bankStatus(this.account().id).subscribe({
      next: (s) => {
        this.status.set(s);
        if (first) this.knownBefore.set(!!s.keyKnown || !!s.unlinked || s.waiting || s.configured);
        if (s.unlinked) this.at.set('link');
      },
      error: (e: unknown) => this.failed.emit(errorMessage(e)),
    });
  }

  protected copy(): void {
    void navigator.clipboard?.writeText(this.returnUrl).then(() => this.copied.set(true));
  }

  protected next(): void {
    this.at.set(this.order()[this.order().indexOf(this.current()) + 1] ?? 'login');
  }

  protected previous(): void {
    const index = this.order().indexOf(this.current());
    if (this.banks().length) this.banks.set([]);
    else if (index > 0) this.at.set(this.order()[index - 1]);
    else this.back.emit();
  }

  /** Die Kennung der Anwendung ist der Dateiname; so muss niemand etwas abtippen. */
  protected async pick(event: Event): Promise<void> {
    const picker = event.target as HTMLInputElement;
    const file = picker.files?.[0];
    if (!file) return;
    const privateKey = await file.text();
    picker.value = '';
    const applicationId = /[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}/i.exec(file.name)?.[0];
    if (!applicationId) {
      this.failed.emit('Diese Datei passt nicht. Gesucht ist die Datei aus deinen Downloads, die mit „.pem“ endet und einen langen Namen aus Ziffern und Buchstaben hat.');
      return;
    }
    this.failed.emit(null);
    this.key = { applicationId, privateKey };
    this.at.set('login');
  }

  /** Steht die Bank nach einem früheren Versuch schon fest, käme ohne ihren Namen bei „Sparkasse“ wieder die Auswahl. */
  protected start(bank = this.status()?.bank ?? undefined): void {
    this.run(this.api.startBank(this.account().id, this.key, bank), (r) => {
      this.banks.set(r.banks ?? []);
      this.loginUrl.set(r.returns ? null : r.url);
      if (!r.url) return;
      if (r.returns) {
        this.site.to(r.url);
        return;
      }
      this.key = undefined;
      // Eine Adresse von einem früheren Versuch passt nicht zur neuen Anmeldung.
      this.address.set('');
    });
  }

  protected confirm(): void {
    this.run(this.api.confirmBank(this.account().id, this.address().trim()), (s) => {
      this.status.set(s);
      this.fresh.set(true);
      this.loginUrl.set(null);
      this.address.set('');
      // Der erste Abruf folgt gleich; danach fragt nur noch die App selbst, alle acht Stunden.
      if (s.nextFetchAtUtc) this.refresh();
      else this.run(this.api.syncAccount(this.account().id, 'bank'), () => this.refresh());
    }, () => {
      // Jede Anmeldung gilt nur einmal. Der alte Link führte immer wieder zum selben Fehler, deshalb steht dort jetzt „Neu anmelden“.
      // Fehlte nur die Freigabe, nennt der Stand jetzt genau diesen Schritt.
      this.loginUrl.set(null);
      this.load();
    });
  }

  /** Bricht nur die offene Anmeldung ab; eine bestehende Verbindung bleibt. */
  protected cancel(): void {
    this.run(this.api.cancelBank(this.account().id), () => {
      this.loginUrl.set(null);
      this.load();
    });
  }

  protected remove(): void {
    if (!confirm(`Verbindung zu ${this.bank()} trennen? ${this.broker() ? 'Deine Buchungen bleiben' : 'Deine bisherigen Umsätze bleiben'} erhalten.`)) return;
    this.run(this.api.deleteCredentials(this.account().id, 'bank'), () => {
      this.loginUrl.set(null);
      this.fresh.set(false);
      this.refresh();
    });
  }

  private refresh(): void {
    this.load();
    this.reload();
  }
}
