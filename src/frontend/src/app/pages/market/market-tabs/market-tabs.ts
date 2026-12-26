import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

/** Umschalter zwischen den Seiten des Markt-Bereichs. */
@Component({
  selector: 'ks-market-tabs',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './market-tabs.html',
  styleUrl: './market-tabs.scss',
})
export class MarketTabs {}
