import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Observable } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { errorMessage } from '../../../core/api/ks-api';
import { SocialApi, SocialView } from '../../../core/api/social-api';
import { formatUsd } from '../../../core/charts/scales';
import { SocialAccounts } from '../social-accounts/social-accounts';

/** Amtliche Quellen, Kanäle auf Telegram; für X Schlüssel, Konten und Tagesgrenze. */
@Component({
  selector: 'ks-social-setup',
  imports: [Alert, FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, SocialAccounts],
  templateUrl: './social-setup.html',
  styleUrl: './social-setup.scss',
})
export class SocialSetup {
  private readonly api = inject(SocialApi);

  readonly view = input.required<SocialView>();
  readonly changed = output<void>();

  protected readonly key = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly limits = computed(() => [20, 50, 100, 200].map((posts) => ({ posts, text: `${posts} am Tag, bis ${formatUsd(posts * this.view().postUsd * 30)} im Monat` })));
  protected readonly cost = computed(() => formatUsd(this.view().costUsd));

  protected saveKey(): void {
    this.run(this.api.saveKey(this.key().trim()), () => this.key.set(''));
  }

  protected removeKey(): void {
    if (confirm('Schlüssel für X entfernen? Bei X bleibt er gültig, bis du ihn dort löschst.')) this.run(this.api.removeKey());
  }

  protected toggle(handle: string, on: boolean): void {
    this.run(on ? this.api.addAccount('Feed', handle) : this.api.removeAccount('Feed', handle));
  }

  protected limit(posts: number): void {
    this.run(this.api.setDailyPosts(posts));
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
