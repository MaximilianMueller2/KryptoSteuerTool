using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Klare Ja/Nein-Signale für Boden und Top des Zyklus und was früher auf sie folgte.</summary>
public class ClearSignalTests
{
    private static readonly DateOnly Start = new(2010, 7, 18);
    private const int Days = 6000;

    /// <summary>Tag, ab dem der heutige Stand gilt; davor liegt alles im gewöhnlichen Bereich.</summary>
    private const int Recent = Days - 20;

    private static int At(int year) => new DateOnly(year, 1, 1).DayNumber - Start.DayNumber;
    private static double[] Closes(Func<int, double>? price = null) => [.. Enumerable.Range(0, Days).Select(price ?? (i => 100 * Math.Exp(i / 1000.0)))];
    private static IReadOnlyList<SeriesPoint> Line(Func<int, double> value, int days = Days) => [.. Enumerable.Range(0, days).Select(i => new SeriesPoint(Start.AddDays(i), (decimal)value(i)))];

    /// <summary>Gewöhnliche Schwankung ohne Extremwerte am Ende.</summary>
    private static double Calm(int i, double low, double high) => low + (high - low) * (0.5 + 0.5 * Math.Sin(i / 50.0));

    private static Dictionary<string, IReadOnlyList<SeriesPoint>> World(double mvrv = 1.8, double puell = 1.2, double sopr = 2, double exhaustion = 0.05, double rhodl = 5) => new()
    {
        [MarketIds.Mvrv] = Line(i => i < Recent ? Calm(i, 1.5, 2.2) : mvrv),
        [MarketIds.Puell] = Line(i => i < Recent ? Calm(i, 0.8, 1.6) : puell),
        [MarketIds.HolderSopr] = Line(i => i < Recent ? Calm(i, 1.5, 3) : sopr),
        [MarketIds.SellerExhaustion] = Line(i => i < Recent ? Calm(i, 0.03, 0.08) : exhaustion),
        [MarketIds.Rhodl] = Line(i => i < Recent ? Calm(i, 2, 9) : rhodl),
        [MarketIds.Rotation] = Line(i => Calm(i, -20, 20)),
    };

    private static ClearSignal Of(SignalsView view, string id) => view.Signals.Single(s => s.Id == id);

    [Fact]
    public void Ruhiger_Markt_loest_nichts_aus()
    {
        var view = ClearSignals.Calculate(Closes(), Start, World())!;

        view.Signals.Should().HaveCount(9).And.OnlyContain(s => s.Active == false);
        view.Signals.Count(s => s.Kind == SignalKind.Bottom).Should().Be(5);
        view.Signals.Count(s => s.Kind == SignalKind.Top).Should().Be(3);
        ClearSignals.Score(Closes(), Start, World())[^1].Should().Be(0);
    }

    [Fact]
    public void Tiefe_Werte_loesen_Boden_Signale_aus()
    {
        var world = World(mvrv: 0.9, puell: 0.4, sopr: 0.8, exhaustion: 0.01);
        var view = ClearSignals.Calculate(Closes(), Start, world)!;

        view.Signals.Where(s => s.Active == true).Select(s => s.Id).Should().BeEquivalentTo(ClearSignals.RealizedPrice, ClearSignals.PuellLow, ClearSignals.HolderSopr, ClearSignals.SellerExhaustion);
        Of(view, ClearSignals.PuellLow).Since.Should().Be(Start.AddDays(Recent + 1), "Werte aus der Blockchain gelten erst am Tag danach");
        ClearSignals.Score(Closes(), Start, world)[^1].Should().Be(2, "zwei Boden-Signale zählen einen Schritt");

        var cheap = Closes(i => i < Recent ? 1000 + i : 500);
        Of(ClearSignals.Calculate(cheap, Start, World())!, ClearSignals.LongAverage).Active.Should().BeTrue();
    }

    [Fact]
    public void Hohe_Werte_loesen_Top_Signale_aus()
    {
        var world = World(puell: 4, rhodl: 40);
        ClearSignals.Calculate(Closes(), Start, world)!.Signals.Where(s => s.Active == true).Select(s => s.Id).Should().BeEquivalentTo(ClearSignals.PuellHigh, ClearSignals.Rhodl);
        ClearSignals.Score(Closes(), Start, world)[^1].Should().Be(-2);
    }

    [Fact]
    public void Trendbruch_zaehlt_nur_nach_Ueberhitzung()
    {
        var falling = Closes(i => i < Recent ? 1000 + i : 5000);
        Of(ClearSignals.Calculate(falling, Start, World())!, ClearSignals.TrendBreak).Active.Should().BeFalse();

        var world = World();
        world[MarketIds.Mvrv] = Line(i => i is > Days - 100 and < Days - 60 ? 4 : Calm(i, 1.5, 2.2));
        Of(ClearSignals.Calculate(falling, Start, world)!, ClearSignals.TrendBreak).Active.Should().BeTrue();
        Of(ClearSignals.Calculate(Closes(), Start, world)!, ClearSignals.TrendBreak).Active.Should().BeFalse("solange der Kurs über dem Schnitt liegt, ist der Trend heil");
    }

    [Fact]
    public void Bilanz_zaehlt_getrennte_Phasen_je_Zeitabschnitt()
    {
        // Zwei Phasen vor 2019, davon steigt der Kurs nur nach der zweiten; eine danach.
        int[] phases = [At(2014), At(2016), At(2021)];
        var world = World();
        world[MarketIds.Puell] = Line(i => phases.Any(p => i >= p && i < p + 40) ? 0.4 : 1.2);
        var closes = Closes(i => i < At(2014) + 200 ? 200 : i < At(2016) + 200 ? 100 : i < At(2021) + 200 ? 300 : 900);
        var signal = Of(ClearSignals.Calculate(closes, Start, world)!, ClearSignals.PuellLow);

        signal.Eras.Select(e => e.Phases).Should().Equal(2, 1);
        signal.Eras[0].UpShare.Should().BeApproximately(0.5, 0.02);
        signal.Eras[1].UpShare.Should().Be(1);
        signal.Eras[1].Change.Should().BeApproximately(2, 0.01);
        signal.Last.Should().Be(Start.AddDays(At(2021) + 40));
        signal.Since.Should().BeNull();
    }

    [Fact]
    public void Verlaesslich_heisst_in_beiden_Zeitabschnitten_besser_als_ueblich()
    {
        SignalEra Era(double up, double usual, int phases = 2) => new(2012, phases, up, 0.5, usual);
        ClearSignals.Holds(SignalKind.Bottom, [Era(0.95, 0.77), Era(1, 0.63)]).Should().BeTrue();
        ClearSignals.Holds(SignalKind.Bottom, [Era(0.95, 0.77), Era(0.6, 0.63)]).Should().BeFalse();
        ClearSignals.Holds(SignalKind.Top, [Era(0.1, 0.77), Era(0, 0.63, 1)]).Should().BeTrue();
        ClearSignals.Holds(SignalKind.Watch, [Era(0.98, 0.77), Era(0.1, 0.63)]).Should().BeFalse();
        ClearSignals.Holds(SignalKind.Bottom, [Era(0.95, 0.77), Era(0, 0.63, 0)]).Should().BeFalse("ohne Fall gibt es keinen Beleg");
    }

    [Fact]
    public void Rotation_wird_gezeigt_aber_nicht_eingerechnet()
    {
        var world = World();
        world[MarketIds.Rotation] = Line(i => i < Recent ? Calm(i, -20, 20) : 90);
        var rotation = Of(ClearSignals.Calculate(Closes(), Start, world)!, ClearSignals.Rotation);

        (rotation.Kind, rotation.Active).Should().Be((SignalKind.Watch, true));
        ClearSignals.Score(Closes(), Start, world)[^1].Should().Be(0);
    }

    [Fact]
    public void Fehlende_Reihe_gilt_als_unbekannt_nicht_als_nein()
    {
        var world = World(mvrv: 0.9);
        world.Remove(MarketIds.Puell);
        var view = ClearSignals.Calculate(Closes(), Start, world)!;

        Of(view, ClearSignals.PuellLow).Active.Should().BeNull();
        Of(view, ClearSignals.RealizedPrice).Active.Should().BeTrue();
        ClearSignals.Score(Closes(), Start, world)[^1].Should().Be(double.NaN);
        ClearSignals.Calculate(Closes()[..900], Start, World()).Should().BeNull("nach zweieinhalb Jahren gibt es noch keinen vollen Zyklus");
    }

    [Fact]
    public void Frueherer_Tag_kennt_nichts_was_danach_kam()
    {
        const int then = 4500;
        var world = World(mvrv: 0.9, puell: 0.4);
        var full = ClearSignals.Score(Closes(), Start, world);
        var cut = ClearSignals.Score(Closes()[..then], Start, world.ToDictionary(w => w.Key, w => (IReadOnlyList<SeriesPoint>)[.. w.Value.Take(then)]));

        full[..then].Should().Equal(cut, (a, b) => a.Equals(b));
    }
}
