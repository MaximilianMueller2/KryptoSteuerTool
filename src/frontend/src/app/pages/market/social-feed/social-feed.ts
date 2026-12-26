import { DatePipe } from '@angular/common';
import { Component, ElementRef, OnInit, afterNextRender, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute } from '@angular/router';
import { errorMessage } from '../../../core/api/ks-api';
import { SocialApi, SocialView } from '../../../core/api/social-api';
import { SocialSetup } from '../social-setup/social-setup';

/** So viele Beiträge stehen da, bevor jemand mehr sehen will. */
const FIRST = 8;

/** Neueste Beiträge ausgewählter Konten auf X. */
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
  protected readonly posts = computed(() => (this.all() ? this.view()!.posts : this.view()!.posts.slice(0, FIRST)));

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
