import { Injectable } from '@angular/core';

/** Gewählter Ordner und die Dateien darin, die schon eingelesen sind. */
export interface FolderState {
  handle: FileSystemDirectoryHandle;
  seen: string[];
}

const DB = 'ks-export-folder';
const STORE = 'state';

/** Merkt sich den Ordner im Browser. Den Verweis auf einen Ordner kann nur die IndexedDB speichern. */
@Injectable({ providedIn: 'root' })
export class FolderMemory {
  load(): Promise<FolderState | undefined> {
    return this.run('readonly', (s) => s.get('folder') as IDBRequest<FolderState | undefined>);
  }

  save(state: FolderState): Promise<unknown> {
    return this.run('readwrite', (s) => s.put(state, 'folder'));
  }

  clear(): Promise<unknown> {
    return this.run('readwrite', (s) => s.delete('folder'));
  }

  private run<T>(mode: IDBTransactionMode, action: (store: IDBObjectStore) => IDBRequest<T>): Promise<T> {
    return new Promise((resolve, reject) => {
      const open = indexedDB.open(DB, 1);
      open.onupgradeneeded = () => open.result.createObjectStore(STORE);
      open.onerror = () => reject(open.error);
      open.onsuccess = () => {
        const request = action(open.result.transaction(STORE, mode).objectStore(STORE));
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
        request.transaction!.oncomplete = () => open.result.close();
      };
    });
  }
}
