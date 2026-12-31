using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>
/// Zuordnung der Bitget-Futures-Buchungsarten (API-<c>businessType</c> bzw. CSV-Spalte <c>Type</c>) zu Buchungen.
/// API und CSV nutzen dieselbe Zuordnung, damit dieselbe Buchung aus beiden Quellen denselben Fingerabdruck hat.
/// </summary>
internal static class BitgetFuturesMapper
{
    public static Transaction Map(
        ImportTxBuilder b, string label, string coin, decimal amount, decimal fee, DateTimeOffset time, string? symbol)
    {
        var t = label.ToLowerInvariant();
        var feeAbs = Math.Abs(fee);
        var note = string.IsNullOrWhiteSpace(symbol) || symbol == "NULL" ? label : $"{label} {symbol}";

        TransactionLeg Signed() => b.Leg(coin, Math.Abs(amount), amount < 0 ? LegDirection.Out : LegDirection.In);

        List<TransactionLeg> WithFee(TransactionLeg main)
        {
            var legs = new List<TransactionLeg> { main };
            if (feeAbs > 0) legs.Add(b.Leg(coin, feeAbs, LegDirection.Out, isFee: true));
            return legs;
        }

        Transaction FeeOnly() => feeAbs > 0
            ? b.Build(TransactionType.Fee, time, [b.Leg(coin, feeAbs, LegDirection.Out)], note: note)
            : b.Ignored(time, label, "Betrag 0");

        // Zusätzlicher Verlust nach Liquidation (Bitget schreibt "captital").
        if (t.Contains("risk_capt") || t.Contains("risk_capital"))
            return amount == 0 ? FeeOnly() : b.Build(TransactionType.Liquidation, time, WithFee(Signed()), note: note);

        if (t.Contains("force") || t.Contains("burst") || t.Contains("liq"))
            return amount == 0 ? FeeOnly() : b.Build(TransactionType.Liquidation, time, WithFee(Signed()), note: note);

        if (t.Contains("settle_fee") || t.Contains("funding"))
            return amount == 0
                ? b.Ignored(time, label, "Betrag 0")
                : b.Build(TransactionType.FundingFee, time, [Signed()], note: note);

        if (t.StartsWith("open_", StringComparison.Ordinal) || t.StartsWith("close_", StringComparison.Ordinal)
            || t.Contains("_close_"))
            return amount == 0 ? FeeOnly() : b.Build(TransactionType.FuturesPnL, time, WithFee(Signed()), note: note);

        // Gutschriften von Bitget (Bonus, Gutschein, Grant).
        if (t.Contains("grant") || t.Contains("bonus") || t.Contains("cash_gift"))
            return amount > 0
                ? b.Build(TransactionType.Bonus, time, [Signed()], note: note)
                : b.Review(time, label, amount == 0 ? [] : [Signed()]);

        // Umbuchungen innerhalb des Kontos: Transfers zwischen Spot und Futures, Margin- und Hebelanpassungen.
        if (t.StartsWith("adjust", StringComparison.Ordinal) || IsTransfer(t))
            return b.Ignored(time, label, "interne Buchung (Transfer/Margin) zwischen Bitget-Konten");

        return b.Review(time, label.Length > 0 ? label : "futures-bill", amount == 0 ? [] : [Signed()]);
    }

    private static readonly string[] Results = ["risk_capt", "force", "burst", "liq", "settle_fee", "funding", "_close_", "grant", "bonus", "cash_gift"];

    /// <summary>Umbuchung zwischen den Bereichen von Bitget. „contract_margin_settle_fee“ ist trotz „margin“ eine Funding-Gebühr.</summary>
    public static bool IsTransfer(string type)
    {
        var t = type.ToLowerInvariant();
        return !Results.Any(t.Contains) && !t.StartsWith("open_", StringComparison.Ordinal) && !t.StartsWith("close_", StringComparison.Ordinal)
            && (t.Contains("transfer") || t.StartsWith("trans_", StringComparison.Ordinal) || t.Contains("margin"));
    }
}
