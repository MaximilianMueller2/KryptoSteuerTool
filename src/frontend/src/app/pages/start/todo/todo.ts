import { Component, computed, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { TodoItem } from './todo-items';

/** So viele stehen offen da, Dringendes zuerst; den Rest zeigt ein Knopf. */
const MAX_ROWS = 5;

/** „Zu erledigen“: alles Offene gebündelt, jeder Punkt nennt seinen Grund und führt direkt an seine Stelle. */
@Component({ selector: 'ks-todo', imports: [MatButtonModule, MatIconModule, RouterLink], templateUrl: './todo.html', styleUrl: './todo.scss' })
export class Todo {
  readonly items = input.required<TodoItem[]>();
  protected readonly all = signal(false);
  protected readonly shown = computed(() => (this.all() || this.items().length === MAX_ROWS + 1 ? this.items() : this.items().slice(0, MAX_ROWS)));
}
