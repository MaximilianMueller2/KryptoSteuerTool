import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../../core/alert/alert';
import { EquitiesApi, SecStatus } from '../../../core/api/equities-api';
import { errorMessage } from '../../../core/api/ks-api';

/** Einmalige Angabe der E-Mail-Adresse, ohne die die US-Börsenaufsicht keine Zahlen herausgibt. */
@Component({
  selector: 'ks-sec-access',
  imports: [Alert, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './sec-access.html',
  styleUrl: './sec-access.scss',
})
export class SecAccess {
  private readonly api = inject(EquitiesApi);

  readonly status = input.required<SecStatus>();
  readonly open = input(false);
  /** Angabe gespeichert oder gelöscht: Seite neu laden. */
  readonly changed = output<void>();

  protected readonly contact = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected save(): void {
    this.run(this.api.saveContact(this.contact().trim()));
  }

  protected remove(): void {
    if (confirm('E-Mail-Adresse löschen? Danach fragt die App bei der US-Börsenaufsicht nichts mehr ab.')) this.run(this.api.removeContact());
  }

  private run(action: ReturnType<EquitiesApi['saveContact']>): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
      next: () => {
        this.contact.set('');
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
