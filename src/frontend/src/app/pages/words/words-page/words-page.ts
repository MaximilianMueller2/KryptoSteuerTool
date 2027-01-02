import { Component, ElementRef, afterRenderEffect, computed, inject, input, linkedSignal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { PageInfo } from '../../../core/navigation/page-info/page-info';
import { GLOSSARY } from '../../../core/words/glossary';

const plain = (s: string): string => s.toLocaleLowerCase('de').normalize('NFD').replace(/\p{M}/gu, '');

/** Fachwörter in einfachen Sätzen. `?wort=` springt zu einem davon, etwa aus der Suche. */
@Component({
  selector: 'ks-words-page',
  imports: [MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, PageInfo, RouterLink],
  templateUrl: './words-page.html',
  styleUrl: './words-page.scss',
})
export class WordsPage {
  readonly wort = input<string>();

  /** Ein neuer Sprung aus der Suche zeigt wieder alle, sonst bliebe sein Ziel verborgen. */
  protected readonly typed = linkedSignal({ source: () => this.wort(), computation: () => '' });
  protected readonly groups = computed(() => {
    const wanted = plain(this.typed().trim());
    return GLOSSARY.map((g) => ({ ...g, words: g.words.filter((x) => plain(`${x.term} ${x.also} ${x.text}`).includes(wanted)) })).filter((g) => g.words.length);
  });

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterRenderEffect(() => {
      const id = this.wort();
      if (id) host.querySelector(`[data-word="${CSS.escape(id)}"]`)?.scrollIntoView?.({ block: 'center' });
    });
  }
}
