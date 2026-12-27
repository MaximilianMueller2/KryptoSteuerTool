import { Component, inject } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ExportFolder } from '../../../../core/inbox/export-folder';

/** Ordner, aus dem die App neue Exporte von selbst einliest. */
@Component({
  selector: 'ks-folder-watch',
  imports: [DatePipe, DecimalPipe, MatButtonModule, MatIconModule],
  templateUrl: './folder-watch.html',
  styleUrl: './folder-watch.scss',
})
export class FolderWatch {
  protected readonly folder = inject(ExportFolder);
}
