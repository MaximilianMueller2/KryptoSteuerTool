import { Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { TodoItem } from './todo-items';

/** Zeile „Zu erledigen“: alles Offene gebündelt, jeder Punkt führt direkt an seine Stelle. */
@Component({ selector: 'ks-todo', imports: [MatIconModule, RouterLink], templateUrl: './todo.html', styleUrl: './todo.scss' })
export class Todo {
  readonly items = input.required<TodoItem[]>();
}
