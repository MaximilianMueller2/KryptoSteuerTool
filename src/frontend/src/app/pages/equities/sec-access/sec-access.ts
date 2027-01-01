import { Component, Injector, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AccessGuide } from '../../../core/access/access-guide';
import { showAccess } from '../../../core/access/show-access';
import { Alert } from '../../../core/alert/alert';
import { EquitiesApi, SecStatus } from '../../../core/api/equities-api';
import { errorMessage } from '../../../core/api/ks-api';

/** Einmalige Angabe der E-Mail-Adresse, ohne die die US-Börsenaufsicht keine Zahlen herausgibt. */
@Component({
  selector: 'ks-sec-access',
  imports: [Alert, MatButtonModule, MatIconModule],
  templateUrl: './sec-access.html',
  styleUrl: './sec-access.scss',
})
export class SecAccess {
  private readonly api = inject(EquitiesApi);
  private readonly injector = inject(Injector);

  readonly status = input.required<SecStatus>();
  /** Angabe gespeichert oder gelöscht: Seite neu laden. */
  readonly changed = output<void>();

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly guide: AccessGuide = {
    name: 'Zahlen der Firmen',
    enter: {
      heading: 'Welche E-Mail-Adresse darf die App nennen?',
      lead: 'Umsatz, Gewinn und Schulden stehen in den Pflichtmeldungen bei der SEC, der US-Börsenaufsicht. Sie verlangt von jedem Programm eine E-Mail-Adresse, damit sie sich bei zu vielen Anfragen melden kann.',
      label: 'E-Mail-Adresse', type: 'email',
      facts: ['Die Adresse geht bei jeder Abfrage an die SEC mit, sonst an niemanden. Auf deinem Rechner liegt sie verschlüsselt.', 'Du kannst auch eine Zweitadresse nehmen und sie jederzeit wieder löschen.'],
    },
    save: (contact) => this.api.saveContact(contact),
    done: { heading: 'Die Zahlen sind freigeschaltet', lead: 'Du findest sie im Aktien-Check bei jeder Firma, die an US-Börsen Pflichtmeldungen abgibt.' },
  };

  protected setUp(): void {
    void showAccess(this.injector, this.guide, () => this.changed.emit());
  }

  protected remove(): void {
    if (!confirm('E-Mail-Adresse löschen? Danach fragt die App bei der US-Börsenaufsicht nichts mehr ab.')) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.removeContact().subscribe({
      next: () => {
        this.busy.set(false);
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }
}
