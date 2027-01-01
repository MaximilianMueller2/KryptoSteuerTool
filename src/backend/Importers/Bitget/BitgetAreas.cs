using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>Eine Buchung aus Spot oder Futures: aus der Datei mit dem Kontostand davor und danach, aus dem Abruf nur mit ihrer Änderung.</summary>
/// <param name="Raw">Rohzeile; <c>null</c>, wenn die Buchung aus einer anderen Quelle stammt.</param>
/// <param name="Stated">Die Quelle nennt den Kontostand. Sonst sind <paramref name="Before"/> und <paramref name="After"/> nur als Änderung zu lesen.</param>
/// <param name="Internal">Umbuchung zwischen den Bereichen: positiv, wenn sie hier ankommt; sonst 0.</param>
internal sealed record BitgetStep(Guid? Raw, string Id, string Coin, bool Futures, decimal Before, decimal After, decimal Internal, bool Stated = true)
{
    public decimal Change => After - Before;

    /// <summary>Buchung ohne bekannten Kontostand.</summary>
    public static BitgetStep Known(string id, string coin, bool futures, decimal change, decimal transferred = 0m, Guid? raw = null) =>
        new(raw, id, coin, futures, 0m, change, transferred, Stated: false);
}

/// <summary>
/// Spot und Futures sind bei Bitget getrennte Guthaben, und jeder Export nennt nur seinen Teil. Für Coins, die in Futures lagen, liest die App beide Kontostände
/// nebeneinander: Was den Spot-Bereich verlässt, ist unterwegs, bis es im Futures-Bereich ankommt. So zeigt sich, was schon vor dem Export dort lag und was dort
/// verschwand, ohne dass eine Buchung es nennt. Buchungen, die nur der Abruf kennt, stehen an ihrer Stelle dazwischen: Jede Buchung ist nur einmal gespeichert,
/// und ohne die des Abrufs sähe die Datei löchrig aus.
/// </summary>
internal static class BitgetAreas
{
    /// <summary>So lange dürfen die beiden Zeilen einer Umbuchung auseinanderliegen.</summary>
    private static readonly TimeSpan SameTransfer = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Innerhalb dieser Zeit verrät die Nummer die Reihenfolge nicht sicher (gleichzeitige Ausführungen, Uhrzeit des Abrufs). Was sich so schnell wieder ausgleicht, ist keine Lücke.
    /// </summary>
    private static readonly TimeSpan SameMoment = TimeSpan.FromSeconds(10);

    /// <summary>Darunter ist es Rundung, kein Bestand.</summary>
    private const decimal Dust = 0.01m;

    private sealed class Area
    {
        public decimal Balance;
        public Guid? Last;

        /// <summary>Buchungen ohne Kontostand seit der letzten Zeile der Datei.</summary>
        public int Known;

        /// <summary>Abweichung, die sich noch ausgleichen kann.</summary>
        public Gap? Open;
    }

    private sealed record Gap(BitgetStep Step, Guid? Previous, decimal Amount);

    /// <param name="rounding">Um so viel kann eine Buchung des Abrufs von der Datei abweichen, weil er weniger Nachkommastellen nennt.</param>
    public static IReadOnlyList<CoinOpening> Walk(string coin, IEnumerable<BitgetStep> steps, bool isDollar, decimal rounding = 0m)
    {
        var (spot, futures) = (new Area(), new Area());
        var dust = isDollar ? Dust : 0.000001m;
        var result = new List<CoinOpening>();
        // Positiv: hat einen Bereich verlassen und ist noch nicht angekommen. Negativ: kam an, ohne dass bekannt ist, woher.
        var transit = 0m;
        BitgetStep? came = null;
        // Seit der Ankunft kam eine Zeile aus Spot: Erst sie zeigt, ob der Betrag dort wirklich fehlt.
        var checkedSpot = false;
        Guid? left = null;

        void Add(Guid raw, decimal quantity, OpeningOrigin origin, Guid? previous) => result.Add(new(raw, coin, quantity, origin, previous, AllAreas: true));

        void Move(decimal amount, BitgetStep step)
        {
            var before = transit;
            transit += amount;
            if (transit < -dust && before >= -dust) (came, checkedSpot) = (step, false);
            if (transit > dust && before <= dust && step.Raw is { } raw) left = raw;
        }

        // Eine Abweichung, die sich nicht von selbst ausglich.
        void Close(Area area)
        {
            if (area.Open is not { } gap) return;
            area.Open = null;
            var (step, previous, amount) = gap;
            if (amount > dust)
            {
                var back = Math.Clamp(transit, 0m, amount);
                transit -= back;
                if (amount - back > dust) Add(step.Raw!.Value, amount - back, step.Futures ? OpeningOrigin.FuturesWallet : OpeningOrigin.MissingRows, previous);
            }
            else if (amount < -dust && step.Futures && isDollar) Add(step.Raw!.Value, amount, OpeningOrigin.FuturesLost, previous);
            else if (amount < -dust) Move(-amount, step);
        }

        void CloseBefore(BitgetStep? step)
        {
            foreach (var area in new[] { spot, futures })
                if (area.Open is { } gap && (step is null || !Near(gap.Step, step) && !(gap.Amount < 0 && area == futures && isDollar))) Close(area);
        }

        // In derselben Sekunde stimmt die Reihenfolge der Nummern nicht immer: Dann kommt zuerst die Zeile, die an den Kontostand anschließt.
        static List<BitgetStep> Chained(List<BitgetStep> steps)
        {
            var balance = new decimal?[2];
            for (var i = 0; i < steps.Count; i++)
            {
                var area = steps[i].Futures ? 1 : 0;
                var expected = balance[area];
                if (steps[i].Stated && expected is not null && !Fits(steps[i]))
                    for (var j = i + 1; j < steps.Count && Near(steps[i], steps[j]); j++)
                        if (steps[j] is { Stated: true } other && other.Futures == steps[i].Futures && Fits(other))
                        {
                            steps.RemoveAt(j);
                            steps.Insert(i, other);
                            break;
                        }

                balance[area] = steps[i].Stated ? steps[i].After : balance[area] + steps[i].Change;
                bool Fits(BitgetStep s) => Math.Abs(s.Before - expected!.Value) <= 0.000001m;
            }

            return steps;
        }

        static bool Near(BitgetStep a, BitgetStep b) => BitgetOrderId.TimeOf(b.Id) - BitgetOrderId.TimeOf(a.Id) <= SameMoment;

        // Was vor der ersten Zeile lag, abzüglich dessen, was andere Buchungen davor belegen. Sie erklären höchstens alles, nie mehr.
        void First(Area area, BitgetStep s)
        {
            CloseBefore(null);
            var known = area.Balance;
            if (!s.Futures)
            {
                var before = s.Before - Math.Clamp(known, 0m, Math.Max(0m, s.Before));
                if (before > dust)
                {
                    var back = Math.Clamp(transit, 0m, before);
                    transit -= back;
                    if (before - back > dust) Add(s.Raw!.Value, before - back, OpeningOrigin.BeforeExport, null);
                }
                else if (before < -dust) Move(-before, s);
                return;
            }

            // Erst jetzt ist der Futures-Bereich bekannt: Was dorthin ging, muss da sein. Der Rest ging dort vorher verloren oder kam dort dazu.
            // Unterwegs bleibt nur, was erst mit dieser Zeile ankommt.
            var pending = transit < 0 ? transit : Math.Clamp(s.Internal, 0m, transit);
            var unexplained = s.Before - (transit - pending);
            transit = pending;
            unexplained -= unexplained > 0 ? Math.Clamp(known, 0m, unexplained) : Math.Clamp(known, unexplained, 0m);
            if (unexplained > dust) Add(s.Raw!.Value, unexplained, OpeningOrigin.FuturesWallet, null);
            else if (unexplained < -dust && isDollar) Add(s.Raw!.Value, unexplained, OpeningOrigin.FuturesLost, left);
            else if (unexplained < -dust) transit -= unexplained;
        }

        var ordered = steps.OrderBy(s => s.Id.Length).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();
        // Nach der letzten Zeile der Dateien fehlt jeder Kontostand zum Vergleichen; nur das Gegenstück einer Umbuchung gehört noch dazu.
        var end = ordered.FindLast(s => s.Stated) is { } last ? BitgetOrderId.TimeOf(last.Id) + SameTransfer : null;
        foreach (var s in Chained(ordered.Where(s => s.Stated || !(BitgetOrderId.TimeOf(s.Id) > end)).ToList()))
        {
            CloseBefore(s);
            if (transit < -dust && came is { Raw: { } arrived } && BitgetOrderId.TimeOf(s.Id) - BitgetOrderId.TimeOf(came.Id) > SameTransfer && (!came.Futures || spot.Last is null || checkedSpot))
            {
                Add(arrived, -transit, OpeningOrigin.OtherArea, null);
                transit = 0m;
            }

            var area = s.Futures ? futures : spot;
            if (!s.Stated)
            {
                if (s.Internal != 0) Move(-s.Internal, s);
                area.Balance += s.Change;
                area.Known++;
                continue;
            }

            if (area.Last is null) First(area, s);
            else
            {
                var gap = s.Before - area.Balance;
                if (!s.Futures && transit < -dust && gap < -dust)
                {
                    // In Futures kam etwas an, und in Spot fehlt es: dieselbe Umbuchung, auch ohne ihre Zeile in Spot.
                    var moved = Math.Min(-gap, -transit);
                    transit += moved;
                    gap += moved;
                }

                if (area.Open is { } open && Math.Abs(open.Amount + gap) <= dust) area.Open = null;
                else if (area.Open is { } near && Near(near.Step, s)) area.Open = near with { Amount = near.Amount + gap };
                else if (Math.Abs(gap) > dust + area.Known * rounding) {
                    Close(area);
                    area.Open = new Gap(s, area.Last, gap);
                }
            }

            if (!s.Futures) checkedSpot = true;

            if (s.Internal != 0) Move(-s.Internal, s);
            area.Balance = s.After;
            area.Last = s.Raw;
            area.Known = 0;
        }

        CloseBefore(null);
        // Seit der Ankunft nennt Spot keinen Kontostand mehr. Die Umbuchung kennt nur der Abruf: Lag so viel in Spot, kam es von dort.
        if (came is { Stated: false, Futures: true } && !checkedSpot) transit += Math.Clamp(spot.Balance, 0m, Math.Max(0m, -transit));
        if (transit < -dust && came is { Raw: { } origin }) Add(origin, -transit, OpeningOrigin.OtherArea, null);
        return result;
    }
}
