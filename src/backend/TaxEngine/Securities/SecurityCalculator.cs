using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.TaxEngine.Securities;

/// <summary>
/// Rechnet Wertpapiere im Privatvermögen: zuerst gekauft gilt als zuerst verkauft, je Depot (§ 20 Abs. 4 Satz 7 EStG). Reine Funktion ohne Uhr und Datenbank;
/// gerundet wird erst in der Ausgabe.
/// </summary>
public static class SecurityCalculator
{
    private static readonly DateOnly StocksTaxedFrom = new(2009, 1, 1), FundsNewFrom = new(2018, 1, 1);

    private sealed class Lot
    {
        public required DateOnly Acquired { get; init; }
        public required decimal Quantity { get; set; }
        /// <summary><c>null</c>: Kaufpreis unbekannt.</summary>
        public decimal? Cost { get; set; }
        /// <summary>Schon versteuerte Vorabpauschalen aller Stücke dieses Kaufs.</summary>
        public decimal Advance { get; set; }
        public bool AdvanceMissing { get; set; }

        /// <summary>Trennt Stücke ab; der Rest behält genau, was übrig bleibt, damit in der Summe nichts verloren geht.</summary>
        public Lot Take(decimal quantity)
        {
            var share = quantity / Quantity;
            var part = new Lot { Acquired = Acquired, Quantity = quantity, Cost = quantity == Quantity ? Cost : Cost * share, Advance = quantity == Quantity ? Advance : Advance * share, AdvanceMissing = AdvanceMissing };
            Quantity -= quantity;
            Cost -= part.Cost;
            Advance -= part.Advance;
            return part;
        }
    }

    private sealed class Run(SecurityInput input)
    {
        public readonly Dictionary<(Guid Account, Guid Asset), List<Lot>> Lots = [];
        public readonly List<SecurityDisposal> Disposals = [];
        public readonly List<SecurityIncome> Incomes = [];
        public readonly List<MissingFundPrice> Missing = [];
        public readonly Dictionary<(Guid Account, int Year), (decimal Withheld, decimal Refunded)> Taxes = [];
        /// <summary>Ausschüttungen je Anteil im laufenden Jahr.</summary>
        private readonly Dictionary<(Guid Account, Guid Asset), decimal> _distributed = [];

        public List<Lot> Of(Guid account, Guid asset) => Lots.TryGetValue((account, asset), out var l) ? l : Lots[(account, asset)] = [];

        private SecurityKind Kind(Guid asset) => input.Kinds[asset];

        public void Apply(SecurityBooking b)
        {
            var day = BerlinTime.DateOf(b.AtUtc);
            switch (b.Move)
            {
                case SecurityMove.Buy:
                    Of(b.AccountId, b.AssetId!.Value).Add(new Lot { Acquired = day, Quantity = b.Quantity, Cost = b.AmountEur + b.FeeEur });
                    break;
                case SecurityMove.Sell:
                    Sell(b, day);
                    break;
                case SecurityMove.Split:
                    var held = Of(b.AccountId, b.AssetId!.Value);
                    var before = held.Sum(l => l.Quantity);
                    if (before == 0m) held.Add(new Lot { Acquired = day, Quantity = b.Quantity, Cost = null });
                    else Spread(held, before + b.Quantity);
                    break;
                case SecurityMove.Exchange:
                    var moved = Remove(b.AccountId, b.AssetId!.Value, b.Quantity, day);
                    Spread(moved, b.ToQuantity);
                    // Mitgenommene Käufe bleiben nach ihrem Kauftag geordnet.
                    var to = (Account: b.ToAccountId ?? b.AccountId, Asset: b.ToAssetId ?? b.AssetId.Value);
                    Lots[to] = [.. Of(to.Account, to.Asset).Concat(moved).OrderBy(l => l.Acquired)];
                    break;
                case SecurityMove.Remove:
                    Remove(b.AccountId, b.AssetId!.Value, b.Quantity, day);
                    break;
                case SecurityMove.Distribution:
                    Incomes.Add(new(b.Id, b.AccountId, b.AssetId, b.AssetId is { } paid ? Kind(paid) : null, day, SecurityIncomeType.Distribution, b.AmountEur));
                    if (b.AssetId is { } fund && SecurityRules.IsFund(Kind(fund)) && Of(b.AccountId, fund).Sum(l => l.Quantity) is > 0m and var shares)
                        _distributed[(b.AccountId, fund)] = _distributed.GetValueOrDefault((b.AccountId, fund)) + (b.AmountEur / shares);
                    break;
                case SecurityMove.Interest:
                    Incomes.Add(new(b.Id, b.AccountId, null, null, day, SecurityIncomeType.Interest, b.AmountEur));
                    break;
                case SecurityMove.TaxWithheld:
                case SecurityMove.TaxRefunded:
                    var tax = Taxes.GetValueOrDefault((b.AccountId, day.Year));
                    Taxes[(b.AccountId, day.Year)] = b.Move == SecurityMove.TaxWithheld ? (tax.Withheld + b.AmountEur, tax.Refunded) : (tax.Withheld, tax.Refunded + b.AmountEur);
                    break;
            }
        }

        /// <summary>Verteilt eine neue Stückzahl im alten Verhältnis; der letzte Kauf bekommt den Rest.</summary>
        private static void Spread(List<Lot> lots, decimal total)
        {
            var before = lots.Sum(l => l.Quantity);
            var rest = total;
            for (var i = 0; i < lots.Count; i++)
            {
                lots[i].Quantity = i == lots.Count - 1 ? rest : lots[i].Quantity * total / before;
                rest -= lots[i].Quantity;
            }
        }

        /// <summary>Entnimmt zuerst Gekauftes zuerst; was fehlt, kommt als Teil ohne Kaufpreis zurück.</summary>
        private List<Lot> Remove(Guid account, Guid asset, decimal quantity, DateOnly day)
        {
            var lots = Of(account, asset);
            var parts = new List<Lot>();
            while (quantity > 0m && lots.Count > 0)
            {
                var part = lots[0].Take(Math.Min(quantity, lots[0].Quantity));
                if (lots[0].Quantity == 0m) lots.RemoveAt(0);
                parts.Add(part);
                quantity -= part.Quantity;
            }

            if (quantity > 0m) parts.Add(new Lot { Acquired = day, Quantity = quantity, Cost = null });
            return parts;
        }

        private void Sell(SecurityBooking b, DateOnly day)
        {
            var (asset, kind) = (b.AssetId!.Value, Kind(b.AssetId.Value));
            var parts = Remove(b.AccountId, asset, b.Quantity, day);
            decimal proceedsLeft = b.AmountEur, feeLeft = b.FeeEur;
            for (var i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var last = i == parts.Count - 1;
                var proceeds = last ? proceedsLeft : b.AmountEur * p.Quantity / b.Quantity;
                var fee = last ? feeLeft : b.FeeEur * p.Quantity / b.Quantity;
                proceedsLeft -= proceeds;
                feeLeft -= fee;
                SecurityGap? gap = p.Cost is null ? SecurityGap.MissingPurchase : SecurityRules.IsFund(kind) && p.Acquired < FundsNewFrom ? SecurityGap.FundBefore2018 : null;
                var taxFree = gap is null && (kind == SecurityKind.DeliveryNote ? HoldingPeriod.IsTaxFree(p.Acquired, day) : kind == SecurityKind.Stock && p.Acquired < StocksTaxedFrom);
                Disposals.Add(new(b.Id, b.AccountId, asset, kind, p.Cost is null ? null : p.Acquired, day, p.Quantity, proceeds, fee, p.Cost, p.Advance,
                    gap is null ? proceeds - fee - p.Cost - p.Advance : null, day.Year, taxFree, p.AdvanceMissing, gap));
            }
        }

        /// <summary>Vorabpauschalen für das abgelaufene Jahr; sie gelten am ersten Werktag des nächsten als zugeflossen.</summary>
        public void CloseYear(int year)
        {
            foreach (var ((account, asset), lots) in Lots)
            {
                if (lots.Count == 0 || !SecurityRules.IsFund(Kind(asset)) || year < FundsNewFrom.Year) continue;
                var rate = SecurityRules.BaseRate(year);
                if (rate <= 0m) continue;
                decimal WholeYears(Lot l) => l.Acquired.Year == year ? l.Quantity * (13 - l.Acquired.Month) / 12m : l.Quantity;
                decimal perShare;
                if (input.StatedAdvances.TryGetValue((account, asset, year), out var stated)) perShare = stated / lots.Sum(WholeYears);
                else if (rate is { } known && input.FundPrices.TryGetValue((asset, year), out var price))
                    perShare = SecurityRules.AdvancePerShare(price, known, _distributed.GetValueOrDefault((account, asset)));
                else
                {
                    Missing.Add(new(account, asset, year, lots.Sum(l => l.Quantity)));
                    foreach (var l in lots) l.AdvanceMissing = true;
                    continue;
                }

                var sum = 0m;
                foreach (var l in lots)
                {
                    var amount = perShare * WholeYears(l);
                    l.Advance += amount;
                    sum += amount;
                }

                if (sum > 0m) Incomes.Add(new(null, account, asset, Kind(asset), FirstWorkday(year + 1), SecurityIncomeType.Advance, sum));
            }

            _distributed.Clear();
        }

        private static DateOnly FirstWorkday(int year)
        {
            var day = new DateOnly(year, 1, 2);
            while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) day = day.AddDays(1);
            return day;
        }
    }

    public static SecurityResult Calculate(SecurityInput input)
    {
        var bookings = input.Bookings.Select(b => (Booking: b, Year: BerlinTime.YearOf(b.AtUtc))).Where(b => b.Year <= input.ThroughYear)
            // Zur selben Zeit zuerst die Zugänge, damit ein Umtausch vor dem Verkauf wirkt.
            .OrderBy(b => b.Booking.AtUtc).ThenBy(b => b.Booking.Move == SecurityMove.Sell).ThenBy(b => b.Booking.Id).ToList();
        if (bookings.Count == 0) return new([], [], [], [], []);

        var run = new Run(input);
        var next = 0;
        for (var year = bookings[0].Year; year <= input.ThroughYear; year++)
        {
            while (next < bookings.Count && bookings[next].Year == year) run.Apply(bookings[next++].Booking);
            // Die Vorabpauschale des letzten Jahres fließt erst danach zu.
            if (year < input.ThroughYear) run.CloseYear(year);
        }

        var years = bookings.SelectMany(b => new[] { (Account: b.Booking.AccountId, b.Year), (Account: b.Booking.ToAccountId ?? b.Booking.AccountId, b.Year) })
            .GroupBy(b => b.Account).SelectMany(a => Chain(run, a.Key, a.Min(b => b.Year), input.ThroughYear)).ToList();
        var holdings = run.Lots.Where(l => l.Value.Count > 0)
            .Select(l => new SecurityHolding(l.Key.Account, l.Key.Asset, l.Value.Sum(x => x.Quantity), l.Value.Any(x => x.Cost is null) ? null : l.Value.Sum(x => x.Cost))).ToList();
        return new(run.Disposals, run.Incomes, years, holdings, run.Missing);
    }

    private static IEnumerable<SecurityYear> Chain(Run run, Guid account, int from, int through)
    {
        decimal stockLoss = 0m, otherLoss = 0m;
        var disposals = run.Disposals.Where(d => d.AccountId == account).ToLookup(d => d.TaxYear);
        var incomes = run.Incomes.Where(i => i.AccountId == account).ToLookup(i => i.On.Year);
        for (var year = from; year <= through; year++)
        {
            var known = disposals[year].Where(d => d is { GainEur: not null, TaxFree: false }).ToList();
            decimal Gains(Func<SecurityKind, bool> of) => known.Where(d => of(d.Kind) && d.GainEur > 0m).Sum(d => d.GainEur!.Value);
            decimal Losses(Func<SecurityKind, bool> of) => known.Where(d => of(d.Kind) && d.GainEur < 0m).Sum(d => -d.GainEur!.Value);
            decimal Paid(SecurityKind kind, SecurityIncomeType type) => incomes[year].Where(i => i.Kind == kind && i.Type == type).Sum(i => i.AmountEur);
            var funds = Enum.GetValues<SecurityKind>().Where(SecurityRules.IsFund)
                .Select(k => new FundYear(k, Paid(k, SecurityIncomeType.Distribution), Paid(k, SecurityIncomeType.Advance), Gains(x => x == k), Losses(x => x == k)))
                .Where(f => f is not { Distributions: 0m, Advance: 0m, Gains: 0m, Losses: 0m }).ToList();
            static bool IsOther(SecurityKind k) => k is SecurityKind.Note or SecurityKind.Derivative;
            var tax = run.Taxes.GetValueOrDefault((account, year));
            var y = new SecurityYear(account, year)
            {
                Dividends = incomes[year].Where(i => i.Type == SecurityIncomeType.Distribution && !(i.Kind is { } k && SecurityRules.IsFund(k))).Sum(i => i.AmountEur),
                Interest = incomes[year].Where(i => i.Type == SecurityIncomeType.Interest).Sum(i => i.AmountEur),
                StockGains = Gains(k => k == SecurityKind.Stock), StockLosses = Losses(k => k == SecurityKind.Stock),
                OtherGains = Gains(IsOther), OtherLosses = Losses(IsOther), Funds = funds,
                PrivateSales = Gains(k => k == SecurityKind.DeliveryNote) - Losses(k => k == SecurityKind.DeliveryNote),
                TaxWithheld = tax.Withheld, TaxRefunded = tax.Refunded,
                Unknown = disposals[year].Count(d => d.Gap is not null), StockLossIn = stockLoss, OtherLossIn = otherLoss,
            };

            var stocks = y.StockGains - y.StockLosses - stockLoss;
            var rest = y.Dividends + y.Interest + y.OtherGains - y.OtherLosses + funds.Sum(f => f.Taxable) - otherLoss;
            stockLoss = Math.Max(0m, -stocks);
            var total = Math.Max(0m, stocks) + rest;
            otherLoss = Math.Max(0m, -total);
            var income = Math.Max(0m, total);
            yield return y with { Income = income, StockGainsWithin = Math.Min(Math.Max(0m, stocks), income), StockLossOut = stockLoss, OtherLossOut = otherLoss };
        }
    }
}
