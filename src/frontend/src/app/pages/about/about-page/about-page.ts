import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { APP } from '../../../core/app-name';
import { SOURCES } from './sources';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

/** Was die App leistet, was nicht, und was Sache des Nutzers bleibt. Kein Vertrag, nur Klartext. */
@Component({
  selector: 'ks-about-page',
  imports: [PageInfo, MatIconModule, RouterLink],
  templateUrl: './about-page.html',
  styleUrl: './about-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AboutPage {
  protected readonly app = APP;
  protected readonly sources = SOURCES;
}
