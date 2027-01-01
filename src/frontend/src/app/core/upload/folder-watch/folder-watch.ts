import { Component, inject } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Alert } from '../../alert/alert';
import { ExportFolder } from '../../inbox/export-folder';

/** Ordner, aus dem die App neue Exporte von selbst einliest. */
@Component({
  selector: 'ks-folder-watch',
  imports: [Alert, DatePipe, DecimalPipe, MatButtonModule, MatIconModule, RouterLink],
  templateUrl: './folder-watch.html',
  styleUrl: './folder-watch.scss',
})
export class FolderWatch {
  protected readonly folder = inject(ExportFolder);
}
