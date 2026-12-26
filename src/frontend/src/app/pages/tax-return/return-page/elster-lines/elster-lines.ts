import { Component, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ElsterForm, ElsterLine } from '../../../../core/api/models';

/** Zeilen je Anlage mit Kopierknopf und Haken; der Haken merkt nur in dieser Sitzung, was schon übertragen ist. */
@Component({
  selector: 'ks-elster-lines',
  imports: [MatButtonModule, MatIconModule],
  templateUrl: './elster-lines.html',
  styleUrl: './elster-lines.scss',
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
