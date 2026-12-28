import { UploadFile } from '../api/ks-api';

/** Liest einen abgelegten Ordner rekursiv (Drag & Drop); Dateien behalten ihren Pfad im Ordner. */
async function readEntry(entry: FileSystemEntry, prefix = ''): Promise<UploadFile[]> {
  if (entry.isFile) {
    const file = await new Promise<File>((resolve, reject) => (entry as FileSystemFileEntry).file(resolve, reject));
    return [{ file, path: prefix + file.name }];
  }
  const reader = (entry as FileSystemDirectoryEntry).createReader();
  const children: FileSystemEntry[] = [];
  // readEntries liefert in Blöcken; so lange lesen, bis nichts mehr kommt.
  for (;;) {
    const batch = await new Promise<FileSystemEntry[]>((resolve, reject) => reader.readEntries(resolve, reject));
    if (batch.length === 0) break;
    children.push(...batch);
  }
  const nested = await Promise.all(children.map((c) => readEntry(c, `${prefix}${entry.name}/`)));
  return nested.flat();
}

/** Abgelegte Dateien und Ordner. Muss noch im Ereignis aufgerufen werden: Danach gibt der Browser die Daten nicht mehr her. */
export function droppedFiles(data: DataTransfer | null): Promise<UploadFile[]> {
  const plain = Array.from(data?.files ?? []).map((file) => ({ file, path: file.name }));
  const entries = Array.from(data?.items ?? []).map((i) => i.webkitGetAsEntry?.()).filter((e): e is FileSystemEntry => !!e);
  if (entries.length === 0) return Promise.resolve(plain);
  return Promise.all(entries.map((e) => readEntry(e))).then((f) => f.flat(), () => plain);
}
