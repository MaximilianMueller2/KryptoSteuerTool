import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { MainAccount } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { PageInfo } from '../../../core/navigation/page-info/page-info';
import { ConnectionStore } from '../../../core/stores/connection-store';

/** Erster Schritt des Finanzplans: Ohne die Bankkonten kennt die App weder Einnahmen noch feste Kosten und kann nicht beraten. Danach nur noch ein Hinweis, wenn eine Verbindung hängt oder ein Konto fehlt. */
@Component({ selector: 'ks-bank-step', imports: [NgTemplateOutlet, PageInfo, MatButtonModule, MatFormFieldModule, MatIconModule, MatSelectModule, RouterLink], templateUrl: './bank-step.html', styleUrl: './bank-step.scss' })
export class BankStep {
  /** Alle Konten der App. */
  readonly accounts = input.required<AccountStats[]>();
  /** Es gibt schon Umsätze einer Bank. */
  readonly known = input.required<boolean>();
  /** Konto, von dem aus gespart wird. */
  readonly main = input<MainAccount | null>(null);
  /** `notice`: oben auf jeder Seite, nur erster Schritt und Störungen; `basis`: welche Konten zählen, einmal am Ende von „Dein Stand“. */
  readonly part = input<'notice' | 'basis'>('notice');
  readonly busy = input(false);
  /** `null`: Die App soll es selbst erkennen. */
  readonly mainChosen = output<string | null>();
  /** Material zeigt für `null` keine Auswahl. */
  protected readonly AUTO = 'auto';
  private readonly connections = inject(ConnectionStore);

  private readonly banks = computed(() => this.accounts().filter((a) => a.type === 'Bank').map((a) => ({ ...a, connection: this.connections.of(a.id) })));
  /** Ihre Umsätze sind da, die Verbindung aber nicht mehr: Neues kommt nicht nach. */
  protected readonly cut = computed(() => this.banks().filter((b) => !b.connection && this.main()?.banks.includes(b.id)));
  /** Angelegt, aber noch nie verbunden: Der nächste Schritt steht dort am Konto. */
  protected readonly unconnected = computed(() => this.banks().find((b) => !b.connection && !this.cut().includes(b)) ?? null);
  protected readonly choices = computed(() => this.banks().filter((b) => this.main()?.banks.includes(b.id)));
  protected readonly mainName = computed(() => this.banks().find((b) => b.id === this.main()?.accountId)?.name ?? '');
  /** Verbunden, der erste Abruf steht noch aus oder brachte nichts. */
  protected readonly waiting = computed(() => !this.known() && this.banks().some((b) => b.connection && !b.connection.error));
  protected readonly broken = computed(() => this.banks().filter((b) => b.connection?.error));
  protected readonly joined = (list: { name: string }[]): string => list.map((b) => b.name).join(' und ');
  /** Auch eine getrennte Bank zählt weiter mit, solange ihre Umsätze da sind. */
  protected readonly names = computed(() => this.banks().filter((b) => b.connection || this.main()?.banks.includes(b.id)).map((b) => b.name).join(', '));
}
