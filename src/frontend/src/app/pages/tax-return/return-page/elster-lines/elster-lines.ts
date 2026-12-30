import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ElsterForm, ElsterLine } from '../../../../core/api/models';

export interface Transfer {
  form: string;
  done: boolean;
}

/** Ein Formular nach dem anderen: Zeilen mit Kopierknopf, danach das ganze Formular abhaken. Der Haken wird gespeichert, der einzelner Zeilen gilt nur in dieser Sitzung. */
@Component({
  selector: 'ks-elster-lines',
  imports: [MatButtonModule, MatIconModule],
  templateUrl: './elster-lines.html',
  styleUrl: './elster-lines.scss',
})
export class ElsterLines {
  readonly forms = input.required<ElsterForm[]>();
  readonly transferred = output<Transfer>();

  /** Offen steht nur das nächste Formular. */
  protected readonly next = computed(() => this.forms().find((f) => !f.done)?.name ?? null);
  protected readonly finished = computed(() => this.forms().filter((f) => f.done).length);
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
