using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Kurs gemessen am eigenen Schnitt von 200 Wochen: im günstigsten Viertel seiner Geschichte, dazwischen oder im teuersten.</summary>
public enum MarketMood { Cheap, Usual, Far }

/// <summary>Spanne für ein Jahr aus der Kursprognose, 0,1 = 10 % höher.</summary>
/// <param name="Up">Chance, dass der Kurs dann höher steht.</param>
public sealed record YearRange(double Low, double High, double Up);

/// <summary>Einordnung einer Klasse. Sie ändert weder Stufe noch Sparbetrag, weil Warten auf bessere Kurse gemessen nicht half.</summary>
/// <param name="ToAverage">Abstand zum Schnitt von 200 Wochen, 0,2 = 20 % darüber.</param>
/// <param name="FromHigh">Abstand zum höchsten Stand, −0,1 = 10 % darunter.</param>
/// <param name="Year"><c>null</c>, solange sich die Prognose für diesen Zeitraum nicht bewährt hat oder noch gerechnet wird.</param>
/// <param name="Rate">Bei Anleihen und Tagesgeld der letzte bekannte Zins in Prozent.</param>
public sealed record MarketNote(MoneyKind Kind, MarketMood? Mood, double? ToAverage, double? FromHigh, YearRange? Year, double? Rate = null);

public static class MarketNotes
{
    private const int Weeks = 200, LeastWeeks = 150;

    /// <param name="points">Tageskurse, nach Tag sortiert.</param>
    /// <returns><c>null</c> ohne genug Geschichte.</returns>
    public static MarketNote? Of(MoneyKind kind, IReadOnlyList<SeriesPoint> points, YearRange? year)
    {
        var weekly = new List<double>();
        var day = DateOnly.MaxValue;
        // Rückwärts, damit der letzte Kurs immer dabei ist.
        for (var i = points.Count - 1; i >= 0; i--)
        {
            if (points[i].Value <= 0 || points[i].Day > day) continue;
            weekly.Add((double)points[i].Value);
            day = points[i].Day.AddDays(-7);
        }

        weekly.Reverse();
        if (weekly.Count < Weeks + LeastWeeks) return null;
        var (sum, distances) = (weekly.Take(Weeks).Sum(), new List<double>());
        for (var i = Weeks - 1; i < weekly.Count; i++)
        {
            if (i >= Weeks) sum += weekly[i] - weekly[i - Weeks];
            distances.Add(weekly[i] / (sum / Weeks) - 1);
        }

        var now = distances[^1];
        var below = distances.Count(d => d < now) / (double)distances.Count;
        return new(kind, below < 0.25 ? MarketMood.Cheap : below >= 0.75 ? MarketMood.Far : MarketMood.Usual, now, weekly[^1] / (double)points.Max(p => p.Value) - 1, year);
    }
}

/// <summary>Liest fertige Prognosen, ohne je eine Rechnung anzustoßen oder auf sie zu warten.</summary>
public sealed class MarketOutlooks(AssetForecastCache assets, ForecastCache coins)
{
    private const int YearMonths = 12, YearDays = 365;
    /// <summary>Wie bei Aktien und Rohstoffen: Nur wenn der 80-%-Bereich früher ungefähr so oft hielt.</summary>
    private const double LeastInside = 0.72, MostInside = 0.88;

    public YearRange? Of(AssetClass kind, string id) =>
        assets.Known.GetValueOrDefault(kind)?.Views.GetValueOrDefault(id)?.Outlook.Horizons.FirstOrDefault(h => h.Months == YearMonths)?.Range is { } r ? new(r.Low, r.High, r.Up) : null;

    /// <summary>Die Mischung mit dem Zyklus, wenn sie sich für ein Jahr bewährt hat, sonst die Rechnung ohne ihn.</summary>
    public YearRange? Bitcoin()
    {
        if (coins.Of("BTC").Last?.Outlook is not { Price: > 0 } outlook) return null;
        foreach (var id in new[] { OutlookModel.Mix, OutlookModel.Walk })
            if (outlook.Models.FirstOrDefault(m => m.Id == id) is { } model && model.Bands.P10.Count > YearDays && model.Horizons.FirstOrDefault(h => h.Days == YearDays) is { Checks: > 0, Inside80: >= LeastInside and <= MostInside } h)
                return new(model.Bands.P10[YearDays] / outlook.Price - 1, model.Bands.P90[YearDays] / outlook.Price - 1, h.UpShare);
        return null;
    }
}
