import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { KsApi, UploadFile } from '../../api/ks-api';
import { Account, keepsBookings } from '../../api/models';
import { ConnectionStore } from '../../stores/connection-store';
import { BatchImport } from '../batch-import/batch-import';

/** Exporte hochladen, ohne die Seite zu verlassen. Danach laden alle Seiten ihre Zahlen neu. */
@Component({
  selector: 'ks-upload-dialog',
  imports: [BatchImport, MatButtonModule, MatDialogModule, MatIconModule, RouterLink],
  templateUrl: './upload-dialog.html',
  styleUrl: './upload-dialog.scss',
})
export class UploadDialog {
  private readonly connections = inject(ConnectionStore);
  protected readonly files = inject<UploadFile[]>(MAT_DIALOG_DATA);
  protected readonly accounts = signal<Account[]>([]);

  constructor() {
    inject(KsApi).listAccounts().subscribe({ next: (a) => this.accounts.set(a.filter(keepsBookings)), error: () => undefined });
  }

  protected changed(): void {
    this.connections.arrived();
  }
}
