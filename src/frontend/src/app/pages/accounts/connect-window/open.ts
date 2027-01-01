import { Injector } from '@angular/core';
import { MatDialogRef } from '@angular/material/dialog';
import { openSteps } from '../../../core/steps/open-steps';
import { ConnectData, ConnectWindow } from './connect-window';

/** Öffnet das Fenster „Konto verbinden“, wenn nicht schon eines offen ist. */
export const openConnect = (injector: Injector, data: ConnectData): MatDialogRef<ConnectWindow> | null => openSteps(injector, ConnectWindow, 'Konto verbinden', data);
