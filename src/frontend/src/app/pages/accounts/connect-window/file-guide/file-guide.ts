import { Component, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Provider } from '../../account-catalog';

/** So kommt man beim Anbieter an die Datei mit den Buchungen, und was die App damit kann. Steht im Fenster zum Verbinden und in der Hilfe. */
@Component({
  selector: 'ks-file-guide',
  imports: [MatButtonModule, MatIconModule],
  templateUrl: './file-guide.html',
  styleUrl: './file-guide.scss',
})
export class FileGuide {
  readonly provider = input.required<Provider>();
  /** Name für die Texte, falls der Anbieter unbekannt ist. */
  readonly name = input.required<string>();
  /** Beispielzeilen der Vorlage; nur zur Ansicht, damit niemand sie versehentlich hochlädt. */
  protected readonly examples = [
    { what: 'Kauf: 0,05 BTC für 2.500 €, Gebühr 2,50 €', line: ',2026-01-11T10:00:00+01:00,buy,BTC,0.05,EUR,2500,EUR,2.5,' },
    { what: 'Verkauf: 0,05 BTC für 3.000 €', line: ',2026-03-02T18:30:00+01:00,sell,EUR,3000,BTC,0.05,,,' },
    { what: 'Tausch: 0,02 BTC gegen 1,5 ETH', line: ',2026-02-01T09:00:00+01:00,trade,ETH,1.5,BTC,0.02,,,' },
    { what: 'Auszahlung: 0,01 BTC an eine Wallet', line: ',2026-04-05T12:00:00+02:00,transfer_out,BTC,0.01,,,,,' },
    { what: 'Staking-Ertrag: 0,001 ETH', line: ',2026-02-15T12:00:00+01:00,staking,ETH,0.001,,,,,' },
    { what: 'Hard Fork: 0,5 XYZ erhalten', line: ',2026-05-10T12:00:00+02:00,airdrop,XYZ,0.5,,,,,Hard Fork' },
  ];
}
