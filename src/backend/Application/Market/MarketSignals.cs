using System.Globalization;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Market;

/// <summary>Alle Rohdaten für die Lage-Übersicht. <paramref name="Closes"/> enthält jeden Kalendertag ab <paramref name="Start"/>.</summary>
public sealed record MarketData(DateOnly Start, double[] Closes, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> Series, IReadOnlyList<CycleExtreme> Extremes, CycleTheory? Theory);

/// <summary>
/// Übersetzt Marktreihen in Aussagen: was gerade gilt, wie das üblicherweise gelesen wird und was Bitcoin früher in ähnlicher Lage tat.
/// Die Grenzen sind gängige Faustregeln und stehen in docs/11-markt.md.
/// </summary>
public static class MarketSignals
{
    public const string Investors = "investors", Valuation = "valuation", Mood = "mood", Money = "money", Economy = "economy", Stocks = "stocks", Altcoins = "altcoins";

    private const int Horizon = 90;

    /// <summary>An 99 % aller Tage ändert sich der Börsenbestand um weniger als 1,5 %. Größere Sprünge sind fast immer umgebuchte Adressen.</summary>
    private const double MaxDailyMove = 0.02;

    /// <summary>Frühere Jahre haben einen zu jungen, zu kleinen Markt.</summary>
    private static readonly DateOnly EvidenceFrom = new(2015, 1, 1);
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Tage bis zur Veröffentlichung, gerechnet ab dem Datum, unter dem FRED den Wert führt.</summary>
    private static readonly Dictionary<string, int> Lag = new()
    {
        [MarketIds.Growth] = 120, [MarketIds.Debt] = 160, [MarketIds.Cpi] = 45, [MarketIds.Unemployment] = 40, [MarketIds.RecessionRisk] = 70, [MarketIds.Leading] = 45,
        [MarketIds.MoneySupply] = 55, [MarketIds.FedAssets] = 2, [MarketIds.FedTreasury] = 2, [MarketIds.Dollar] = 4,
    };

    public static IReadOnlyList<MarketSignal> Build(MarketData data)
    {
        if (data.Closes.Length == 0) return [];
        var result = new List<MarketSignal>();
        var from = EvidenceFrom.DayNumber - data.Start.DayNumber;
        var closes = data.Closes;

        IReadOnlyList<SeriesPoint> Points(string id) => data.Series.TryGetValue(id, out var p) ? p : [];
        double[] Daily(string id) => MarketMath.Align(Points(id), data.Start, closes.Length, Lag.GetValueOrDefault(id, 1));
        double[] Of(IReadOnlyList<SeriesPoint> points, string id) => MarketMath.Align(points, data.Start, closes.Length, Lag.GetValueOrDefault(id, 1));

        // Ohne heutigen Wert entfällt die Aussage; geraten wird nichts.
        void Add(string id, string area, string name, double[] feature, Func<double, string> reading, Func<double, int?> tone, string why, bool evidence = true)
        {
            var now = feature[^1];
            if (double.IsFinite(now)) result.Add(new(id, area, name, reading(now), tone(now), why, evidence ? MarketMath.Look(feature, closes, Horizon, from) : null));
        }

        // Große Anleger
        var holdings = Holdings(Points(MarketIds.IbitShares), Points(MarketIds.IbitBitcoin));
        Add("etf", Investors, "Käufe über den BlackRock-Fonds", MarketMath.Change(Of(holdings, MarketIds.IbitShares), 30),
            v => v >= 0 ? $"Der Bitcoin-Fonds von BlackRock (IBIT) hat in 30 Tagen {N(v)} BTC zugekauft." : $"Der Bitcoin-Fonds von BlackRock (IBIT) hat in 30 Tagen {N(-v)} BTC abgegeben.",
            v => holdings.Count == 0 ? null : Step(v / (double)holdings[^1].Value * 100, 1, -1),
            "Über den Fonds kaufen vor allem Vermögensverwalter, Fonds und Privatanleger mit Depot. Mehr Zuflüsse bedeuten mehr Nachfrage.");
        const string exchangeWhy = "Liegen weniger Bitcoin auf Börsen, wollen weniger Leute verkaufen. Steigt der Bestand, machen sich mehr verkaufsbereit.";
        if (LastJump(Points(MarketIds.ExchangeSupply), data.Start.AddDays(closes.Length - 91)) is { } jump)
            result.Add(new("exchange", Investors, "Bitcoin auf Börsen", $"Gerade nicht aussagekräftig: Der gemeldete Bestand sprang zuletzt am {jump:dd.MM.yyyy} um mehr als {P(MaxDailyMove * 100, 0)} an einem Tag.", null,
                exchangeWhy + " Solche Sprünge entstehen meist, wenn eine Börse ihre Coins auf neue Adressen verschiebt, die der Datenanbieter noch nicht zugeordnet hat.", null));
        else Add("exchange", Investors, "Bitcoin auf Börsen", MarketMath.PercentChange(Daily(MarketIds.ExchangeSupply), 90),
            v => $"Der Bestand auf den Börsen ist in 90 Tagen um {P(Math.Abs(v))} {(v < 0 ? "gesunken" : "gestiegen")}.", v => Step(-v, 1, -1), exchangeWhy);

        Add("whales", Investors, "Große Adressen (Wale)", MarketMath.PercentChange(Daily(MarketIds.WhaleSupply), 30),
            v => $"Adressen mit mindestens 1.000 BTC halten {(Math.Abs(v) < 0.05 ? "so viel wie" : $"{P(Math.Abs(v))} {(v < 0 ? "weniger" : "mehr")} als")} vor 30 Tagen.", v => Step(v, 1, -1),
            "Stocken große Adressen auf, gilt das als gutes Zeichen. Darunter sind aber auch Börsen und Fonds, die viele Kunden bündeln: Ziehen Kunden ihre Coins ab, sieht das hier wie ein Verkauf aus.");

        // Bewertung und Zyklus
        Add("mvrv", Valuation, "Kurs im Vergleich zum Einstand (MVRV)", Daily(MarketIds.Mvrv),
            v => v >= 1 ? $"Der Kurs liegt beim {N(v, 2)}-Fachen des durchschnittlichen Einstandskurses aller Bitcoin." : $"Der Kurs liegt {P((1 - v) * 100)} unter dem durchschnittlichen Einstandskurs aller Bitcoin.",
            v => Step(-v, -1.2, -2.8), "Unter 1 sind Anleger im Schnitt im Minus; das gab es bisher vor allem nahe den Tiefs. Werte ab etwa 3 kamen nahe den Hochs vor.");
        Add("trend", Valuation, "Langfristiger Trend", MarketMath.AboveAverage(closes, 200),
            v => $"Der Kurs liegt {P(Math.Abs(v))} {(v < 0 ? "unter" : "über")} dem Durchschnitt der letzten 200 Tage.", v => Step(v, 2, -2), "Über dem 200-Tage-Schnitt gilt der Trend als aufwärts gerichtet, darunter als abwärts.");
        if (Cycle(data) is { } cycle) result.Add(cycle);

        // Stimmung
        Add("fear", Mood, "Fear & Greed", MarketMath.Align(Points(MarketSeries.FearGreed), data.Start, closes.Length),
            v => $"Der Index steht bei {N(v)} von 100: {(v < 25 ? "extreme Angst" : v < 45 ? "Angst" : v <= 55 ? "neutral" : v <= 75 ? "Gier" : "extreme Gier")}.",
            v => Step(-v, -25, -75), "Viele Anleger lesen den Index umgekehrt: Bei großer Angst ist der Kurs oft schon gefallen, bei großer Gier schon gestiegen.");

        // Geldmenge und Zinsen
        var assets = Daily(MarketIds.FedAssets);
        var treasury = Daily(MarketIds.FedTreasury);
        var repo = Daily(MarketIds.FedReverseRepo);
        Add("liquidity", Money, "Freies Geld im US-Finanzsystem", MarketMath.PercentChange([.. assets.Select((a, i) => a - treasury[i] - repo[i] * 1000)], 180),
            v => $"Die Netto-Liquidität der US-Notenbank ist in sechs Monaten um {P(Math.Abs(v))} {(v < 0 ? "gesunken" : "gestiegen")}.", v => Step(v, 1, -1),
            "Bilanz der Notenbank abzüglich des Kontos der US-Regierung und des dort geparkten Geldes. Ist mehr Geld frei, fließt oft mehr in riskante Anlagen.");
        Add("m2", Money, "Geldmenge der USA", Of(MarketMath.YearOverYear(Points(MarketIds.MoneySupply)), MarketIds.MoneySupply),
            v => $"Die Geldmenge M2 ist binnen eines Jahres um {P(Math.Abs(v))} {(v < 0 ? "geschrumpft" : "gewachsen")}.", v => Step(v, 5, 2), "Wächst die Geldmenge schneller, steigen Vermögenspreise oft mit.");
        Add("rates", Money, "Leitzins der USA", MarketMath.Change(MarketMath.Align(Points(MarketSeries.FedRate), data.Start, closes.Length), 180),
            v => v == 0 ? "Die US-Notenbank hat den Leitzins in den letzten sechs Monaten nicht verändert." : $"Die US-Notenbank hat den Leitzins in sechs Monaten um {N(Math.Abs(v), 2)} Prozentpunkte {(v < 0 ? "gesenkt" : "erhöht")}.",
            v => Step(-v, 0.1, -0.1), "Sinkende Zinsen machen riskante Anlagen attraktiver, steigende bremsen sie.", evidence: false);
        Add("real", Money, "Realzins", MarketMath.Change(Daily(MarketIds.RealYield10), 180),
            v => $"Der Zins zehnjähriger US-Anleihen nach Inflation ist in sechs Monaten um {N(Math.Abs(v), 2)} Prozentpunkte {(v < 0 ? "gesunken" : "gestiegen")}.",
            v => Step(-v, 0.25, -0.25), "Werfen sichere Anleihen nach Inflation mehr ab, lohnen sich Anlagen ohne Zinsen wie Bitcoin und Gold weniger.");
        Add("dollar", Money, "US-Dollar", MarketMath.PercentChange(Daily(MarketIds.Dollar), 180),
            v => $"Der Dollar ist gegenüber anderen Währungen in sechs Monaten um {P(Math.Abs(v))} {(v < 0 ? "gefallen" : "gestiegen")}.", v => Step(-v, 2, -2), "Ein schwacher Dollar geht oft mit steigenden Kursen von Bitcoin, Gold und Aktien einher.");

        // Wirtschaft
        if (Phase(Points(MarketIds.Leading)) is { } phase)
            result.Add(new("cycle-us", Economy, "Konjunkturzyklus der USA", $"Der Frühindikator der OECD zeigt {PhaseName(phase)}.", phase switch { CyclePhase.Recovery or CyclePhase.Expansion => 1, CyclePhase.Slowdown => 0, _ => -1 },
                "Der Indikator liegt über oder unter seinem langfristigen Mittel und steigt oder fällt. Daraus ergeben sich vier Phasen: Erholung, Aufschwung, Abkühlung, Abschwung.", null));
        Add("gdp", Economy, "Wirtschaftswachstum (BIP)", Daily(MarketIds.Growth), v => $"Das reale BIP der USA {(v < 0 ? "schrumpfte" : "wuchs")} zuletzt aufs Jahr gerechnet um {P(Math.Abs(v))}.",
            v => Step(v, 1, 0), "Wachstum stützt Unternehmen und Anlegerlaune. Zwei schwache Quartale in Folge gelten oft als Rezession.");
        Add("jobs", Economy, "Arbeitsmarkt (Sahm-Regel)", Of(Sahm(Points(MarketIds.Unemployment)), MarketIds.Unemployment),
            v => $"Die Arbeitslosenquote liegt bei {P((double)Points(MarketIds.Unemployment)[^1].Value)}, im Dreimonatsschnitt {(v <= 0 ? "auf einem Jahrestief" : $"{N(v, 2)} Prozentpunkte über ihrem Jahrestief")}.",
            v => Step(-v, -0.2, -0.5), "Ab 0,5 Punkten über dem Jahrestief hatte in den USA bisher fast immer eine Rezession begonnen.");
        Add("inflation", Economy, "Inflation", Of(MarketMath.YearOverYear(Points(MarketIds.Cpi)), MarketIds.Cpi), v => $"Die Verbraucherpreise der USA liegen {P(v)} über dem Vorjahr.", v => Step(-v, -2.5, -3.5),
            "Die Notenbank strebt 2 % an. Hohe Inflation verhindert Zinssenkungen.");
        Add("curve", Economy, "Zinskurve", Daily(MarketIds.Curve), v => $"Zehnjährige US-Anleihen bringen {N(Math.Abs(v), 2)} Prozentpunkte {(v < 0 ? "weniger" : "mehr")} als zweijährige.",
            v => Step(v, 0.5, 0), "Liegt der lange Zins unter dem kurzen, erwarten Anleger einen Abschwung. Das ging den meisten US-Rezessionen voraus.");
        Add("recession", Economy, "Rezessionswahrscheinlichkeit", Daily(MarketIds.RecessionRisk), v => $"Das Modell der Notenbank-Datenbank FRED sieht die USA mit {P(v)} Wahrscheinlichkeit in einer Rezession.",
            v => Step(-v, -10, -30), "Berechnet aus Beschäftigung, Produktion, Einkommen und Umsätzen. Werte über 80 % an drei Monaten hintereinander zeigten bisher eine Rezession an.");
        Add("debt", Economy, "Staatsverschuldung", Daily(MarketIds.Debt), v => $"Die USA sind mit {P(v)} ihrer jährlichen Wirtschaftsleistung verschuldet.", _ => null,
            "Hohe Schulden wirken in beide Richtungen: Zinslasten bremsen, zugleich gelten knappe Güter wie Bitcoin und Gold manchen als Schutz vor Geldentwertung.", evidence: false);

        // Aktienmarkt
        void Fund(string id, string name, string series, string label) => Add(id, Stocks, name, MarketMath.AboveAverage(Daily(series), 200),
            v => $"{label} liegen {P(Math.Abs(v))} {(v < 0 ? "unter" : "über")} dem Durchschnitt der letzten 200 Tage.", v => Step(v, 1, -1), "Bitcoin läuft oft mit dem Aktienmarkt. Ein Aufwärtstrend dort stützt meist auch Bitcoin.");
        Fund("world", "Aktien weltweit", MarketIds.WorldEtf, "Aktien weltweit (MSCI World)");
        Fund("tech", "US-Technologieaktien", MarketIds.TechEtf, "US-Technologieaktien");
        Add("vix", Stocks, "Nervosität am Aktienmarkt (VIX)", Daily(MarketIds.Vix), v => $"Der VIX steht bei {N(v, 1)}: {(v < 16 ? "ruhig" : v <= 25 ? "normal" : "nervös")}.", v => Step(-v, -16, -25),
            "Der VIX misst, wie starke Schwankungen Anleger erwarten. Über 25 herrscht Unruhe, dann werden riskante Anlagen oft verkauft.");
        Add("correlation", Stocks, "Gleichlauf mit Tech-Aktien", MarketMath.Correlation(closes, Daily(MarketIds.Nasdaq100), 90),
            v => v > 0.5 ? $"Bitcoin läuft derzeit stark mit dem Nasdaq 100 (Gleichlauf {N(v, 2)})." : v > 0.2 ? $"Bitcoin läuft derzeit teilweise mit dem Nasdaq 100 (Gleichlauf {N(v, 2)})." : $"Bitcoin läuft derzeit weitgehend unabhängig vom Nasdaq 100 (Gleichlauf {N(v, 2)}).",
            _ => null, "1 heißt völlig gleich, 0 heißt kein Zusammenhang. Je höher, desto stärker wirkt der Aktienmarkt auf Bitcoin.", evidence: false);

        // Altcoins
        Add("dominance", Altcoins, "Bitcoin-Dominanz", MarketMath.Change(Daily(MarketIds.DominanceBitcoin), 90),
            v => $"Bitcoin macht {P((double)Points(MarketIds.DominanceBitcoin)[^1].Value)} des Kryptomarkts aus, {N(Math.Abs(v), 1)} Punkte {(v < 0 ? "weniger" : "mehr")} als vor 90 Tagen.",
            _ => null, "Steigt die Dominanz, fließt Geld eher in Bitcoin. Fällt sie, laufen andere Coins besser.", evidence: false);
        Add("season", Altcoins, "Altcoin-Season-Index", Daily(MarketIds.AltcoinSeason),
            v => $"{P(v, 0)} der 50 größten Altcoins liefen in 90 Tagen besser als Bitcoin: {(v >= 75 ? "Altcoin-Season" : v <= 25 ? "Bitcoin-Season" : "keine klare Season")}.",
            _ => null, "Ab 75 % spricht man von einer Altcoin-Season, bis 25 % von einer Bitcoin-Season.", evidence: false);
        return result;
    }

    /// <summary>
    /// Bestand des BlackRock-Fonds in BTC je Tag: Anteile mal Bitcoin je Anteil. Der heutige Wert je Anteil ist bekannt, früher war er um die Jahresgebühr von 0,25 % höher.
    /// </summary>
    public static IReadOnlyList<SeriesPoint> Holdings(IReadOnlyList<SeriesPoint> shares, IReadOnlyList<SeriesPoint> bitcoin)
    {
        if (bitcoin.Count == 0 || shares.LastOrDefault(s => s.Day <= bitcoin[^1].Day) is not { Value: > 0 } reference) return [];
        var perShare = (double)(bitcoin[^1].Value / reference.Value);
        return shares.Select(s => new SeriesPoint(s.Day, Math.Round((decimal)((double)s.Value * perShare * Math.Pow(1.0025, (reference.Day.DayNumber - s.Day.DayNumber) / 365d)), 2))).ToArray();
    }

    /// <summary>Dreimonatsschnitt der Arbeitslosenquote minus tiefster Dreimonatsschnitt der zwölf Monate davor.</summary>
    public static IReadOnlyList<SeriesPoint> Sahm(IReadOnlyList<SeriesPoint> unemployment)
    {
        var average = unemployment.Skip(2).Select((p, i) => new SeriesPoint(p.Day, (unemployment[i].Value + unemployment[i + 1].Value + p.Value) / 3)).ToArray();
        return average.Skip(12).Select((p, i) => new SeriesPoint(p.Day, p.Value - average.Skip(i).Take(12).Min(a => a.Value))).ToArray();
    }

    /// <summary>Lage zum Mittelwert 100 und Richtung der letzten drei Monate.</summary>
    public static CyclePhase? Phase(IReadOnlyList<SeriesPoint> leading) => leading.Count < 4 ? null
        : (leading[^1].Value >= 100, leading[^1].Value >= leading[^4].Value) switch
        {
            (true, true) => CyclePhase.Expansion,
            (true, false) => CyclePhase.Slowdown,
            (false, false) => CyclePhase.Contraction,
            _ => CyclePhase.Recovery,
        };

    private static string PhaseName(CyclePhase phase) => phase switch
    {
        CyclePhase.Expansion => "einen Aufschwung (über dem Mittel und steigend)",
        CyclePhase.Slowdown => "eine Abkühlung (über dem Mittel, aber fallend)",
        CyclePhase.Contraction => "einen Abschwung (unter dem Mittel und fallend)",
        _ => "eine Erholung (unter dem Mittel, aber steigend)",
    };

    private static MarketSignal? Cycle(MarketData data)
    {
        if (data.Theory is not { } theory || data.Extremes.Count == 0) return null;
        var today = data.Start.AddDays(data.Closes.Length - 1);
        const string why = "Bisher folgte auf jedes Halving nach etwa anderthalb Jahren ein Hoch und ein gutes Jahr danach ein Tief. Das beruht auf nur drei Zyklen und kann jederzeit enden.";
        if (theory.NextLow is { } missed && missed.To < today)
            return new("cycle", Valuation, "Vierjahreszyklus", data.Extremes[^1] is { IsTop: false } low
                ? $"Nach dem Vierjahresmuster war das Tief bis {missed.To:dd.MM.yyyy} zu erwarten. Bisher tiefster Tagesschluss seit dem Hoch: {N(low.Price)} $ am {low.Day:dd.MM.yyyy}, noch nicht bestätigt."
                : $"Nach dem Vierjahresmuster war das Tief bis {missed.To:dd.MM.yyyy} zu erwarten.", 0, why, null);
        // Welches Fenster steht nach dem Muster als Nächstes an?
        var next = new[] { (Low: true, Range: theory.NextLow), (Low: false, Range: theory.NextTop) }.Where(w => w.Range is { } r && r.To >= today).OrderBy(w => w.Range!.From).FirstOrDefault();
        if (next.Range is not { } range) return null;
        var inside = range.From <= today;
        var text = next.Low
            ? inside ? $"Nach dem Vierjahresmuster fällt das Tief in den Zeitraum bis {range.To:dd.MM.yyyy}." : $"Nach dem Vierjahresmuster käme das nächste Tief zwischen {range.From:dd.MM.yyyy} und {range.To:dd.MM.yyyy}."
            : inside ? $"Nach dem Vierjahresmuster fällt das Hoch in den Zeitraum bis {range.To:dd.MM.yyyy}." : $"Nach dem Vierjahresmuster käme das nächste Hoch zwischen {range.From:dd.MM.yyyy} und {range.To:dd.MM.yyyy}.";
        return new("cycle", Valuation, "Vierjahreszyklus", text, next.Low ? inside ? 0 : -1 : inside ? 0 : 1, why, null);
    }

    /// <summary>Letzter Tag ab <paramref name="from"/>, an dem sich der Wert unglaubwürdig stark geändert hat.</summary>
    private static DateOnly? LastJump(IReadOnlyList<SeriesPoint> points, DateOnly from)
    {
        for (var i = points.Count - 1; i > 0 && points[i].Day >= from; i--)
            if (points[i - 1].Value > 0 && Math.Abs((double)(points[i].Value / points[i - 1].Value) - 1) > MaxDailyMove) return points[i].Day;
        return null;
    }

    /// <summary>1 ab der oberen, -1 bis zur unteren Grenze, dazwischen 0.</summary>
    private static int Step(double value, double good, double bad) => value >= good ? 1 : value <= bad ? -1 : 0;

    private static string N(double value, int digits = 0) => value.ToString("N" + digits, German);
    private static string P(double value, int digits = 1) => value.ToString("N" + digits, German) + "\u00A0%";
}
