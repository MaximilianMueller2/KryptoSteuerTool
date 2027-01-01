import { Component, computed, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { StepFrame } from '../../../../core/steps/step-frame/step-frame';
import { BatchImport } from '../../../../core/upload/batch-import/batch-import';
import { Provider } from '../../account-catalog';
import { FileGuide } from '../file-guide/file-guide';
import { Way } from '../way';

/** Datei beim Anbieter herunterladen und hier ablegen. */
@Component({
  selector: 'ks-file-way',
  imports: [BatchImport, FileGuide, MatButtonModule, StepFrame],
  templateUrl: './file-way.html',
  styleUrl: '../way.scss',
})
export class FileWay extends Way {
  readonly provider = input.required<Provider>();

  protected readonly uploading = signal(false);
  /** Mindestens eine Datei ist übernommen. */
  protected readonly taken = signal(false);
  protected readonly accounts = computed(() => [this.account()]);
  /** Aus der Vorlage geht nicht hervor, zu welchem Konto sie gehört; eigene Dateien der Anbieter ordnet die App selbst zu. */
  protected readonly into = computed(() => (this.provider().export.direct ? '' : this.account().id));

  protected previous(): void {
    if (this.uploading()) this.uploading.set(false);
    else this.back.emit();
  }

  protected arrived(): void {
    this.taken.set(true);
    this.connections.arrived();
    this.changed.emit();
  }
}
