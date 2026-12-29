import { Component, computed, input } from '@angular/core';

/** Logo eines Anbieters aus der App selbst (kein Abruf bei Dritten); ohne Logo stehen die Anfangsbuchstaben auf einer festen Farbe. */
@Component({
  selector: 'ks-provider-logo',
  templateUrl: './provider-logo.html',
  styleUrl: './provider-logo.scss',
  host: { '[class]': 'size()' },
})
export class ProviderLogo {
  readonly name = input.required<string>();
  /** Dateiname in `public/logos` ohne Endung. */
  readonly logo = input<string>();
  readonly size = input<'small' | 'large'>('small');

  protected readonly initials = computed(() => {
    const words = this.name().trim().split(/[\s.\-+]+/).filter((w) => !!w);
    return (words.length > 1 ? words[0][0] + words[1][0] : (words[0] ?? '?').slice(0, 2)).toUpperCase();
  });

  /** Dieselbe Farbe bei jedem Aufruf, damit man den Anbieter wiedererkennt. */
  protected readonly background = computed(() => {
    let hue = 0;
    for (const c of this.name()) hue = (hue * 31 + c.charCodeAt(0)) % 360;
    return `hsl(${hue} 45% 31%)`;
  });
}
