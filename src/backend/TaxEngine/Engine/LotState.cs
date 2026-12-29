using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.TaxEngine.Engine;

/// <summary>Veränderliches Lot während der Berechnung. Restkosten gehen proportional mit der Restmenge zurück.</summary>
internal sealed class LotState
{
    public required Guid Id { get; init; }
    public required int Sequence { get; init; }
    public required Guid AccountId { get; init; }
    public required Guid AssetId { get; init; }
    public required DateTimeOffset AcquiredAtUtc { get; init; }
    public required DateOnly AcquiredBerlinDate { get; init; }
    public required decimal Quantity { get; init; }
    public required decimal CostEur { get; init; }
    public required TaxRegime Regime { get; init; }
    public required Model.LotKind Kind { get; init; }
    public required Guid SourceTransactionId { get; init; }
    public string? SourceExternalId { get; init; }

    /// <summary>Kaufgebühren (Anschaffungsnebenkosten), die in <see cref="CostEur"/> enthalten sind; nur für den Nachweis.</summary>
    public decimal AcquisitionFeeEur { get; init; }

    public decimal Remaining { get; set; }
    public decimal RemainingCost { get; set; }
    public decimal RemainingFee { get; set; }
}

/// <summary>Verbrauchter Anteil eines Lots; <see cref="FeeEur"/> ist der darin enthaltene Kaufgebühren-Anteil.</summary>
internal sealed record LotSlice(LotState Lot, decimal Quantity, decimal CostEur, decimal FeeEur = 0);

/// <summary>Verbrauchsfolge hinter einer Schnittstelle: FIFO (Standard) oder gleitender Durchschnitt.</summary>
internal interface IConsumptionStrategy
{
    /// <summary>Verbraucht <paramref name="quantity"/> aus den Lots (bereits in Verbrauchsreihenfolge) und liefert die Anteile.</summary>
    IReadOnlyList<LotSlice> Consume(IReadOnlyList<LotState> orderedLots, decimal quantity);
}

internal sealed class FifoStrategy : IConsumptionStrategy
{
    public IReadOnlyList<LotSlice> Consume(IReadOnlyList<LotState> orderedLots, decimal quantity)
    {
        var slices = new List<LotSlice>();
        var left = quantity;
        foreach (var lot in orderedLots)
        {
            if (left <= 0) break;
            if (lot.Remaining <= 0) continue;

            var take = Math.Min(left, lot.Remaining);
            // Restkosten proportional; bei vollständigem Verbrauch exakt die Restkosten (keine Rundungsreste).
            var cost = take == lot.Remaining ? lot.RemainingCost : lot.RemainingCost * take / lot.Remaining;
            var fee = take == lot.Remaining ? lot.RemainingFee : lot.RemainingFee * take / lot.Remaining;
            lot.Remaining -= take;
            lot.RemainingCost -= cost;
            lot.RemainingFee -= fee;
            slices.Add(new LotSlice(lot, take, cost, fee));
            left -= take;
        }

        return slices;
    }
}

/// <summary>
/// Gleitender Durchschnitt: Die Menge wird anteilig aus allen Lots entnommen (Anschaffungsdaten bleiben je Lot erhalten),
/// die Kosten je Einheit sind der Durchschnitt aller Restkosten. Muss für ein Jahr stetig angewendet werden.
/// </summary>
internal sealed class AverageCostStrategy : IConsumptionStrategy
{
    public IReadOnlyList<LotSlice> Consume(IReadOnlyList<LotState> orderedLots, decimal quantity)
    {
        var lots = orderedLots.Where(l => l.Remaining > 0).ToList();
        var totalQty = lots.Sum(l => l.Remaining);
        var totalCost = lots.Sum(l => l.RemainingCost);
        // Erst alle Restkosten auf den Durchschnitt bringen. Bliebe jedem Lot sein eigener Kaufpreis, könnte ein billiges Lot seinen Anteil nicht tragen,
        // und ein Teil der Kosten ginge verloren.
        var totalFee = lots.Sum(l => l.RemainingFee);
        var (costToSpread, feeToSpread) = (totalCost, totalFee);
        foreach (var lot in lots)
        {
            var last = ReferenceEquals(lot, lots[^1]);
            lot.RemainingCost = last ? costToSpread : totalCost * lot.Remaining / totalQty;
            lot.RemainingFee = last ? feeToSpread : totalFee * lot.Remaining / totalQty;
            costToSpread -= lot.RemainingCost;
            feeToSpread -= lot.RemainingFee;
        }

        var slices = new List<LotSlice>();
        var qtyLeft = quantity;

        for (var i = 0; i < lots.Count; i++)
        {
            var lot = lots[i];
            var last = i == lots.Count - 1;
            var take = Math.Min(last ? qtyLeft : quantity * lot.Remaining / totalQty, lot.Remaining);
            var cost = take == lot.Remaining ? lot.RemainingCost : lot.RemainingCost * take / lot.Remaining;
            var fee = take == lot.Remaining ? lot.RemainingFee : lot.RemainingFee * take / lot.Remaining;
            lot.Remaining -= take;
            lot.RemainingCost -= cost;
            lot.RemainingFee -= fee;
            slices.Add(new LotSlice(lot, take, cost, fee));
            qtyLeft -= take;
        }

        return slices;
    }
}
