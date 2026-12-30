import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ProfileDetail } from '../../../../core/api/models';

/** Nur das Ende zeigen: zum Vergleichen genügt es, und auf einem geteilten Bildschirm steht nicht alles da. */
const tail = (value: string | null | undefined, shown: number): string | null => {
  const plain = value?.replace(/\s/g, '');
  return plain ? `•••• ${plain.slice(-shown)}` : null;
};
const join = (...parts: (string | null | undefined)[]): string => parts.filter((p) => !!p).join(' ');

/** „Stimmen deine Daten?“: Wohin der Bescheid geht und wohin das Geld, bevor jemand abgibt. */
@Component({
  selector: 'ks-identity-check',
  imports: [RouterLink, MatButtonModule, MatIconModule],
  templateUrl: './identity-check.html',
  styleUrl: './identity-check.scss',
})
export class IdentityCheck {
  readonly person = input.required<ProfileDetail>();

  protected readonly rows = computed(() => {
    const d = this.person().data;
    const address = d.street && d.houseNumber && d.postalCode && d.city;
    return [
      { label: 'Name', value: d.firstName && d.lastName ? join(d.firstName, d.lastName) : null },
      { label: 'Anschrift', value: address ? `${join(d.street, d.houseNumber)}, ${join(d.postalCode, d.city)}` : null },
      { label: 'Steuer-ID', value: tail(d.taxId, 3) },
      { label: 'Konto für die Erstattung', value: tail(d.iban, 4) },
    ];
  });
}
