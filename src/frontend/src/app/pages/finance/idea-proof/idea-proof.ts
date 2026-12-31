import { Component, computed, input } from '@angular/core';
import { Idea } from '../../../core/api/finance-api';
import { proofOf } from './proof-view';

/** Was hinter einem Vorschlag steckt: die Monate im Vergleich, die Läden und die Tage. */
@Component({ selector: 'ks-idea-proof', templateUrl: './idea-proof.html', styleUrl: './idea-proof.scss' })
export class IdeaProofPanel {
  readonly idea = input.required<Idea>();
  protected readonly proof = computed(() => proofOf(this.idea()));
}
