using System.Text.Json.Serialization;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Bitcoins großer Trend aus Sicht der Altcoins.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TrendPhase>))]
public enum TrendPhase
{
    /// <summary>Am Hoch des Anstiegs oder höchstens 15 % darunter.</summary>
    Rise,
    /// <summary>Mindestens 15 % unter dem Hoch, bis es überboten ist.</summary>
    Correction,
    /// <summary>Einmal mindestens 45 % unter dem Hoch, bis sich der Kurs vom Tief um die Hälfte erholt hat.</summary>
    Bear,
}

/// <summary>Verfolgt die Phase Tag für Tag; sie hängt immer nur von früheren Kursen ab. Alle Kurse logarithmisch.</summary>
public struct PhaseTracker
{
    public const double Pullback = 0.15, Crash = 0.45, Recovery = 0.5;
    private static readonly double Dip = Math.Log(1 - Pullback), Fall = Math.Log(1 - Crash), Up = Math.Log(1 + Recovery);

    private double _low;
    private bool _started;

    public TrendPhase Now { get; private set; }

    /// <summary>Hoch des laufenden Anstiegs; im Bärenmarkt das Hoch davor.</summary>
    public double High { get; private set; }

    /// <summary>Tag dieses Hochs, gezählt nach Aufrufen.</summary>
    public int HighAt { get; private set; }
    private int _day;

    public void Add(double log)
    {
        if (!_started) (High, _low, _started) = (log, log, true);
        if (Now == TrendPhase.Bear)
        {
            _low = Math.Min(_low, log);
            if (log >= _low + Up) (Now, High, HighAt) = (TrendPhase.Rise, log, _day);
        }
        else if (log >= High) (Now, High, HighAt) = (TrendPhase.Rise, log, _day);
        else if (log <= High + Fall) (Now, _low) = (TrendPhase.Bear, log);
        else if (log <= High + Dip) Now = TrendPhase.Correction;
        _day++;
    }

    public static PhaseTracker[] Along(IReadOnlyList<double> logs)
    {
        var tracker = new PhaseTracker();
        var result = new PhaseTracker[logs.Count];
        for (var i = 0; i < logs.Count; i++)
        {
            tracker.Add(logs[i]);
            result[i] = tracker;
        }

        return result;
    }
}

/// <summary>Kursreihe eines Coins, logarithmisch.</summary>
public sealed record PeerSeries(DateOnly Start, double[] Logs);
