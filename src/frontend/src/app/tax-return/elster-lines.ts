import { Component, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ElsterForm, ElsterLine } from '../api/models';

/** Zeilen je Anlage mit Kopierknopf und Haken; der Haken merkt nur in dieser Sitzung, was schon übertragen ist. */
@Component({
  selector: 'ks-elster-lines',
  imports: [MatButtonModule, MatIconModule],
  template: `
    @for (f of forms(); track f.name; let first = $first) {
      <details class="form" [open]="first" [attr.data-testid]="'form-' + f.name">
        <summary><span class="grow"><strong>{{ f.name }}</strong><span class="muted">{{ f.title }}</span></span>
          <span class="muted count">{{ doneIn(f) }} / {{ f.lines.length }}</span><mat-icon>expand_more</mat-icon></summary>
        @if (f.note) { <p class="muted note">{{ f.note }}</p> }
        <ul>
          @for (l of f.lines; track $index) {
            <li [class.done]="done().has(key(f, l))">
              <span class="no">{{ l.line ? 'Zeile ' + l.line : '' }}</span>
              <span class="label">{{ l.label }}@if (l.hint) { <span class="muted hint">{{ l.hint }}</span> }</span>
              <span class="value">{{ l.value }}</span>
              <button matIconButton type="button" (click)="copy(f, l)" [attr.aria-label]="l.label + ' kopieren'" [attr.data-testid]="'copy-' + l.line">
                <mat-icon>{{ done().has(key(f, l)) ? 'check' : 'content_copy' }}</mat-icon>
              </button>
            </li>
          }
        </ul>
      </details>
    }
  `,
  styles: `
    .form { background: var(--mat-sys-surface-container-high); border-radius: 12px; margin-bottom: 12px; }
    summary { display: flex; align-items: center; gap: 12px; padding: 14px 16px; cursor: pointer; list-style: none; }
    summary::-webkit-details-marker { display: none; }
    summary .grow { flex: 1; min-width: 0; display: grid; }
    summary mat-icon { transition: transform 0.15s; }
    details[open] summary mat-icon { transform: rotate(180deg); }
    .count { font-variant-numeric: tabular-nums; }
    .note { margin: 0; padding: 0 16px 8px; font: var(--mat-sys-body-small); }
    ul { list-style: none; margin: 0; padding: 0 8px 8px 16px; }
    li { display: grid; grid-template-columns: 68px 1fr auto 48px; gap: 12px; align-items: center; border-top: 1px solid var(--mat-sys-outline-variant); min-height: 52px; }
    .no { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-large); }
    .label { min-width: 0; padding: 6px 0; }
    .hint { display: block; font: var(--mat-sys-body-small); }
    .value { font-weight: 500; font-variant-numeric: tabular-nums; text-align: right; overflow-wrap: anywhere; }
    .done .label, .done .value { opacity: 0.6; }
    @media (max-width: 600px) {
      li { grid-template-columns: 1fr 48px; gap: 0 8px; padding: 8px 0; }
      .no { grid-column: 1; }
      .label { grid-column: 1; padding: 0; }
      .value { grid-column: 1; text-align: left; }
      li button { grid-column: 2; grid-row: 1 / span 3; }
    }
  `,
})
export class ElsterLines {
  readonly forms = input.required<ElsterForm[]>();
  protected readonly done = signal<ReadonlySet<string>>(new Set());

  protected key(f: ElsterForm, l: ElsterLine): string {
    return `${f.name}|${l.line}|${l.label}|${l.copy}`;
  }

  protected doneIn(f: ElsterForm): number {
    return f.lines.filter((l) => this.done().has(this.key(f, l))).length;
  }

  protected copy(f: ElsterForm, l: ElsterLine): void {
    void navigator.clipboard?.writeText(l.copy).then(() => this.done.update((d) => new Set(d).add(this.key(f, l))));
  }
}
