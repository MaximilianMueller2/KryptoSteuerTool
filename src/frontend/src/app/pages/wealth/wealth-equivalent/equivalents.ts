/** Arten von Gegenständen. Eine neue Art braucht nur eine Zeile hier. */
export const KINDS = { car: 'Fahrzeug', home: 'Bauwerk', watch: 'Uhr', tech: 'Technik', travel: 'Reise und Erlebnis', art: 'Kunst und Musik', other: 'Besonderes' } as const;

export interface Equivalent {
  /** Zugleich Name des Bildes: `public/vergleich/{id}.webp`, 1080 mal 720 Punkte. */
  id: string;
  /** Name im Dativ, damit er auf „entspricht ungefähr“ und „80 % von“ passt. */
  as: string;
  kind: keyof typeof KINDS;
  /** Gerundeter Preis in Euro. Dollar umgerechnet mit 1,07 $ je Euro (Dezember 2026). */
  eur: number;
  /** Was der Preis bedeutet, ohne Punkt am Ende. */
  basis: string;
  source: { name: string; url: string };
  /** Stand der Quelle, „JJJJ“ oder „JJJJ-MM“. */
  asOf: string;
  photo: { alt: string; by: string; license: string; url: string };
}

/**
 * Gegenstände für den Größenvergleich unter „Vermögen“, nach Preis geordnet. Jeder Preis ist nachgelesen, keiner geschätzt; einmal im Jahr prüfen.
 * Neuer Eintrag: Bild ablegen, Urheber und Lizenz in `public/vergleich/LICENSE.txt` nachtragen, hier an der richtigen Stelle einfügen.
 */
export const EQUIVALENTS: readonly Equivalent[] = [
  {
    id: 'kopfhoerer', as: 'guten Kopfhörern mit Geräuschunterdrückung', kind: 'tech', eur: 500, asOf: '2025-12',
    basis: 'Preis der Bose QuietComfort Ultra der 2. Generation beim Hersteller',
    source: { name: 'WinFuture', url: 'https://winfuture.de/news,1552001.html' },
    photo: { alt: 'Silberne Bügelkopfhörer von Bose auf hellem Grund', by: 'Johnmlow', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:BOSE_QC15_b.jpg' },
  },
  {
    id: 'smartphone', as: 'einem Spitzen-Smartphone', kind: 'tech', eur: 1_300, asOf: '2026-12',
    basis: 'Preisempfehlung eines iPhone 17 Pro mit dem kleinsten Speicher',
    source: { name: 'inside digital', url: 'https://www.inside-digital.de/handys/apple-iphone-17-pro' },
    photo: { alt: 'Zwei iPhones nebeneinander, eines von hinten, eines von vorn', by: 'IPHONE 15', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:IPhone_15_Pro.JPG' },
  },
  {
    id: 'notebook', as: 'einem Profi-Notebook', kind: 'tech', eur: 2_150, asOf: '2026-12',
    basis: 'günstigstes Angebot für ein neues MacBook Pro mit 14 Zoll und M6',
    source: { name: 'heise Preisvergleich', url: 'https://preisvergleich.heise.de/apple-macbook-pro-14-2-mhwx4d-a-a3995155.html?all_offers=1&hloc=at' },
    photo: { alt: 'Aufgeklapptes MacBook auf einem Tisch, davor ein Notizbuch', by: 'Kaiya Reisch', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Website_der_Corona_School_e.V..jpg' },
  },
  {
    id: 'vespa', as: 'einer Vespa Primavera', kind: 'car', eur: 5_350, asOf: '2026',
    basis: 'Grundpreis der Primavera 125',
    source: { name: 'Motorrad', url: 'https://www.motorradonline.de/roller/vespa-modellpflege-2026-primavera-und-sprint-s-modernisiert/' },
    photo: { alt: 'Helle Vespa auf einem gepflasterten Platz', by: 'Wikisympathisant', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:08-2024_Vespa_Primavera_Alter-Markt_Potsdam.jpg' },
  },
  {
    id: 'uhr', as: 'einer Rolex Submariner', kind: 'watch', eur: 10_950, asOf: '2026-01',
    basis: 'Listenpreis der Submariner Date in Stahl',
    source: { name: 'WatchTime', url: 'https://www.watchtime.net/brands/luxusuhren/rolex-uhren-werden-teurer-preiserhoehungen-fuer-daytona-submariner-und-co-' },
    photo: { alt: 'Rolex Submariner Date mit schwarzem Zifferblatt auf einem hellen Kissen', by: 'Dr.K.', license: 'CC BY-SA 3.0', url: 'https://commons.wikimedia.org/wiki/File:Rolex_Submariner_Professional.JPG' },
  },
  {
    id: 'motorrad', as: 'einer BMW R 1300 GS', kind: 'car', eur: 19_900, asOf: '2026',
    basis: 'Grundpreis neu, ohne Extras',
    source: { name: 'Motorrad', url: 'https://www.motorradonline.de/enduro/bmw-r-1300-gs-neu-fuer-2026-neue-farben-neuer-preis-und-updates/' },
    photo: { alt: 'BMW R 1300 GS von der Seite vor einer Wüstenlandschaft', by: 'AVMOTO', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:BMW_R1300_GS_Trophy.jpg' },
  },
  {
    id: 'golf', as: 'einem neuen VW Golf', kind: 'car', eur: 30_000, asOf: '2026-07',
    basis: 'Listenpreis des günstigsten Modells, ohne Extras',
    source: { name: 'carwow', url: 'https://www.carwow.de/automagazin/auto-besitzen-und-fahren/taeglicher-gebrauch/die-wahren-kosten-des-vw-golf-so-teuer-ist-deutschlands-bestseller-wirklich' },
    photo: { alt: 'Gelber VW Golf auf einer Landstraße', by: 'Charles from Port Chester, New York', license: 'CC BY 2.0', url: 'https://commons.wikimedia.org/wiki/File:Volkswagen_Golf_VIII_1.5_eTSI_(2020)_(54524366971).jpg' },
  },
  {
    id: 'everest', as: 'einer Besteigung des Mount Everest', kind: 'travel', eur: 70_000, asOf: '2025-01',
    basis: 'Mitte der üblichen Spanne von 50.000 bis 90.000 € für eine geführte Expedition',
    source: { name: 'Travelbook', url: 'https://www.travelbook.de/ziele/berge/mythos-mount-everest' },
    photo: { alt: 'Bergsteiger im Schnee auf dem Weg zum Mount Everest', by: 'AngeliSherpa', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Determination_on_the_Everest_Expedition.jpg' },
  },
  {
    id: 'wohnmobil', as: 'einem VW California', kind: 'travel', eur: 88_000, asOf: '2026-07',
    basis: 'Grundpreis eines neuen California Ocean',
    source: { name: 'promobil', url: 'https://www.promobil.de/neuheiten/vw-california-ocean-generation-schicker-campen-ab-91-309-euro/' },
    photo: { alt: 'Rot-weißer VW California am Straßenrand unter Bäumen', by: 'Matti Blume', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Volkswagen_Commercial_Vehicles,_IAA_2026,_Hanover_(20260914-P1086946).jpg' },
  },
  {
    id: 'goldbarren', as: 'einem Kilobarren Gold', kind: 'other', eur: 108_000, asOf: '2026-12',
    basis: 'günstigste Angebote für einen Barren mit 1 kg; der Preis ändert sich täglich',
    source: { name: 'gold.de', url: 'https://www.gold.de/kaufen/goldbarren/1kg/' },
    photo: { alt: 'Zwei Goldbarren auf dunklem Stein', by: 'Ibex73', license: 'CC BY 4.0', url: 'https://commons.wikimedia.org/wiki/File:Gold_ingot_and_bar_of_Banque_de_France.jpg' },
  },
  {
    id: 'porsche', as: 'einem Porsche 911', kind: 'car', eur: 137_800, asOf: '2026-12',
    basis: 'Grundpreis eines neuen 911 Carrera, ohne Extras',
    source: { name: 'Porsche-Konfigurator', url: 'https://configurator.porsche.com/de-DE/mode/model/9921B2/' },
    photo: { alt: 'Heller Porsche 911 in einer Ausstellungshalle', by: 'Matti Blume', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Porsche_911,_EMS_2024,_Essen_(P1032183).jpg' },
  },
  {
    id: 'fluegel', as: 'einem Konzertflügel', kind: 'art', eur: 170_000, asOf: '2026',
    basis: 'Mitte der Preisspanne von 109.000 bis 229.000 € für neue Flügel von Steinway',
    source: { name: 'news.at', url: 'https://www.news.at/wirtschaft/steinway-sons-handwerk-geschichte-2026' },
    photo: { alt: 'Schwarzer Flügel in einem hellen Saal', by: 'PetarVučković95', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:KS_Edjseg_foto_Jelena_Ivanovic-13_(1).jpg' },
  },
  {
    id: 'lamborghini', as: 'einem Lamborghini Huracán', kind: 'car', eur: 295_000, asOf: '2026-12',
    basis: 'mittlerer Angebotspreis für gebrauchte Wagen',
    source: { name: 'AutoScout24', url: 'https://www.autoscout24.de/lst/lamborghini/huracan' },
    photo: { alt: 'Roter Lamborghini Huracán vor einer Hecke', by: 'Nikolai Bulykin', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:%D0%A1%D0%B0%D0%BB%D0%BE%D0%BD%D0%B8%D0%BA%D0%B8,_Lamborghini_Huracan_2015_%D0%B2%D0%BE%D0%B7%D0%BB%D0%B5_Grand_Hotel_Palace_(2).jpg' },
  },
  {
    id: 'haus', as: 'einem Einfamilienhaus', kind: 'home', eur: 390_000, asOf: '2026-04',
    basis: 'mittlerer Kaufpreis eines gebrauchten Einfamilienhauses in Deutschland',
    source: { name: 'VALUE Data Insights', url: 'https://www.value-marktdaten.de/wp-content/uploads/2026/04/2026-04-13_DataInsight_Q12026.pdf' },
    photo: { alt: 'Einfamilienhaus aus rotem Backstein', by: 'ManuelB701', license: 'CC0', url: 'https://commons.wikimedia.org/wiki/File:Mainz_-_Ziegelhaus_an_der_Frankenh%C3%B6he.jpg' },
  },
  {
    id: 'weltraum', as: 'einem Flug ins Weltall', kind: 'travel', eur: 795_000, asOf: '2026-11',
    basis: 'zuletzt genannter Preis für einen Platz bei Virgin Galactic, 850.000 $',
    source: { name: 'Orange County Business Journal', url: 'https://www.ocbj.com/oc-homepage/virgin-galactic-ticket-price-soars-to-850k/' },
    photo: { alt: 'Trägerflugzeug mit dem Raumflugzeug SpaceShipTwo am blauen Himmel', by: 'Jeff Foust', license: 'CC BY 2.0', url: 'https://commons.wikimedia.org/wiki/File:White_Knight_Two_and_SpaceShipTwo_from_directly_below.jpg' },
  },
  {
    id: 'villa', as: 'einer Villa', kind: 'home', eur: 1_000_000, asOf: '2026-12',
    basis: 'ab etwa diesem Preis gilt ein Haus als Luxusimmobilie; gute Lagen kosten deutlich mehr',
    source: { name: 'ImmoScout24', url: 'https://www.immobilienscout24.de/luxusimmobilien/' },
    photo: { alt: 'Rosafarbene Villa über einem eingewachsenen Hang', by: 'Gerda Arendt', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Villa_Annika,_Biebrich.jpg' },
  },
  {
    id: 'yacht', as: 'einer Motoryacht', kind: 'other', eur: 2_000_000, asOf: '2026-12',
    basis: 'üblicher Angebotspreis einer gebrauchten Sunseeker Predator 65, 20 Meter lang',
    source: { name: 'YachtBuyer', url: 'https://yachtbuyer.com/en/sunseeker/for-sale/predator-65' },
    photo: { alt: 'Weiße Motoryacht in voller Fahrt auf blauem Meer', by: 'Mygeorgianguide', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Luxury_yacht_in_Maldives.jpg' },
  },
  {
    id: 'bugatti', as: 'einem Bugatti Chiron', kind: 'car', eur: 3_100_000, asOf: '2026-04',
    basis: 'günstigste Angebote für gebrauchte Wagen; neu wird er nicht mehr gebaut',
    source: { name: 'AutoScout24', url: 'https://www.autoscout24.de/auto/bugatti/bugatti-chiron/' },
    photo: { alt: 'Schwarzer Bugatti Chiron mit goldenen Felgen', by: 'Calreyn88', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Bugatti_Chiron_Monaco_5.jpg' },
  },
  {
    id: 'jet', as: 'einem kleinen Privatjet', kind: 'other', eur: 5_750_000, asOf: '2024',
    basis: 'Neupreis einer Cessna Citation M2, 6,15 Mio. $',
    source: { name: 'AvBuyer', url: 'https://avbuyer.com/articles/jet-comparisons/cessna-citation-m2-gen2-vs-hondajet-elite-ii-114018' },
    photo: { alt: 'Weiß-blauer Privatjet im Flug über grüne Felder', by: 'Marketingej', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Cessna_Citation_Jet.jpg' },
  },
  {
    id: 'hubschrauber', as: 'einem Rettungshubschrauber', kind: 'tech', eur: 9_100_000, asOf: '2025-08',
    basis: 'Preis eines neuen Airbus H145, 9,7 Mio. $',
    source: { name: 'SlashGear', url: 'https://www.slashgear.com/1933798/h145-helicopter-how-much-cost-price-fast-top-speed-fly' },
    photo: { alt: 'Rot-weißer Rettungshubschrauber im Flug', by: 'Lupus in Saxonia', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Rettungshubschrauber_-_Kennung_D-HXFD_-_DRF-Luftrettung_GmbH_auf_Basis_einer_H-145_(BK-117D3)_-_Sichtung_im_September_2023_im_Osterzgebirge.jpg' },
  },
  {
    id: 'ice', as: 'einem ICE', kind: 'tech', eur: 35_000_000, asOf: '2022-02',
    basis: 'Auftragswert der Deutschen Bahn von 1,5 Mrd. € für 43 Züge, geteilt durch die Zahl der Züge',
    source: { name: 'Railway Gazette', url: 'https://www.railwaygazette.com/business/2022/02/01/db-orders-more-ice3neo-sets-as-first-unit-is-unveiled/' },
    photo: { alt: 'ICE 3neo zwischen Feldern', by: 'Rob Dammers', license: 'CC BY 4.0', url: 'https://commons.wikimedia.org/wiki/File:Praest_NEO-ICE3_8029_(Europa-Europe)_Berlin_(55406545021).jpg' },
  },
  {
    id: 'gulfstream', as: 'einem Langstrecken-Privatjet', kind: 'other', eur: 59_000_000, asOf: '2026-10',
    basis: 'Preis einer gebrauchten Gulfstream G650ER, bis 63 Mio. $',
    source: { name: 'Aviation Week', url: 'https://aviationweek.com/business-aviation/aircraft-propulsion/20twenty-demand-gulfstream-g650g650er' },
    photo: { alt: 'Weiß-schwarzer Privatjet beim Start', by: 'Alan Wilson from Stilton, Peterborough, Cambs, UK', license: 'CC BY-SA 2.0', url: 'https://commons.wikimedia.org/wiki/File:Gulfstream_G650_%E2%80%98VP-BCT%E2%80%99_(42021587652).jpg' },
  },
  {
    id: 'klimt', as: 'Klimts Gemälde „Dame mit Fächer“', kind: 'art', eur: 99_200_000, asOf: '2023-06',
    basis: 'Auktionspreis bei Sotheby’s in London im Juni 2023',
    source: { name: 'Berliner Zeitung', url: 'https://www.berliner-zeitung.de/article/rekordpreis-fur-gustav-klimts-dame-mit-facher-363949' },
    photo: { alt: 'Klimts Gemälde einer Frau mit Fächer vor gelbem Grund mit Vögeln und Blüten', by: 'Gustav Klimt', license: 'Gemeinfrei', url: 'https://commons.wikimedia.org/wiki/File:Gustav_Klimt_-_Dame_mit_F%C3%A4cher.jpeg' },
  },
  {
    id: 'arena', as: 'der Allianz Arena', kind: 'home', eur: 340_000_000, asOf: '2005',
    basis: 'Baukosten bis zur Eröffnung 2005',
    source: { name: 'Stadt München', url: 'https://www.muenchen.de/sehenswuerdigkeiten/top-sehenswuerdigkeiten/allianz-arena' },
    photo: { alt: 'Allianz Arena im Abendlicht', by: 'Flocci Nivis', license: 'CC BY 4.0', url: 'https://commons.wikimedia.org/wiki/File:20220908_Fr%C3%B6ttmaning_01.jpg' },
  },
  {
    id: 'elbphilharmonie', as: 'der Elbphilharmonie', kind: 'art', eur: 866_000_000, asOf: '2024-05',
    basis: 'Kosten samt Spenden',
    source: { name: 'Travelbook', url: 'https://www.travelbook.de/attraktionen/elbphilharmonie-hamburg' },
    photo: { alt: 'Elbphilharmonie am Wasser im Abendlicht', by: 'karlheinz klingbeil', license: 'CC BY 4.0', url: 'https://commons.wikimedia.org/wiki/File:Hamburg_2025_-_54848948711.jpg' },
  },
  {
    id: 'burj', as: 'dem Burj Khalifa', kind: 'home', eur: 1_400_000_000, asOf: '2023-11',
    basis: 'geschätzte Baukosten des höchsten Gebäudes der Welt, 1,5 Mrd. $',
    source: { name: 'Travelbook', url: 'https://www.travelbook.de/attraktionen/burj-khalifa-dubai' },
    photo: { alt: 'Burj Khalifa zwischen den Hochhäusern von Dubai bei Nacht', by: 'Robert Bock robertbock', license: 'CC0', url: 'https://commons.wikimedia.org/wiki/File:Long_exposure_photo_of_Burj_Khalifa_in_Dubai_at_night_by_Robert_Bock,_2016_(Unsplash).jpg' },
  },
  {
    id: 'ber', as: 'dem Flughafen Berlin Brandenburg', kind: 'home', eur: 7_300_000_000, asOf: '2026-12',
    basis: 'geschätzte Gesamtkosten des Baus',
    source: { name: 'Wikipedia', url: 'https://de.wikipedia.org/wiki/Flughafen_Berlin_Brandenburg' },
    photo: { alt: 'Halle im Terminal des Flughafens Berlin Brandenburg', by: 'Antony-22', license: 'CC BY-SA 4.0', url: 'https://commons.wikimedia.org/wiki/File:Flughafen_Berlin_Brandenburg_2024a.jpg' },
  },
];
