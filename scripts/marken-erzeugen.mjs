// Erzeugt src/backend/Application/Finance/brands.txt (Marken in Deutschland) und brands-world.txt (alle übrigen Länder) mit Kategorie für den Finanzplan.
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
// Zweite Wahl: Betreiber und seltenere Arten. Sie zählen nur für Namen, die oben fehlen, und bei Widerspruch gilt die frühere Zeile.
const MORE = [
  ['Transport', 'transit/route/bus transit/route/train transit/route/tram transit/route/subway transit/route/light_rail transit/route/ferry transit/route/trolleybus transit/route/monorail transit/route/funicular transit/railway/station operators/amenity/car_sharing operators/amenity/parking'],
  ['Shopping', 'brands/shop/vacuum_cleaner brands/shop/hairdresser_supply brands/shop/electrical brands/amenity/post_office brands/amenity/post_depot brands/amenity/parcel_locker'],
  ['Transport', 'brands/shop/truck brands/shop/truck_repair brands/shop/caravan brands/shop/boat brands/shop/fuel'],
  ['Housing', 'operators/office/energy_supplier operators/power/substation operators/power/transformer operators/man_made/water_works operators/man_made/wastewater_plant'],
  ['Health', 'operators/amenity/hospital operators/amenity/clinic operators/amenity/doctors'],
  ['Government', 'brands/office/tax_advisor'],
  ['Gifts', 'brands/office/political_party'],
].map(([c, list]) => [c, new Set(list.split(' '))]);
// Trägt mehrere Branchen oder ist zugleich eine Bank, ein Verein oder ein Allerweltswort.
const LEFT_OUT = new Set(['RAIFFEISEN', 'AWO', 'DRK', 'ASB', 'DIAKONIE', 'LEBENSHILFE', 'ARBEITERWOHLFAHRT', 'KINDERSCHUTZBUND', 'VOLKSSOLIDARITAET', 'JOHANNITER', 'MALTESER', 'CARITAS', 'HOME', 'LOGO', 'BEST', 'NATIONAL', 'MOBILE', 'TRADEMARK', 'ONLY', 'NEXT', 'LOCKE', 'MAX', 'EMMA', 'EVA', 'ALEX', 'MER', 'API', 'LAP', 'BEE', 'CAP', 'WASH', 'LOOP', 'PINK', 'KIM', 'PUB', 'JES', 'KONRAD', 'EDWIN', 'MEINRAD', 'NEW', 'INFRA', 'IRC', 'ROSA', 'LIMBURG', 'MAN', 'WDR', 'TEC', 'FLOTTE']);
const kindOf = new Map(Object.entries(KINDS).flatMap(([c, list]) => list.split(' ').map((k) => [`brands/${k}`, c])));

/** Wie Merchants.Plain. */
const plain = (t) => t.replace(/ß|ẞ/g, 'ss').replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/Ä/g, 'Ae').replace(/Ö/g, 'Oe').replace(/Ü/g, 'Ue').toUpperCase().normalize('NFD').replace(/\p{Mn}/gu, '').replace(/[^\p{L}\p{N}]+/gu, ' ').trim();
const inGermany = ({ include = ['001'], exclude = [] } = {}) => include.some((x) => ['de', '001', '150', '155', 'eu'].includes(String(x).toLowerCase()) || /^de-\w+\.geojson$/.test(String(x))) && !exclude.map(String).includes('de');

const { nsi } = JSON.parse(readFileSync(join(from, 'dist/json/nsi.min.json'), 'utf8'));
/** Name → Kategorien, für alle Einträge, deren Verbreitung passt. */
function collect(wanted, letters, taken = new Map()) {
  const found = new Map(), kinds = new Map();
  for (const [kind, { items }] of Object.entries(nsi)) {
    const category = kindOf.get(kind);
    if (!category) continue;
    for (const { displayName, locationSet, matchNames = [], tags } of items) {
      if (!wanted(locationSet)) continue;
      for (const name of [displayName.split(' (')[0], tags.brand, tags.name, tags['name:en'], tags['brand:en'], ...matchNames].filter(Boolean).map(plain))
        if (letters.test(name) && /\p{L}/u.test(name) && name.replaceAll(' ', '').length >= (/[A-Z]/.test(name) ? 3 : 2) && !LEFT_OUT.has(name) && !(taken.get(name)?.size === 1)) {
          found.set(name, new Set([...(found.get(name) ?? []), category]));
          kinds.set(name, new Set([...(kinds.get(name) ?? []), kind]));
        }
    }
  }
  return [found, kinds];
}
const version = JSON.parse(readFileSync(join(from, 'package.json'), 'utf8')).version;
const licence = readFileSync(join(from, 'LICENSE.md'), 'utf8').trim().split('\n');
function write(file, found) {
  const lines = Object.keys(KINDS).map((c) => `${c}|${[...found].filter(([, of]) => of.size === 1 && of.has(c)).map(([n]) => n).sort().join('|')}`);
  writeFileSync(new URL(`../src/backend/Application/Finance/${file}`, import.meta.url),
    [`Erzeugt mit scripts/marken-erzeugen.mjs aus name-suggestion-index ${version}. Lizenz der Namensliste:`, ...licence].map((l) => `# ${l}`.trimEnd()).concat(lines, '').join('\n'));
  console.log(file, lines.map((l) => `${l.split('|')[0]} ${l.split('|').length - 1}`).join(', '), 'mehrdeutig:', [...found].filter(([, of]) => of.size > 1).length);
}
/** Ämter erkennt die App am Wort, und Konzerne, die nur eine eigene Anlage betreiben, haben hier nichts zu suchen. */
const PUBLIC = /^(STADT|GEMEINDE|LANDKREIS|LANDESHAUPTSTADT|BUNDESSTADT|HANSESTADT|FREISTAAT|LAND|KREIS|AMT|BEZIRKSAMT|SAMTGEMEINDE|VERBANDSGEMEINDE|CITY OF|AJUNTAMENT|COMUNE|MAIRIE)\b/;
function addMore(found, taken) {
  let count = 0;
  // An Umspannwerken stehen auch Bahnen und Fabriken; Strom und Wasser liefert, wer so heißt.
  const supplies = /WERKE?\b|ENERG|STROM|VERSORGUNG|WASSER|ELEKTRI/;
  for (const [category, kinds] of MORE)
    for (const [kind, { items }] of Object.entries(nsi))
      if (kinds.has(kind))
        for (const { displayName, locationSet, matchNames = [], tags } of items)
          if (inGermany(locationSet))
            for (const name of [displayName.split(' (')[0], tags.brand, tags.operator, tags.network, tags.name, ...matchNames].filter(Boolean).map(plain))
              if (/^[A-Z0-9 ]+$/.test(name) && /[A-Z]/.test(name) && name.replaceAll(' ', '').length >= 3 && !LEFT_OUT.has(name) && !PUBLIC.test(name) && !found.has(name) && !taken.has(name) && (category !== 'Housing' || (supplies.test(name) && !/^DB |VERKEHR|BAHN/.test(name)))) { found.set(name, new Set([category])); count++; }
  console.log('zweite Wahl:', count);
}
const [german] = collect(inGermany, /^[A-Z0-9 ]+$/);
const [, every] = collect(() => true, /^[A-Z0-9 ]+$/);
const hasMarket = (kinds) => kinds.has('brands/shop/supermarket') || kinds.has('brands/shop/wholesale');
// Weltweit eingetragen ist von manchem Supermarkt nur die Tankstelle.
for (const [name, of] of german) if (of.size === 1 && of.has('Transport') && hasMarket(every.get(name))) { german.set(name, new Set(['Groceries'])); console.log('Supermarkt:', name); }
const [shops] = collect(() => true, /^[A-Z0-9 ]+$/, german);
addMore(german, shops);
write('brands.txt', german);
const [world, kinds] = collect(() => true, /^[\p{L}\p{N} ]+$/u, german);
// Große Ketten verkaufen auch Reifen, Brillen und Benzin. Wer einen Supermarkt hat, ist einer; wer Zapfsäulen hat, ist sonst eine Tankstelle.
for (const [name, of] of world)
  if (of.size > 1)
    if (hasMarket(kinds.get(name))) world.set(name, new Set(['Groceries']));
    else if (kinds.get(name).has('brands/amenity/fuel')) world.set(name, new Set(['Transport']));
write('brands-world.txt', world);
