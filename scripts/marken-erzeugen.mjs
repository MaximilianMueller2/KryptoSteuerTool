// Erzeugt src/backend/Application/Finance/brands.txt: Markennamen mit Kategorie für den Finanzplan.
// Quelle: name-suggestion-index von OpenStreetMap (BSD-3-Clause, Hinweis bleibt in der Datei stehen).
//   npm pack name-suggestion-index --ignore-scripts && tar xzf name-suggestion-index-*.tgz
//   node scripts/marken-erzeugen.mjs package
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const from = process.argv[2];
if (!from) throw new Error('Ordner des entpackten Pakets angeben');

const KINDS = {
  Groceries: 'shop/supermarket shop/convenience shop/bakery shop/butcher shop/beverages shop/confectionery shop/chocolate shop/greengrocer shop/deli shop/cheese shop/dairy shop/seafood shop/tea shop/coffee shop/alcohol shop/wine shop/health_food shop/frozen_food shop/farm shop/pastry shop/wholesale shop/spices',
  EatingOut: 'amenity/fast_food amenity/cafe amenity/restaurant amenity/ice_cream amenity/pub amenity/bar amenity/food_court',
  Transport: 'amenity/fuel amenity/charging_station amenity/car_sharing amenity/car_rental amenity/car_wash amenity/bicycle_rental amenity/scooter_rental amenity/kick-scooter_rental amenity/motorcycle_rental amenity/taxi amenity/parking amenity/vehicle_inspection amenity/driving_school shop/car_repair shop/car shop/car_parts shop/tyres shop/motorcycle shop/motorcycle_repair shop/bicycle',
  Travel: 'tourism/hotel tourism/hostel tourism/motel tourism/camp_site tourism/apartment tourism/caravan_site shop/travel_agency',
  Shopping: 'shop/clothes shop/shoes shop/department_store shop/variety_store shop/jewelry shop/watches shop/electronics shop/fashion_accessories shop/bag shop/leather shop/second_hand shop/charity shop/gift shop/hifi shop/computer shop/fabric shop/perfumery shop/baby_goods shop/stationery shop/mall shop/boutique shop/appliance shop/camera shop/party shop/general shop/printer_ink',
  Housing: 'shop/furniture shop/doityourself shop/kitchen shop/houseware shop/household_linen shop/interior_decoration shop/window_blind shop/garden_centre shop/paint shop/bed shop/lighting shop/carpet shop/curtain shop/bathroom_furnishing shop/hardware shop/trade shop/tiles shop/flooring shop/florist shop/laundry shop/dry_cleaning amenity/laundry shop/locksmith shop/storage_rental shop/tool_hire office/estate_agent',
  Digital: 'shop/mobile_phone shop/telecommunication office/telecommunication',
  Health: 'amenity/pharmacy shop/chemist shop/optician shop/hearing_aids shop/cosmetics shop/beauty shop/hairdresser shop/medical_supply shop/massage shop/nutrition_supplements amenity/clinic amenity/dentist amenity/doctors healthcare/laboratory healthcare/physiotherapist shop/tattoo leisure/tanning_salon',
  Leisure: 'leisure/fitness_centre amenity/cinema shop/books shop/toys shop/sports shop/outdoor shop/games shop/video_games shop/music shop/musical_instrument shop/lottery shop/bookmaker shop/kiosk shop/newsagent shop/tobacco shop/e-cigarette leisure/adult_gaming_centre leisure/bowling_alley leisure/trampoline_park leisure/escape_game leisure/indoor_play leisure/sauna leisure/dance leisure/miniature_golf amenity/casino amenity/gambling shop/ticket shop/craft shop/art shop/photo shop/erotic shop/model leisure/amusement_arcade leisure/sports_centre tourism/theme_park',
  Pets: 'shop/pet shop/pet_grooming amenity/veterinary',
  Insurance: 'office/insurance',
  Education: 'amenity/kindergarten amenity/language_school amenity/prep_school office/educational_institution',
};
// Trägt mehrere Branchen oder ist zugleich eine Bank, ein Verein oder ein Allerweltswort.
const LEFT_OUT = new Set(['RAIFFEISEN', 'AWO', 'DRK', 'ASB', 'DIAKONIE', 'LEBENSHILFE', 'ARBEITERWOHLFAHRT', 'KINDERSCHUTZBUND', 'VOLKSSOLIDARITAET', 'JOHANNITER', 'MALTESER', 'CARITAS', 'HOME', 'LOGO', 'BEST', 'NATIONAL', 'MOBILE', 'TRADEMARK', 'ONLY', 'NEXT', 'LOCKE', 'MAX', 'EMMA', 'EVA', 'ALEX', 'MER', 'API', 'LAP', 'BEE', 'CAP', 'WASH', 'LOOP', 'PINK']);
const kindOf = new Map(Object.entries(KINDS).flatMap(([c, list]) => list.split(' ').map((k) => [`brands/${k}`, c])));

/** Wie Merchants.Plain. */
const plain = (t) => t.replace(/ß|ẞ/g, 'ss').replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/Ä/g, 'Ae').replace(/Ö/g, 'Oe').replace(/Ü/g, 'Ue').toUpperCase().normalize('NFD').replace(/\p{Mn}/gu, '').replace(/[^\p{L}\p{N}]+/gu, ' ').trim();
const inGermany = ({ include = ['001'], exclude = [] } = {}) => include.some((x) => ['de', '001', '150', '155', 'eu'].includes(String(x).toLowerCase())) && !exclude.map(String).includes('de');

const found = new Map();
for (const [kind, { items }] of Object.entries(JSON.parse(readFileSync(join(from, 'dist/json/nsi.min.json'), 'utf8')).nsi)) {
  const category = kindOf.get(kind);
  if (!category) continue;
  for (const { displayName, locationSet, matchNames = [], tags } of items) {
    if (!inGermany(locationSet)) continue;
    for (const name of [displayName.split(' (')[0], tags.brand, tags.name, ...matchNames].filter(Boolean).map(plain))
      if (/^[A-Z0-9 ]+$/.test(name) && /[A-Z]/.test(name) && name.replaceAll(' ', '').length >= 3 && !LEFT_OUT.has(name)) found.set(name, new Set([...(found.get(name) ?? []), category]));
  }
}
const lines = Object.keys(KINDS).map((c) => `${c}|${[...found].filter(([, of]) => of.size === 1 && of.has(c)).map(([n]) => n).sort().join('|')}`);
const version = JSON.parse(readFileSync(join(from, 'package.json'), 'utf8')).version;
const licence = readFileSync(join(from, 'LICENSE.md'), 'utf8').trim().split('\n');
writeFileSync(new URL('../src/backend/Application/Finance/brands.txt', import.meta.url),
  [`Erzeugt mit scripts/marken-erzeugen.mjs aus name-suggestion-index ${version}. Lizenz der Namensliste:`, ...licence].map((l) => `# ${l}`.trimEnd()).concat(lines, '').join('\n'));
console.log(lines.map((l) => `${l.split('|')[0]} ${l.split('|').length - 1}`).join(', '), 'mehrdeutig:', [...found].filter(([, of]) => of.size > 1).map(([n]) => n).join(', '));
