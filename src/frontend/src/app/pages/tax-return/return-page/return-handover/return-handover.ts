import { Component, input, output } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { TaxReturnView } from '../../../../core/api/models';
import { ElsterLines } from '../elster-lines/elster-lines';

/** Abgabe: Frist, Werte für Mein ELSTER, Nachweise für Krypto und „abgegeben“ markieren. */
@Component({
  selector: 'ks-return-handover',
  imports: [DatePipe, RouterLink, MatButtonModule, MatIconModule, ElsterLines],
  templateUrl: './return-handover.html',
  styleUrl: './return-handover.scss',
})
export class ReturnHandover {
  readonly view = input.required<TaxReturnView>();
  readonly hasCrypto = input(false);
  readonly busy = input(false);
  readonly documents = output<void>();
  readonly submitted = output<boolean>();
  readonly removed = output<void>();
}
