namespace KryptoSteuer.Application.Charting;

/// <summary>Einzelnes Signal ohne eigenes Ziel: Kerzenmuster, Test einer Unterstützung, Kreuzung zweier Durchschnitte.</summary>
/// <param name="Up"><c>null</c> bei Mustern, die nur Unentschlossenheit zeigen.</param>
/// <param name="First">Erste beteiligte Kerze.</param>
/// <param name="At">Letzte beteiligte Kerze; mit ihrem Schluss ist das Signal bekannt.</param>
public sealed record ChartSignal(PatternId Id, bool? Up, int First, int At);

/// <summary>
/// Kerzenmuster nach dem Lehrbuch. Kryptobörsen schließen nie, deshalb gibt es fast keine Kurslücken; wo das Lehrbuch eine Lücke verlangt, genügt hier der gleiche Kurs.
/// Umkehrmuster zählen nur nach einer passenden Bewegung davor.
/// </summary>
public static class CandleSignals
{
    /// <summary>So stark muss sich der Kurs in den fünf Kerzen davor bewegt haben, in durchschnittlichen Schwankungen.</summary>
    private const double Before = 1.5;

    public static IReadOnlyList<ChartSignal> Find(Series s)
    {
        var result = new List<ChartSignal>();
        for (var i = 20; i < s.Count; i++)
        {
            double body = Body(i), range = s.High[i] - s.Low[i], atr = s.Atr[i - 1];
            double upper = s.High[i] - Math.Max(s.Open[i], s.Close[i]), lower = Math.Min(s.Open[i], s.Close[i]) - s.Low[i];
            bool fell = Moved(i, -1), rose = Moved(i, 1);
            void Add(PatternId id, bool? up, int candles = 1) => result.Add(new(id, up, i - candles + 1, i));

            if (Three(i, 1) && Moved(i - 2, -1)) Add(PatternId.ThreeWhiteSoldiers, true, 3);
            else if (Three(i, -1) && Moved(i - 2, 1)) Add(PatternId.ThreeBlackCrows, false, 3);
            else if (Star(i, 1) && Moved(i - 2, -1)) Add(PatternId.MorningStar, true, 3);
            else if (Star(i, -1) && Moved(i - 2, 1)) Add(PatternId.EveningStar, false, 3);
            else if (Engulfs(i, 1) && fell) Add(PatternId.BullishEngulfing, true, 2);
            else if (Engulfs(i, -1) && rose) Add(PatternId.BearishEngulfing, false, 2);
            else if (range >= 0.8 * atr && body >= 0.05 * range && lower >= 2 * body && upper <= 0.1 * range && (fell || rose)) Add(fell ? PatternId.Hammer : PatternId.HangingMan, fell);
            else if (range >= 0.8 * atr && body >= 0.05 * range && upper >= 2 * body && lower <= 0.1 * range && (fell || rose)) Add(fell ? PatternId.InvertedHammer : PatternId.ShootingStar, fell);
            else if (range >= 0.8 * atr && body < 0.05 * range) Add(PatternId.Doji, null);
            else if (range >= 0.8 * atr && body <= 0.3 * range && Math.Abs(upper - lower) <= 0.2 * range) Add(PatternId.SpinningTop, null);
        }

        return result;

        double Body(int i) => Math.Abs(s.Close[i] - s.Open[i]);
        int Way(int i) => Math.Sign(s.Close[i] - s.Open[i]);
        // Bewegung bis vor die erste Kerze des Musters.
        bool Moved(int first, int sign) => sign * (s.Close[first - 1] - s.Close[first - 6]) >= Before * s.Atr[first - 1];

        bool Engulfs(int i, int sign) => Way(i) == sign && Way(i - 1) == -sign && Body(i) > Body(i - 1) && Body(i) >= 0.6 * s.Atr[i - 1]
            && sign * (s.Open[i] - s.Close[i - 1]) <= 0.02 * s.Atr[i - 1] && sign * (s.Close[i] - s.Open[i - 1]) > 0;

        bool Star(int i, int sign) => Way(i - 2) == -sign && Way(i) == sign && Body(i - 2) >= 0.7 * s.Atr[i - 3] && Body(i - 1) <= 0.35 * Body(i - 2)
            && Body(i) >= 0.5 * Body(i - 2) && sign * (s.Close[i] - (s.Open[i - 2] + s.Close[i - 2]) / 2) > 0;

        bool Three(int i, int sign)
        {
            for (var j = i - 2; j <= i; j++)
            {
                var wick = sign > 0 ? s.High[j] - s.Close[j] : s.Close[j] - s.Low[j];
                if (Way(j) != sign || Body(j) < 0.5 * s.Atr[i - 3] || wick > 0.35 * Body(j)) return false;
                if (j > i - 2 && sign * (s.Close[j] - s.Close[j - 1]) <= 0) return false;
            }

            return true;
        }
    }

    /// <summary>Golden Cross und Death Cross: Der 50er-Durchschnitt kreuzt den 200er.</summary>
    public static IEnumerable<ChartSignal> Crosses(Series s)
    {
        double[] fast = Mean(50), slow = Mean(200);
        for (var i = 200; i < s.Count; i++)
        {
            if (fast[i] > slow[i] && fast[i - 1] <= slow[i - 1]) yield return new(PatternId.GoldenCross, true, i, i);
            if (fast[i] < slow[i] && fast[i - 1] >= slow[i - 1]) yield return new(PatternId.DeathCross, false, i, i);
        }

        double[] Mean(int length)
        {
            var result = new double[s.Count];
            double sum = 0;
            for (var i = 0; i < s.Count; i++)
            {
                sum += s.Candles[i].Close - (i >= length ? s.Candles[i - length].Close : 0);
                result[i] = sum / Math.Min(i + 1, length);
            }

            return result;
        }
    }
}
