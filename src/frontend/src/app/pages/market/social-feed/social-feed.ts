import { DatePipe } from '@angular/common';
import { Component, ElementRef, OnInit, afterNextRender, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute } from '@angular/router';
import { errorMessage } from '../../../core/api/ks-api';
import { SocialApi, SocialView } from '../../../core/api/social-api';
import { SocialSetup } from '../social-setup/social-setup';

/** So viele Beiträge stehen da, bevor jemand mehr sehen will. */
const FIRST = 5;

/** Ab so vielen Zeichen zeigt die Liste nur den Anfang; der Rest steht hinter dem Verweis. */
const LONG = 350;

/** Neueste Beiträge ausgewählter Kanäle auf Telegram und Konten auf X. */
@Component({
  selector: 'ks-social-feed',
  imports: [DatePipe, MatButtonModule, MatIconModule, SocialSetup],
  templateUrl: './social-feed.html',
  styleUrl: './social-feed.scss',
})
export class SocialFeed implements OnInit {
  private readonly api = inject(SocialApi);

  protected readonly view = signal<SocialView | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly setup = signal(false);
  protected readonly all = signal(false);
  protected readonly posts = computed(() => this.view()!.posts.slice(0, this.all() ? undefined : FIRST).map((p) => ({ ...p, text: p.text.replace(/\n\s*\n/g, '\n'), long: p.text.length > LONG })));

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    // „X verbinden“ auf der Prognose führt direkt hierher.
    if (inject(ActivatedRoute).snapshot.fragment === 'x') {
      this.setup.set(true);
      afterNextRender(() => host.scrollIntoView?.({ block: 'start' }));
    }
  }

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.api.refresh().subscribe({
      next: (v) => {
        this.view.set(v);
        this.error.set(null);
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
