import { ChoiceOption } from '../../../core/choice/choice';
import { Provider } from '../account-catalog';

/** Wege, auf denen die Daten eines Kontos in die App kommen. */
export type WayId = 'api' | 'bank' | 'script' | 'wallet' | 'file';

/** So viele Schritte hat ein Weg mindestens; ohne Schlüssel für die Bank sind es mehr. */
export const WAY_STEPS: Record<WayId, number> = { api: 2, bank: 2, script: 2, wallet: 1, file: 2 };

/** Der Weg, auf dem ein Konto von selbst aktuell bleibt; `null`, wenn es nur die Datei gibt. */
export function automaticWay(p: Provider): Exclude<WayId, 'file'> | null {
  if (p.type === 'Bank' || p.bank) return 'bank';
  if (p.api) return 'api';
  if (p.script) return 'script';
  return p.type === 'Wallet' ? 'wallet' : null;
}

/** Alle Wege mit dem, was danach in der App steht. Bei einer Bank gibt es nur einen, da wird nicht gefragt. */
export function waysOf(p: Provider, name: string): ChoiceOption<WayId>[] {
  const file: ChoiceOption<WayId> = { id: 'file', label: 'Datei hochladen', text: `Du lädst deine Buchungen bei ${name} herunter und legst sie hier ab.`, icon: 'upload_file' };
  switch (automaticWay(p)) {
    case 'bank': {
      if (p.type === 'Bank') return [{ id: 'bank', label: 'Automatisch' }];
      return [{ id: 'bank', label: 'Guthaben automatisch', text: `Du meldest dich bei ${name} an, danach bleibt dein Guthaben aktuell. Käufe und Verkäufe gibt es dort nur als Datei.`, icon: 'sync' }, file];
    }
    case 'api': return [{ id: 'api', label: 'Automatisch', text: 'Mit einem Schlüssel, der nur lesen darf. Danach bleiben Buchungen und Kontostand von selbst aktuell.', icon: 'sync' }, file];
    case 'script': return [{ id: 'script', label: 'Depot automatisch', text: `Einmal an einem Windows-Rechner einrichten, danach bleibt dein Depot aktuell. Käufe für die Steuer gibt es nur als Datei.`, icon: 'sync' }, file];
    case 'wallet': return [{ id: 'wallet', label: 'Automatisch über die Adresse', text: 'Die App liest den Bestand aus der Blockchain. Nötig ist nur die öffentliche Adresse.', icon: 'sync' }, file];
    default: return [file];
  }
}
