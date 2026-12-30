import { ProfileData } from '../../core/api/models';
import { MARITAL, RELIGIONS, STATES } from './catalog';

export interface ProfileField {
  key: keyof ProfileData;
  label: string;
  hint?: string;
  type?: 'date' | 'select';
  options?: [string, string][];
  autocomplete?: string;
}

/** Stammdaten einer Person in der Reihenfolge des Profils. */
export const PERSON: { title: string; fields: ProfileField[] }[] = [
  {
    title: 'Zu dir',
    fields: [
      { key: 'firstName', label: 'Vorname', autocomplete: 'given-name' },
      { key: 'lastName', label: 'Nachname', autocomplete: 'family-name' },
      { key: 'birthDate', label: 'Geburtsdatum', type: 'date' },
      { key: 'maritalStatus', label: 'Familienstand', type: 'select', options: MARITAL },
      { key: 'religion', label: 'Religion', type: 'select', options: RELIGIONS },
      { key: 'occupation', label: 'Beruf (optional)' },
    ],
  },
  {
    title: 'Steuer',
    fields: [
      { key: 'taxId', label: 'Steuer-ID', hint: '11 Ziffern, steht auf der Lohnsteuerbescheinigung' },
      { key: 'taxNumber', label: 'Steuernummer (optional)', hint: 'Steht auf dem letzten Steuerbescheid; beim ersten Mal leer lassen' },
      { key: 'taxOffice', label: 'Finanzamt (optional)' },
      { key: 'iban', label: 'IBAN', hint: 'Hierhin geht die Erstattung' },
    ],
  },
  {
    title: 'Anschrift',
    fields: [
      { key: 'street', label: 'Straße', autocomplete: 'address-line1' },
      { key: 'houseNumber', label: 'Hausnummer' },
      { key: 'postalCode', label: 'Postleitzahl', autocomplete: 'postal-code' },
      { key: 'city', label: 'Ort', autocomplete: 'address-level2' },
      { key: 'state', label: 'Bundesland', type: 'select', options: STATES },
    ],
  },
];

const FIELDS = new Map(PERSON.flatMap((s) => s.fields).map((f) => [f.key, f]));
export const profileField = (key: keyof ProfileData): ProfileField => FIELDS.get(key)!;
