import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Observable } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { errorMessage } from '../../../core/api/ks-api';
import { SocialAccount, SocialApi, SocialPlatform } from '../../../core/api/social-api';

const PLATFORMS = {
  X: { site: 'https://x.com/', label: 'Name oder Adresse des Profils', hint: '@name' },
  Telegram: { site: 'https://t.me/s/', label: 'Name oder Adresse des Kanals', hint: 't.me/name' },
} as const;

/** Gelesene Konten einer Plattform: ansehen, hinzufügen, entfernen. */
@Component({
  selector: 'ks-social-accounts',
  imports: [Alert, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './social-accounts.html',
  styleUrl: './social-accounts.scss',
})
export class SocialAccounts {
  private readonly api = inject(SocialApi);

  readonly platform = input.required<Exclude<SocialPlatform, 'Feed'>>();
  readonly all = input.required<SocialAccount[]>();
  readonly changed = output<void>();

  protected readonly accounts = computed(() => this.all().filter((a) => a.platform === this.platform()));
  protected readonly texts = computed(() => PLATFORMS[this.platform()]);
  protected readonly handle = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected add(): void {
    this.run(this.api.addAccount(this.platform(), this.handle().trim()), () => this.handle.set(''));
  }

  protected remove(handle: string): void {
    this.run(this.api.removeAccount(this.platform(), handle));
  }

  private run(action: Observable<unknown>, done?: () => void): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
      next: () => {
        done?.();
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
