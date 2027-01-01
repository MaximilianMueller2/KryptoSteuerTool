import { DOCUMENT, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { AiStore } from '../../../core/ai/ai-store';
import { Alert } from '../../../core/alert/alert';
import { errorMessage } from '../../../core/api/ks-api';
import { PrivacyApi, PrivacyView } from '../../../core/api/privacy-api';
import { FolderMemory } from '../../../core/inbox/folder-memory';
import { GROUPS, connectionsOf } from './privacy-view';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

const WORD = 'LÖSCHEN';

/** Auskunft, Mitnehmen, Widerruf und Löschung an einem Ort, dazu die Datenschutzhinweise. */
@Component({
  selector: 'ks-privacy-page',
  imports: [PageInfo, Alert, DecimalPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, RouterLink],
  templateUrl: './privacy-page.html', styleUrl: './privacy-page.scss',
})
export class PrivacyPage {
  protected readonly api = inject(PrivacyApi);
  private readonly folder = inject(FolderMemory);
  private readonly window = inject(DOCUMENT).defaultView!;

  protected readonly view = signal<PrivacyView | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly revoked = signal(false);
  protected readonly word = signal('');
  protected readonly expected = WORD;

  protected readonly groups = computed(() => {
    const stored = new Map(this.view()?.stored.map((s) => [s.group, s]));
    return GROUPS.map((g) => ({ ...g, count: stored.get(g.id)?.count ?? 0, encrypted: stored.get(g.id)?.encrypted ?? false })).filter((g) => g.count > 0);
  });
  protected readonly connections = computed(() => (this.view() ? connectionsOf(this.view()!) : []));
  protected readonly sure = computed(() => this.word().trim().toLocaleUpperCase('de') === WORD);

  private readonly keys = inject(AiStore);

  constructor() {
    this.run(this.api.get(), (v) => this.view.set(v));
  }

  protected revoke(): void {
    if (!this.window.confirm('Alle Zugänge löschen? Die App holt dann nichts mehr selbst ab. Deine Buchungen bleiben.')) return;
    this.run(this.api.revoke(), (v) => {
      this.view.set(v);
      this.revoked.set(true);
      this.keys.load();
    });
  }

  protected erase(): void {
    if (!this.sure()) return;
    this.run(this.api.erase(WORD), () => {
      this.window.localStorage.clear();
      // Neu laden, weil der Browser sonst noch den letzten Stand jeder Seite im Speicher hätte.
      this.folder.clear().catch(() => undefined).finally(() => this.window.location.assign('/'));
    });
  }

  private run<T>(request: Observable<T>, done: (value: T) => void): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: (v) => { this.busy.set(false); done(v); },
      error: (e: unknown) => { this.busy.set(false); this.error.set(errorMessage(e)); },
    });
  }
}
