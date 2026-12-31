using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>Eine Zeile aus Spot oder Futures mit dem Kontostand davor und danach.</summary>
/// <param name="Internal">Umbuchung zwischen den Bereichen: positiv, wenn sie hier ankommt; sonst 0.</param>
internal sealed record BitgetStep(Guid Raw, string Id, string Coin, bool Futures, decimal Before, decimal After, decimal Internal);

/// <summary>
/// Spot und Futures sind bei Bitget getrennte Guthaben, und jeder Export nennt nur seinen Teil. Für Coins, die in Futures lagen, liest die App beide Kontostände
/// nebeneinander: Was den Spot-Bereich verlässt, ist unterwegs, bis es im Futures-Bereich ankommt. So zeigt sich, was schon vor dem Export dort lag und was dort
/// verschwand, ohne dass eine Buchung es nennt.
/// </summary>
internal static class BitgetAreas
{
    /// <summary>So lange dürfen die beiden Zeilen einer Umbuchung auseinanderliegen.</summary>
    private static readonly TimeSpan SameTransfer = TimeSpan.FromMinutes(1);

    /// <summary>Darunter ist es Rundung, kein Bestand.</summary>
    private const decimal Dust = 0.01m;

    private sealed class Area
    {
        public decimal Balance;
        public Guid? Last;
    }

    public static IEnumerable<CoinOpening> Walk(string coin, IEnumerable<BitgetStep> steps, bool isDollar)
    {
        var (spot, futures) = (new Area(), new Area());
        var dust = isDollar ? Dust : 0.000001m;
        // Positiv: hat einen Bereich verlassen und ist noch nicht angekommen. Negativ: kam an, ohne dass bekannt ist, woher.
        var transit = 0m;
        BitgetStep? came = null;
        Guid? left = null;

        CoinOpening Open(Guid raw, decimal quantity, OpeningOrigin origin, Guid? previous) => new(raw, coin, quantity, origin, previous, AllAreas: true);

        void Move(decimal amount, BitgetStep step)
        {
            var before = transit;
            transit += amount;
            if (transit < -dust && before >= -dust) came = step;
            if (transit > dust && before <= dust) left = step.Raw;
        }

        foreach (var s in steps.OrderBy(s => s.Id.Length).ThenBy(s => s.Id, StringComparer.Ordinal))
        {
            if (transit < -dust && came is not null && BitgetOrderId.TimeOf(s.Id) - BitgetOrderId.TimeOf(came.Id) > SameTransfer)
            {
                yield return Open(came.Raw, -transit, OpeningOrigin.OtherArea, null);
                transit = 0m;
            }

            var area = s.Futures ? futures : spot;
            var gap = s.Before - area.Balance;
            if (s.Futures && area.Last is null)
            {
                // Erst jetzt ist der Futures-Bereich bekannt: Was dorthin ging, muss da sein. Der Rest ging dort vorher verloren oder kam dort dazu.
                // Unterwegs bleibt nur, was erst mit dieser Zeile ankommt.
                var pending = transit < 0 ? transit : Math.Clamp(s.Internal, 0m, transit);
                var unexplained = gap - (transit - pending);
                transit = pending;
                if (unexplained > dust) yield return Open(s.Raw, unexplained, OpeningOrigin.FuturesWallet, null);
                else if (unexplained < -dust && isDollar) yield return Open(s.Raw, unexplained, OpeningOrigin.FuturesLost, left);
                else if (unexplained < -dust) transit -= unexplained;
            }
            else if (gap > dust)
            {
                var back = Math.Clamp(transit, 0m, gap);
                transit -= back;
                if (gap - back > dust)
                    yield return Open(s.Raw, gap - back, s.Futures ? OpeningOrigin.FuturesWallet : area.Last is null ? OpeningOrigin.BeforeExport : OpeningOrigin.MissingRows, area.Last);
            }
            else if (gap < -dust && s.Futures && isDollar) yield return Open(s.Raw, gap, OpeningOrigin.FuturesLost, area.Last);
            else if (gap < -dust) Move(-gap, s);

            if (s.Internal != 0) Move(-s.Internal, s);
            area.Balance = s.After;
            area.Last = s.Raw;
        }

        if (transit < -dust && came is not null) yield return Open(came.Raw, -transit, OpeningOrigin.OtherArea, null);
    }
}
