using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Application.Market;

/// <summary>Ein Bereich, der Aktien oder Rohstoffe gerade stützt oder bremst.</summary>
/// <param name="Position">-1 bis 1, Mittel seiner Kennzahlen; <c>null</c> ohne Daten.</param>
/// <param name="Signals">Kennungen der Kennzahlen in <see cref="MarketWorld.Signals"/>.</param>
/// <param name="Missing">Namen der Kennzahlen, zu denen gerade Daten fehlen.</param>
public sealed record MarketDriver(string Id, string Name, double? Position, IReadOnlyList<string> Signals, IReadOnlyList<string> Missing);

/// <summary>
/// „Was treibt?“ in vier Bereichen je Markt. Beschreibt nur die Lage und geht in keine Prognose ein. Grenzen sind gängige Faustregeln oder der Platz unter allen früheren Werten; sie stehen in docs/11-markt.md.
/// </summary>
internal static class WorldDrivers
{
    /// <summary>Reihen, die sonst nur das Risiko-Barometer lädt.</summary>
    public static readonly IReadOnlyList<string> Extra =
        [RiskIds.Shares, RiskIds.Yield10, RiskIds.Corporate, RiskIds.Prices, RiskIds.Equities, RiskIds.Output, FactorIds.Profits, RiskIds.Industry, RiskIds.Conditions, RiskIds.Stress];

    private sealed record Part(string Id, string Name, MarketSignal? Signal);

    public static (IReadOnlyList<MarketDriver> Drivers, IReadOnlyList<MarketSignal> Signals) Stocks(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, IReadOnlyList<MarketSignal> known, DateOnly today)
    {
        var m = new RiskMonths(series, today);
        var (cape, premium) = m.Earnings;
        // Aktienwert in Millionen, Wirtschaftsleistung in Milliarden US-Dollar.
        var buffett = m.Zip(m.Of(RiskIds.Equities, 5, 6), m.Of(RiskIds.Output, 4, 6), (shares, output) => shares / output / 10);
        return Build(
            Bar("economy", "Konjunktur",
                Known(known, "cycle-us", "US-Konjunktur", "Im Aufschwung wachsen Umsätze und Gewinne der Firmen, im Abschwung schrumpfen sie. Die Börse nimmt das meist einige Monate vorweg."),
                World(series, today, "Wächst die Wirtschaft in vielen Ländern zugleich, verdienen auch Firmen mehr, die weltweit verkaufen."),
                Industry(series, today, "Mehr Produktion bedeutet volle Auftragsbücher. Fällt sie, sinken oft auch die Gewinne."),
                Known(known, "jobs", "Arbeitsmarkt", "Steigt die Arbeitslosigkeit plötzlich, beginnt meist eine Rezession, und Gewinne brechen ein."),
                Known(known, "recession", "Rezessionsrisiko", "In Rezessionen brechen Gewinne ein, und Aktien fielen bisher meist deutlich.")),
            Bar("money", "Geldpolitik",
                Known(known, "rates", "Zinsen", "Sinkende Zinsen verbilligen Kredite für Firmen und machen Aktien gegenüber Anleihen attraktiver. Steigende bremsen sie."),
                Known(known, "real", "Realzins", "Werfen sichere Anleihen nach Inflation mehr ab, verlieren Aktien an Reiz, vor allem teure Technologiewerte."),
                Known(known, "liquidity", "Liquidität", "Stellt die Notenbank mehr Geld bereit, fließt ein Teil davon in Aktien. Zieht sie es ab, fehlt es dort."),
                Known(known, "inflation", "Inflation", "Bei hoher Inflation kann die Notenbank die Zinsen nicht senken, auch wenn die Wirtschaft es bräuchte.")),
            Bar("valuation", "Bewertung",
                Ranked("cape", "CAPE", cape, m, v => MarketSignals.N(v, 1), true, "Börsenwert geteilt durch die Gewinne aus zehn Jahren. Teure Märkte können lange teuer bleiben; schwächere Jahre folgten früher erst auf lange Sicht."),
                Ranked("buffett", "Buffett Indicator", buffett, m, v => MarketSignals.P(v, 0), true, "Wert aller US-Aktien gemessen an der Wirtschaftsleistung."),
                Ranked("premium", "Equity Risk Premium", premium, m, v => MarketSignals.P(v), false, "Was Aktien nach ihren Gewinnen mehr bringen sollten als sichere Staatsanleihen. Je kleiner der Aufschlag, desto weniger lohnt das Risiko.")),
            Bar("stress", "Ruhe an den Börsen",
                Known(known, "vix", "VIX", "Der VIX misst, wie starke Schwankungen Anleger am US-Aktienmarkt erwarten. Über 25 herrscht Unruhe."),
                Spread(m),
                Conditions(series, today),
                Systemic(m)));
    }

    public static (IReadOnlyList<MarketDriver> Drivers, IReadOnlyList<MarketSignal> Signals) Goods(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, IReadOnlyList<MarketSignal> known, DateOnly today) => Build(
        Bar("money", "Dollar und Zinsen",
            Known(known, "dollar", "Dollar", "Rohstoffe werden in Dollar gehandelt. Wird er schwächer, sind sie für alle anderen billiger, und die Nachfrage steigt."),
            Known(known, "real", "Realzins", "Gold und Silber werfen keine Zinsen ab. Bringen sichere Anleihen nach Inflation mehr, werden sie weniger attraktiv.")),
        Bar("demand", "Nachfrage",
            Known(known, "cycle-us", "US-Konjunktur", "Läuft die Wirtschaft, braucht sie mehr Öl, Kupfer und Silber. Im Abschwung sinkt der Verbrauch."),
            China(series, today),
            World(series, today, "Rohstoffe werden weltweit verbraucht. Je mehr Länder wachsen, desto mehr."),
            Industry(series, today, "Fabriken brauchen Energie und Metalle.")),
        Bar("supply", "Angebot und Lager",
            Stock(series, today, "oil", "Crude Oil Stocks", "Öllager in den USA", 3, "Volle Lager drücken den Preis, leere stützen ihn. Ohne die strategische Reserve des Staats."),
            Stock(series, today, "gas", "Natural Gas Storage", "Gaslager in den USA", 5, "Vor dem Winter füllen sich die Lager, danach leeren sie sich. Deshalb zählt der Vergleich mit derselben Woche früherer Jahre."),
            Crops(series, today)),
        Bar("mood", "Stimmung", Positions(series, today)));

    private static (string Id, string Name, Part[] Parts) Bar(string id, string name, params Part[] parts) => (id, name, parts);

    private static (IReadOnlyList<MarketDriver>, IReadOnlyList<MarketSignal>) Build(params (string Id, string Name, Part[] Parts)[] bars) =>
        ([.. bars.Select(b =>
        {
            var there = b.Parts.Select(p => p.Signal?.Scale?.Position).OfType<double>().ToArray();
            return new MarketDriver(b.Id, b.Name, there.Length == 0 ? null : Math.Round(there.Average(), 3), [.. b.Parts.Where(p => p.Signal is not null).Select(p => p.Id)], [.. b.Parts.Where(p => p.Signal is null).Select(p => p.Name)]);
        })], [.. bars.SelectMany(b => b.Parts.Select(p => p.Signal is { } s ? s with { Area = b.Id } : null)).OfType<MarketSignal>()]);

    /// <summary>Dieselbe Kennzahl wie bei Bitcoin, aber mit der Erklärung für diesen Markt und ohne den Rückblick, der nur für Bitcoin gilt.</summary>
    private static Part Known(IReadOnlyList<MarketSignal> known, string id, string name, string why) => new(id, name, known.FirstOrDefault(s => s.Id == id && s.Scale is not null) is { } s ? s with { Why = why, Evidence = null } : null);

    private static Part Of(string id, string name, string title, double? value, Func<double, string> text, Func<double, string> reading, MarketSignals.Limits limits, string why) =>
        new(id, name, value is { } v && double.IsFinite(v) ? new(id, "", title, text(v), reading(v), limits.Tone(v), limits.Scale(v, text), why, null) : null);

    /// <summary>Wie viele Länder ihren Frühindikator in drei Monaten steigen sahen.</summary>
    private static Part World(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today, string why)
    {
        var moves = Countries.Codes.Select(c => Move(series, StoryIds.Oecd(StoryIds.Leading, c), today, 3)).OfType<double>().ToArray();
        var up = moves.Count(v => v > 0);
        return Of("cycle-world", "Weltkonjunktur", "Global Business Cycle", moves.Length < 8 ? null : up * 100d / moves.Length, v => MarketSignals.P(v, 0), _ => $"In {up} von {moves.Length} großen Volkswirtschaften steigt der Frühindikator der OECD.", new(60, 40), why);
    }

    private static Part China(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today) =>
        Of("cycle-china", "China", "Business Cycle (China)", Move(series, StoryIds.Oecd(StoryIds.Leading, "CHN"), today, 3), MarketSignals.Points2,
            v => $"Der Frühindikator der OECD für China ist in drei Monaten {(v < 0 ? "gefallen" : "gestiegen")}.", new(0.1, -0.1), "China verbraucht von vielen Metallen mehr als jedes andere Land. Kühlt die Wirtschaft dort ab, sinkt vor allem die Nachfrage nach Kupfer und Aluminium.");

    private static Part Industry(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today, string why) =>
        Of("industry", "Industrie", "Industrial Production (USA)", (Move(series, RiskIds.Industry, today, 12, relative: true) - 1) * 100, MarketSignals.SignedP,
            v => $"Die US-Industrie stellt {MarketSignals.P(Math.Abs(v))} {(v < 0 ? "weniger" : "mehr")} her als vor einem Jahr.", new(2, 0), why);

    private static Part Spread(RiskMonths m)
    {
        var change = m.Difference(m.Minus(m.Of(RiskIds.Corporate), m.Of(RiskIds.Yield10)), 6);
        return Of("spread", "Kreditaufschlag", "Credit Spread", change.LastOrDefault(), MarketSignals.Points2, v => $"Der Zinsaufschlag für Unternehmen ist in sechs Monaten um {MarketSignals.N(Math.Abs(v), 2)} Punkte {(v < 0 ? "gesunken" : "gestiegen")}.", new(0, 0.5),
            "Verlangen Geldgeber von Unternehmen plötzlich mehr Zinsen, rechnen sie mit Ausfällen. Das meldet Krisen oft früher als die Konjunktur.");
    }

    /// <summary>Der jüngste Wochenwert, nicht das Monatsmittel: Hier zählt der Stand von heute.</summary>
    private static Part Conditions(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today) =>
        Of("conditions", "Finanzlage", "Financial Conditions (NFCI)", series.GetValueOrDefault(RiskIds.Conditions, []).LastOrDefault() is { } last && today.DayNumber - last.Day.DayNumber <= 28 ? (double)last.Value : null, v => MarketSignals.N(v, 2), v => v < 0 ? "Geld und Kredit sind leichter zu haben als im langjährigen Mittel." : "Geld und Kredit sind knapper als im langjährigen Mittel.", new(-0.4, 0),
            "Die Notenbank von Chicago fasst darin über hundert Werte aus Geld-, Anleihe- und Aktienmarkt zusammen.");

    private static Part Systemic(RiskMonths m)
    {
        var values = m.Mean(RiskIds.Stress);
        return Of("systemic", "Finanzstress", "CISS (USA)", m.Rank(values, 120).LastOrDefault() * 100, v => "Rang " + MarketSignals.P(v, 0), v => $"Der Stress im US-Finanzsystem ist höher als in {MarketSignals.P(v, 0)} aller Monate seit 1980.", new(50, 80),
            "Stressindex der Europäischen Zentralbank. Er steigt vor allem, wenn Aktien, Anleihen, Banken und Währungen zugleich schwanken.");
    }

    /// <param name="cheapWhenLow">Bei der Risikoprämie heißt hoch günstig.</param>
    private static Part Ranked(string id, string title, double?[] values, RiskMonths m, Func<double, string> level, bool cheapWhenLow, string why)
    {
        var (now, rank) = (values.LastOrDefault(), m.Rank(values).LastOrDefault() * 100);
        var limits = cheapWhenLow ? new MarketSignals.Limits(33, 67) : new(67, 33);
        if (now is not { } v || rank is not { } r) return new(id, title, null);
        var dearer = cheapWhenLow ? r : 100 - r;
        return new(id, title, new(id, "", title, level(v), $"US-Aktien sind teurer als in {MarketSignals.P(dearer, 0)} aller früheren Monate.", limits.Tone(r), limits.Scale(r, x => "Rang " + MarketSignals.P(x, 0)), why, null));
    }

    private static Part Stock(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today, string asset, string title, string name, double limit, string why) =>
        Of("stock-" + asset, name, title, StockLevels.Weekly(series.GetValueOrDefault(StoryIds.Stocks(asset)!, []), today)?.Percent, MarketSignals.SignedP,
            v => $"{name}: {MarketSignals.P(Math.Abs(v))} {(v < 0 ? "weniger" : "mehr")} als im Schnitt der letzten fünf Jahre zu dieser Jahreszeit.", new(-limit, limit), why);

    private static Part Crops(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today)
    {
        var levels = new[] { "wheat", "corn", "soy" }.Select(c => StockLevels.Yearly(series.GetValueOrDefault(StoryIds.Reserves(c), []), today)?.Percent).ToArray();
        return Of("stock-crops", "Getreidevorräte", "Stocks-to-Use (Weizen, Mais, Soja)", levels.Any(l => l is null) ? null : levels.Average(), MarketSignals.SignedP,
            v => $"Die Vorräte an Weizen, Mais und Sojabohnen reichen weltweit {MarketSignals.P(Math.Abs(v))} {(v < 0 ? "kürzer" : "länger")} als im Schnitt der letzten zehn Ernten.", new(-5, 5),
            "Vorrat am Ende des Erntejahrs gemessen am Verbrauch, geschätzt vom US-Landwirtschaftsministerium. Sind die Vorräte klein, treibt schon eine schlechte Ernte die Preise.");
    }

    private static Part Positions(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today)
    {
        // Veröffentlicht wird drei Tage nach dem Stichtag; älter als vier Wochen ist der Stand nicht mehr aktuell.
        var ranks = AssetCatalog.Commodities.Select(a => series.GetValueOrDefault(FactorIds.Positions(a.Id), [])).Where(p => p.Count > 0 && today.DayNumber - p[^1].Day.DayNumber <= 28)
            .Select(p => FactorMath.PositionIndex([.. p.Select(x => new FactorPoint(x.Day, (double)x.Value))]).LastOrDefault().Value as double?).OfType<double>().Order().ToArray();
        return Of("cot", "Spekulanten", "COT Index", ranks.Length < 5 ? null : ranks[ranks.Length / 2], v => MarketSignals.N(v), v => $"Spekulanten setzen beim mittleren Rohstoff auf Stufe {MarketSignals.N(v)} von 100 auf steigende Preise (100: so stark wie nie in drei Jahren).", new(25, 75),
            "Wird meist umgekehrt gelesen: Haben fast alle schon gekauft, fehlen neue Käufer. Halten sich viele zurück, ist Luft nach oben.");
    }

    /// <summary>Veränderung eines Monatswerts über einige Monate; <c>null</c>, wenn der letzte Wert zu alt ist.</summary>
    private static double? Move(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, string id, DateOnly today, int months, bool relative = false)
    {
        var points = series.GetValueOrDefault(id, []);
        if (points.Count == 0 || points[^1].Day < today.AddMonths(-MonthGrid.Stale - 2)) return null;
        var then = points[^1].Day.AddMonths(-months);
        return points.FirstOrDefault(p => p.Day == then) is not { Value: > 0 } before ? null : relative ? (double)(points[^1].Value / before.Value) : (double)(points[^1].Value - before.Value);
    }
}
