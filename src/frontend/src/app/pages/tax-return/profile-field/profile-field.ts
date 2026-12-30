import { Component, computed, input, output } from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { ProfileField } from '../profile-fields';

/** Ein Feld der Stammdaten: Text, Datum oder Auswahl. */
@Component({
  selector: 'ks-profile-field',
  imports: [MatFormFieldModule, MatInputModule, MatSelectModule],
  templateUrl: './profile-field.html',
  styleUrl: './profile-field.scss',
})
export class ProfileFieldBox {
  readonly field = input.required<ProfileField>();
  readonly value = input<unknown>(null);
  readonly changed = output<string | null>();

  protected readonly shown = computed(() => (this.value() ?? '') as string);
}
