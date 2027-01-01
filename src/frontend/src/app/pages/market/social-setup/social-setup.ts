import { Component, Injector, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { Observable } from 'rxjs';
import { AccessGuide } from '../../../core/access/access-guide';
import { showAccess } from '../../../core/access/show-access';
import { Alert } from '../../../core/alert/alert';
import { errorMessage } from '../../../core/api/ks-api';
import { SocialApi, SocialView } from '../../../core/api/social-api';
import { formatUsd } from '../../../core/charts/scales';
import { SocialAccounts } from '../social-accounts/social-accounts';

/** Amtliche Quellen, Kanäle auf Telegram; für X Schlüssel, Konten und Tagesgrenze. */
@Component({
  selector: 'ks-social-setup',
  imports: [Alert, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatSelectModule, SocialAccounts],
  templateUrl: './social-setup.html',
  styleUrl: './social-setup.scss',
})
export class SocialSetup {
  private readonly api = inject(SocialApi);
  private readonly injector = inject(Injector);

  readonly view = input.required<SocialView>();
  readonly changed = output<void>();

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly limits = computed(() => [20, 50, 100, 200].map((posts) => ({ posts, text: `${posts} am Tag, bis ${formatUsd(posts * this.view().postUsd * 30)} im Monat` })));
  protected readonly cost = computed(() => formatUsd(this.view().costUsd));

  private readonly guide: AccessGuide = {
    name: 'X verbinden',
    get: {
      heading: 'Zugang bei X kaufen',
      lead: 'X verkauft den Zugang zu Beiträgen einzeln, etwa einen halben Cent je Beitrag. Einen kostenlosen offiziellen Weg gibt es nicht.',
      todo: ['Öffne die Seite von X für Entwickler und melde dich mit deinem Konto an.', 'Lade ein kleines Guthaben auf und lege eine App an.', 'Kopiere den „Bearer Token“ der App. Im nächsten Schritt fügst du ihn ein.'],
      site: { url: 'https://developer.x.com/', label: 'Seite von X öffnen' },
      facts: ['Die App liest höchstens so viele Beiträge am Tag, wie du erlaubst.'],
    },
    enter: {
      heading: 'Bearer Token hier einfügen', lead: '', label: 'Bearer Token', type: 'password',
      facts: ['Er liegt nur verschlüsselt auf deinem Rechner und geht nur an X.', 'Für die Prüfung schlägt die App die Konten nach, die sie verfolgen soll; das kann einen Cent kosten.'],
    },
    save: (key) => this.api.saveKey(key),
    done: { heading: 'X ist verbunden', lead: 'Welche Konten die App liest und wie viele Beiträge am Tag, stellst du bei den Quellen ein.' },
  };

  protected setUp(): void {
    void showAccess(this.injector, this.guide, () => this.changed.emit());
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

  private run(action: Observable<unknown>): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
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
