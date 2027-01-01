using System.Security.Cryptography;
using System.Text;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Rules;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.TaxEngine.Engine;

/// <summary>
/// Lot-Engine (§ 23 EStG): Zugänge erzeugen Lots mit Anschaffungszeitpunkt und Kosten in EUR, Abgänge verbrauchen Lots je Konto
/// (FIFO oder Durchschnitt) und erzeugen je verbrauchtem Lot einen Disposal-Datensatz. Eigene Transfers verschieben Lots mit
/// ursprünglichem Datum und Kosten. Reine Logik ohne Datenbank; gleiche Eingabe ergibt das gleiche Ergebnis
/// (Sortierung nach Zeitstempel, dann externer ID, dann ID). Regeln: docs/05-steuerregeln.md.
/// </summary>
public static class TaxCalculator
{
    public static TaxEngineResult Calculate(TaxEngineInput input) => new Run(input).Execute();

    /// <summary>Beginn des Regimes "Neu": 01.01.2027 00:00:00 Europe/Berlin (Anschaffung nach dem 31.12.2026 23:59:59).</summary>
    public static readonly DateOnly NewRegimeFrom = new(2027, 1, 1);

    private sealed class Run(TaxEngineInput input)
    {
        private const decimal Dust = 0.000000000001m;

        private readonly TaxSettings _settings = input.Settings;
        private readonly IConsumptionStrategy _strategy = input.Settings.Method == ConsumptionMethod.AverageCost
            ? new AverageCostStrategy() : new FifoStrategy();

        private readonly Dictionary<(Guid Account, Guid Asset), List<LotState>> _lots = [];
        private readonly List<DisposalRecord> _disposals = [];
        private readonly List<IncomeRecord> _incomes = [];
        private readonly List<FuturesRecord> _futures = [];
        private readonly List<TransferRecord> _transfers = [];
        private readonly List<NetworkFeeRecord> _networkFees = [];
        private readonly List<ReviewFinding> _findings = [];
        private readonly HashSet<Guid> _blocked = [];
        private readonly Dictionary<Guid, int> _skippedWhileBlocked = [];

        private readonly Dictionary<Guid, TransferMatch> _matchByOut = [];
        private readonly Dictionary<Guid, TransferMatch> _matchByIn = [];
        private readonly Dictionary<Guid, List<TransitPiece>> _transit = [];
        private int _sequence;

        private sealed record TransitPiece(
            DateTimeOffset AcquiredAtUtc, decimal Quantity, decimal CostEur, TaxRegime Regime, LotKind Kind, Guid SourceTransactionId, string? SourceExternalId, decimal FeeEur = 0);

        // ---- Hilfen: Assets und Bewertung ----

        private Asset? AssetOf(Guid id) => input.Assets.GetValueOrDefault(id);
        private bool IsFiat(Guid id) => AssetOf(id)?.Class == AssetClass.Fiat;
        private bool IsEur(Guid id) => AssetOf(id) is { Class: AssetClass.Fiat } a && a.Symbol.Equals("EUR", StringComparison.OrdinalIgnoreCase);
        private bool IsTracked(Guid id) => AssetOf(id)?.Class is AssetClass.Crypto or AssetClass.Stablecoin;
        private string Sym(Guid id) => AssetOf(id)?.Symbol ?? id.ToString("N")[..8];

        private TaxRegime RegimeOf(Guid assetId, DateTimeOffset acquiredAt) =>
            BerlinTime.DateOf(acquiredAt) >= NewRegimeFrom && AssetOf(assetId) is { } a && _settings.IsTauschkrypto(a.Symbol)
                ? TaxRegime.Neu : TaxRegime.Alt;

        private void Finding(
            FindingKind kind, string message, Transaction? tx = null, Guid? assetId = null, DateTimeOffset? atUtc = null, decimal? quantity = null) =>
            _findings.Add(new ReviewFinding(kind, message, tx?.Id, assetId, tx?.AccountId,
                tx is null ? null : BerlinTime.YearOf(tx.TimestampUtc), atUtc, quantity));

        private bool IsBlocked(Transaction tx, params Guid[] assets)
        {
            var hit = assets.Where(_blocked.Contains).ToList();
            if (hit.Count == 0) return false;
            foreach (var a in hit) _skippedWhileBlocked[a] = _skippedWhileBlocked.GetValueOrDefault(a) + 1;
            return true;
        }

        private void Block(Guid assetId) => _blocked.Add(assetId);

        /// <summary>EUR-Wert einer Menge: Kurs aus der Kursliste (nie 0 bei fehlendem Kurs).</summary>
        private (decimal Value, string Source)? ValueOf(Guid assetId, decimal quantity, DateTimeOffset at)
        {
            if (IsEur(assetId)) return (quantity, "EUR");
            var p = input.Prices.Find(assetId, at);
            return p is null ? null : (p.EurPrice * quantity, p.Source);
        }

        private static Guid Id(params object[] parts)
        {
            var hash = MD5.HashData(Encoding.UTF8.GetBytes(string.Join("|", parts.Select(p => Convert.ToString(p, System.Globalization.CultureInfo.InvariantCulture)))));
            return new Guid(hash);
        }

        // ---- Lauf ----

        public TaxEngineResult Execute()
        {
            var ordered = input.Transactions
                .Where(t => t.Status != TransactionStatus.Ignored)
                .OrderBy(t => t.TimestampUtc)
                .ThenBy(t => t.ExternalId ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(t => t.Id)
                .ToList();

            var arrivals = input.Arrivals.Where(t => t.Status != TransactionStatus.Ignored).ToDictionary(t => t.Id);
            var match = TransferMatcher.Match(arrivals.Count == 0 ? ordered : [.. ordered, .. arrivals.Values], input.Assets, _settings);
            foreach (var m in match.Matches) { _matchByOut[m.Out.Id] = m; _matchByIn[m.In.Id] = m; }
            var unmatchedOut = new List<(Transaction Tx, string Hint)>();
            var late = match.Matches.Where(m => arrivals.ContainsKey(m.In.Id)).Select(m => m.In).ToList();
            ordered.AddRange(late);
            var synthetic = late.Count > 0;
            foreach (var (tx, hint) in match.UnmatchedOut)
            {
                // Entscheidung des Nutzers: Ziel ist ein eigenes Konto, dessen Eingang nicht importiert ist.
                if (input.Decisions.OwnAccountTransfers.TryGetValue(tx.Id, out var target) && target != tx.AccountId)
                {
                    var (assetId, qty) = TransferMatcher.Quantity(tx);
                    var inTx = new Transaction
                    {
                        Id = Id("decision-in", tx.Id), Type = TransactionType.TransferIn, TimestampUtc = tx.TimestampUtc, AccountId = target,
                        Source = "decision", ExternalId = $"decision:{tx.Id}",
                        Legs = [new TransactionLeg { AssetId = assetId, Direction = LegDirection.In, Amount = qty }],
                    };
                    var decided = new TransferMatch(tx, inTx, assetId, qty, qty, 1m);
                    _matchByOut[tx.Id] = decided;
                    _matchByIn[inTx.Id] = decided;
                    ordered.Add(inTx);
                    synthetic = true;
                }
                else unmatchedOut.Add((tx, hint));
            }

            if (synthetic)
                ordered = ordered.OrderBy(t => t.TimestampUtc).ThenBy(t => t.ExternalId ?? string.Empty, StringComparer.Ordinal).ThenBy(t => t.Id).ToList();

            foreach (var (tx, hint) in unmatchedOut)
                Finding(FindingKind.UnmatchedTransferOut,
                    $"Auszahlung ohne Gegenstück ({Describe(tx)}). Die Lots bleiben im Quellkonto. {hint} Entscheidung nötig: eigenes externes Konto, Verkauf außerhalb, Schenkung oder Verlust.", tx, AssetIdOf(tx));
            foreach (var tx in match.UnmatchedIn.Where(t => !arrivals.ContainsKey(t.Id)))
                Finding(FindingKind.UnmatchedTransferIn,
                    $"Eingang ohne Gegenstück ({Describe(tx)}): Anschaffungsdatum und -kosten sind unbekannt, es wird kein Lot angelegt (nie mit 0 EUR Kosten).", tx, AssetIdOf(tx));

            // Zugänge ohne Buchung zählen erst ab dem Zeitpunkt, zu dem sie nachweislich da waren.
            var openings = new Queue<OpeningBalance>(input.Openings.Where(o => o.Origin != OpeningOrigin.Unexplained).OrderBy(o => o.HeldAtUtc));
            foreach (var tx in ordered)
            {
                SettleFutures(tx);
                while (openings.TryPeek(out var next) && next.HeldAtUtc <= tx.TimestampUtc) SeedOpening(openings.Dequeue());
                Process(tx);
            }

            SettleFutures();
            foreach (var opening in openings) SeedOpening(opening);

            foreach (var ((account, asset, year), spans) in _lost) _findings.Add(Lost(account, asset, year, spans));

            foreach (var ((asset, year), missing) in _uncovered)
                _findings.Add(new ReviewFinding(FindingKind.FuturesUncovered,
                    $"Futures-Verluste, Gebühren und Funding nahmen {year} insgesamt {Amount(missing)} {Sym(asset)} mehr vom Konto, als laut den Daten da waren. " +
                    "Die Einzahlung dazu fehlt. Für diese Coins ist weder Gewinn noch Verlust angesetzt; das Ergebnis der Futures selbst ist vollständig enthalten.",
                    AssetId: asset, TaxYear: year, Quantity: missing));

            foreach (var (asset, range) in _missingFuturesRates)
                _findings.Add(new ReviewFinding(FindingKind.MissingPrice,
                    $"EUR-Kurs für {Sym(asset)} fehlt für {range.Count} Futures-Buchungen zwischen {range.From:yyyy-MM-dd} und {range.To:yyyy-MM-dd}. " +
                    "Diese Buchungen fehlen in der Futures-Summe; es wird nie 0 EUR angenommen. Kurse importieren (EZB-Referenzkurse) und neu berechnen.",
                    AssetId: asset));

            foreach (var (asset, count) in _skippedWhileBlocked)
                _findings.Add(new ReviewFinding(FindingKind.AssetBlocked,
                    $"Die Berechnung für {Sym(asset)} wurde gestoppt; {count} spätere Buchungen wurden übersprungen. Erst die zugehörige Prüfung lösen.", AssetId: asset));

            var lots = _lots.Values.SelectMany(x => x).OrderBy(l => l.Sequence).Select(ToRecord).ToList();
            var holdings = _lots.ToDictionary(kv => (kv.Key.Account, kv.Key.Asset), kv => kv.Value.Sum(l => l.Remaining));
            return new TaxEngineResult(lots, _disposals, _incomes, _futures, _transfers, _networkFees, _findings, holdings) { Openings = _openings, BlockedAssets = _blocked };
        }

        private static string Describe(Transaction tx) =>
            $"{tx.Type} am {tx.TimestampUtc:yyyy-MM-dd HH:mm:ss}Z, Quelle {tx.Source}, ID {tx.ExternalId ?? tx.Id.ToString("N")[..8]}";

        private Guid? AssetIdOf(Transaction tx) => tx.Legs.FirstOrDefault(l => !l.IsFee)?.AssetId;

        private void Process(Transaction tx)
        {
            if (tx.Status == TransactionStatus.NeedsReview)
            {
                if (input.Decisions.Acknowledged.Contains(tx.Id)) return; // vom Nutzer geprüft, ohne Wirkung auf die Berechnung
                // Ohne Krypto- oder Stablecoin-Bein (z. B. Kapitalmaßnahme einer Aktie, Euro-Gutschrift) betrifft die Buchung die Krypto-Berechnung nicht;
                // sie erscheint im Bericht unter den Nicht-Krypto-Buchungen. Eine Buchung ganz ohne Beine bleibt ein Befund.
                if (tx.Legs.Count > 0 && !tx.Legs.Any(l => IsTracked(l.AssetId))) return;
                Finding(FindingKind.TransactionNeedsReview, $"Buchung zur Prüfung: {tx.Note ?? tx.Type.ToString()} ({Describe(tx)}).", tx, AssetIdOf(tx));
                return;
            }

            switch (tx.Type)
            {
                case TransactionType.Buy or TransactionType.Sell or TransactionType.Trade:
                    ProcessSwap(tx);
                    break;
                case TransactionType.Spend:
                    ProcessSpend(tx);
                    break;
                case TransactionType.TransferOut or TransactionType.Withdrawal:
                    ProcessTransferOut(tx);
                    break;
                case TransactionType.TransferIn or TransactionType.Deposit:
                    ProcessTransferIn(tx);
                    break;
                case TransactionType.Staking or TransactionType.Lending or TransactionType.Interest
                    or TransactionType.Airdrop or TransactionType.Mining or TransactionType.Bonus:
                    ProcessIncome(tx);
                    break;
                case TransactionType.GiftIn or TransactionType.GiftOut:
                    if (tx.Legs.Any(l => !l.IsFee && IsTracked(l.AssetId)))
                        Finding(FindingKind.DonationNeedsData,
                            "Schenkung von Krypto: Datum und Kosten des Vorbesitzers (Eingang) bzw. Abgang ohne Veräußerung müssen angegeben werden.", tx, AssetIdOf(tx));
                    break;
                case TransactionType.FuturesPnL or TransactionType.FundingFee or TransactionType.Liquidation or TransactionType.Fee:
                    ProcessFutures(tx);
                    break;
                default:
                    // Steuer, Dividende (EUR) und Ähnliches betreffen nicht die Krypto-Lots.
                    break;
            }
        }

        // ---- Kauf, Verkauf, Tausch ----

        private void ProcessSwap(Transaction tx)
        {
            var main = tx.Legs.Where(l => !l.IsFee).ToList();
            var inLeg = main.FirstOrDefault(l => l.Direction == LegDirection.In);
            var outLeg = main.FirstOrDefault(l => l.Direction == LegDirection.Out);
            var feeLeg = tx.Legs.FirstOrDefault(l => l.IsFee);
            if (inLeg is null || outLeg is null) return;

            var inA = inLeg.AssetId;
            var outA = outLeg.AssetId;
            var inTracked = IsTracked(inA);
            var outTracked = IsTracked(outA);

            if (!inTracked && !outTracked) return; // z. B. Wertpapiere gegen EUR: Aktien/ETF-Modul
            if ((inTracked && !outTracked && !IsFiat(outA)) || (outTracked && !inTracked && !IsFiat(inA)))
            {
                Finding(FindingKind.UnsupportedAsset, $"Tausch zwischen {Sym(outA)} und {Sym(inA)} wird nicht unterstützt (nur Krypto, Stablecoins und Landeswährungen).", tx, inTracked ? inA : outA);
                return;
            }

            // Ist nur eine Seite eines Tauschs gestoppt, wird die andere weiter geführt; sonst fehlten dort Bestände, die bekannt sind.
            var inStopped = inTracked && IsBlocked(tx, inA);
            var outStopped = outTracked && IsBlocked(tx, outA);
            if ((inStopped || !inTracked) && (outStopped || !outTracked)) return;

            var inQty = inLeg.Amount;
            var outQty = outLeg.Amount;
            var time = tx.TimestampUtc;

            // Gebühr: in EUR, im erhaltenen Coin, im hingegebenen Coin oder in einem dritten Coin.
            decimal feeEur = 0m;
            decimal inQtyNet = inQty;
            decimal outQtyTotal = outQty;
            if (feeLeg is not null)
            {
                var fa = feeLeg.AssetId;
                if (IsFiat(fa))
                {
                    if (ValueOf(fa, feeLeg.Amount, time) is not { } paid) { MissingRate(tx, fa, "Gebühr", inA, outA); return; }
                    feeEur = paid.Value;
                }
                else if (fa == inA && inTracked) inQtyNet = inQty - feeLeg.Amount;
                else if (fa == outA && outTracked) outQtyTotal = outQty + feeLeg.Amount;
                else if (IsTracked(fa))
                {
                    // Gebühr in einem dritten Coin: eigener Abgang dieses Coins, dessen Wert die Kosten bzw. den Erlös beeinflusst.
                    var v = ValueOf(fa, feeLeg.Amount, time);
                    if (v is null)
                    {
                        MissingPrice(tx, fa, "Gebühr in einem dritten Coin");
                        Block(fa); Block(inTracked ? inA : outA); Block(outTracked ? outA : inA);
                        return;
                    }

                    // Der Wert der Gebühr steht fest, auch wenn die Herkunft ihrer Coins offen ist: Dann wartet nur der Coin der Gebühr, der Handel zählt.
                    DisposeFee(tx, feeLeg, v.Value);
                    feeEur = v.Value.Value;
                }
                else
                {
                    Finding(FindingKind.UnsupportedAsset, $"Gebühr in {Sym(fa)} wird nicht unterstützt.", tx, fa);
                    return;
                }
            }

            if (inQtyNet <= 0 || outQtyTotal <= 0) { Finding(FindingKind.Other, "Menge nach Abzug der Gebühr ist nicht positiv.", tx); return; }

            if (IsFiat(outA) && inTracked)
            {
                // Kauf gegen Geld: Anschaffungskosten = Betrag plus Gebühr, eine fremde Währung zum Kurs des Tages.
                if (ValueOf(outA, outQty, time) is not { } paid) { MissingRate(tx, outA, $"Kauf {Sym(inA)}", inA, outA); return; }
                // Gebühr in der gekauften Coin: deren Anteil am Kaufpreis ist Kaufgebühr.
                var inCoinFee = inQtyNet < inQty ? paid.Value * (inQty - inQtyNet) / inQty : 0m;
                Acquire(tx, inA, inQtyNet, paid.Value + feeEur, LotKind.Purchase, time, feeEur + inCoinFee);
            }
            else if (IsFiat(inA) && outTracked)
            {
                // Verkauf gegen Geld: Gebühr mindert den Erlös.
                if (ValueOf(inA, inQty, time) is not { } got) { MissingRate(tx, inA, $"Verkauf {Sym(outA)}", inA, outA); return; }
                Dispose(tx, tx.AccountId, outA, outQtyTotal, got.Value, feeEur, got.Source, IsEur(inA) ? null : $"Verkauf gegen {Sym(inA)}");
            }
            else if (inTracked && outTracked)
            {
                // Tausch (Krypto→Krypto, →Stablecoin): Wert des Erhaltenen, ersatzweise des Hingegebenen (BMF-Schreiben vom 06.03.2025).
                var v = ValueOf(inA, inQty, time) ?? ValueOf(outA, outQty, time);
                if (v is null)
                {
                    MissingPrice(tx, inA, $"Tausch {Sym(outA)}→{Sym(inA)}");
                    Block(inA); Block(outA);
                    return;
                }

                // Der Wert des Erhaltenen steht auch dann fest, wenn die Kosten des Hingegebenen offen sind.
                if (!outStopped) Dispose(tx, tx.AccountId, outA, outQtyTotal, v.Value.Value, feeEur, v.Value.Source, $"Tausch gegen {Sym(inA)}");
                if (!inStopped)
                {
                    var inCoinFee = inQtyNet < inQty ? v.Value.Value * (inQty - inQtyNet) / inQty : 0m;
                    Acquire(tx, inA, inQtyNet, v.Value.Value + feeEur, LotKind.Swap, time, feeEur + inCoinFee);
                }
            }
        }

        /// <summary>Ohne den Kurs einer fremden Währung ist der Handel nicht bewertbar; die beteiligten Coins warten.</summary>
        private void MissingRate(Transaction tx, Guid currency, string purpose, params Guid[] involved)
        {
            MissingPrice(tx, currency, purpose);
            foreach (var asset in involved.Where(IsTracked)) Block(asset);
        }

        private void DisposeFee(Transaction tx, TransactionLeg fee, (decimal Value, string Source) worth)
        {
            if (!IsBlocked(tx, fee.AssetId)) Dispose(tx, tx.AccountId, fee.AssetId, fee.Amount, worth.Value, 0m, worth.Source, "Gebühr in drittem Coin: eigener Abgang");
        }

        private void ProcessSpend(Transaction tx)
        {
            var outLeg = tx.Legs.FirstOrDefault(l => !l.IsFee && l.Direction == LegDirection.Out);
            if (outLeg is null || !IsTracked(outLeg.AssetId) || IsBlocked(tx, outLeg.AssetId)) return;

            var v = ValueOf(outLeg.AssetId, outLeg.Amount, tx.TimestampUtc);
            if (v is null) { MissingPrice(tx, outLeg.AssetId, "Bezahlen mit Krypto"); Block(outLeg.AssetId); return; }

            var quantity = outLeg.Amount;
            var feeEur = 0m;
            if (tx.Legs.FirstOrDefault(l => l.IsFee) is { } fee)
            {
                if (fee.AssetId == outLeg.AssetId) quantity += fee.Amount;
                else if (ValueOf(fee.AssetId, fee.Amount, tx.TimestampUtc) is { } worth)
                {
                    feeEur = worth.Value;
                    if (IsTracked(fee.AssetId)) DisposeFee(tx, fee, worth);
                }
                else
                {
                    MissingPrice(tx, fee.AssetId, "Gebühr beim Bezahlen mit Krypto");
                    Block(fee.AssetId); Block(outLeg.AssetId);
                    return;
                }
            }

            Dispose(tx, tx.AccountId, outLeg.AssetId, quantity, v.Value.Value, feeEur, v.Value.Source, "Bezahlen mit Krypto (Veräußerung zum Marktwert)");
        }

        // ---- Einkünfte ----

        private void ProcessIncome(Transaction tx)
        {
            foreach (var leg in tx.Legs.Where(l => !l.IsFee && l.Direction == LegDirection.In && IsTracked(l.AssetId)))
            {
                if (IsBlocked(tx, leg.AssetId)) continue;
                var time = tx.TimestampUtc;

                if (tx.Type == TransactionType.Mining)
                    Finding(FindingKind.MiningHint, "Mining oder Validator-Betrieb erkannt: möglicherweise gewerblich, außerhalb des Umfangs der App.", tx, leg.AssetId);

                var withoutConsideration = tx.Type == TransactionType.Airdrop && _settings.Airdrops == AirdropTreatment.WithoutConsideration;
                (decimal Value, string Source)? v = withoutConsideration ? (0m, "Airdrop ohne Gegenleistung") : ValueOf(leg.AssetId, leg.Amount, time);
                if (v is null) { MissingPrice(tx, leg.AssetId, $"{tx.Type}-Zufluss"); continue; }

                var regime = RegimeOf(leg.AssetId, time);
                var kind = tx.Type switch
                {
                    TransactionType.Staking => IncomeKind.Staking,
                    TransactionType.Lending => IncomeKind.Lending,
                    TransactionType.Interest => IncomeKind.Interest,
                    TransactionType.Mining => IncomeKind.Mining,
                    TransactionType.Airdrop when withoutConsideration => IncomeKind.AirdropWithoutConsideration,
                    TransactionType.Airdrop => IncomeKind.AirdropWithConsideration,
                    _ => IncomeKind.Bonus,
                };
                _incomes.Add(new IncomeRecord(tx.Id, tx.ExternalId, time, BerlinTime.YearOf(time), tx.AccountId, leg.AssetId,
                    leg.Amount, v.Value.Value, kind, v.Value.Source, CountsAsIncome: !withoutConsideration, regime));

                // Zufluss = Anschaffung: Lot mit dem Marktwert als Kosten, Frist beginnt mit dem Zufluss. Eine Gebühr im selben Coin kommt nie auf dem Konto an;
                // die Einnahme bleibt der volle Zufluss, die Gebühr kann der Nutzer als Werbungskosten angeben.
                var kept = leg.Amount - tx.Legs.Where(l => l.IsFee && l.AssetId == leg.AssetId).Sum(l => l.Amount);
                if (kept > 0) Acquire(tx, leg.AssetId, kept, v.Value.Value * kept / leg.Amount, withoutConsideration ? LotKind.Airdrop : LotKind.Income, time);
            }

            // Gebühr in einem anderen Coin: Er ist weg, also ein eigener Abgang.
            if (tx.Legs.FirstOrDefault(l => l.IsFee) is { } fee && IsTracked(fee.AssetId) && tx.Legs.All(l => l.IsFee || l.AssetId != fee.AssetId))
            {
                if (ValueOf(fee.AssetId, fee.Amount, tx.TimestampUtc) is { } worth) DisposeFee(tx, fee, worth);
                else { MissingPrice(tx, fee.AssetId, "Gebühr auf einen Zufluss"); Block(fee.AssetId); }
            }
        }

        // ---- Futures ----

        private void ProcessFutures(Transaction tx)
        {
            // Futures können auch in Fiat abgerechnet sein; reine Fiat-Gebühren (z. B. Kartengebühr) gehören nicht dazu.
            var legs = tx.Legs.Where(l => IsTracked(l.AssetId) || (tx.Type != TransactionType.Fee && IsFiat(l.AssetId))).ToList();
            if (legs.Count == 0) return;

            var kind = tx.Type switch
            {
                TransactionType.FuturesPnL => FuturesKind.RealizedPnl,
                TransactionType.FundingFee => FuturesKind.FundingFee,
                TransactionType.Liquidation => FuturesKind.Liquidation,
                _ => FuturesKind.TradingFee,
            };

            // Ein Kurs je Buchung und Coin (Hauptbein und Gebühr desselben Coins).
            foreach (var group in legs.GroupBy(l => l.AssetId))
            {
                var main = group.Where(l => !l.IsFee).Sum(l => l.Direction == LegDirection.In ? l.Amount : -l.Amount);
                var fee = group.Where(l => l.IsFee).Sum(l => l.Amount);
                var rate = ValueOf(group.Key, 1m, tx.TimestampUtc);
                if (rate is null)
                {
                    // Sammelmeldung je Coin statt tausender Einzelmeldungen (Funding fällt mehrmals täglich an).
                    var old = _missingFuturesRates.GetValueOrDefault(group.Key);
                    _missingFuturesRates[group.Key] = old is null
                        ? new MissingRange(1, tx.TimestampUtc, tx.TimestampUtc)
                        : new MissingRange(old.Count + 1, old.From, tx.TimestampUtc);
                    continue;
                }

                // Typ "Fee" hat das Gebührenbein als Hauptbein; deshalb bei TradingFee der Betrag als Kosten (negativ) buchen.
                var amountEur = main * rate.Value.Value;
                var feeEur = fee * rate.Value.Value;
                _futures.Add(new FuturesRecord(tx.Id, tx.ExternalId, tx.TimestampUtc, BerlinTime.YearOf(tx.TimestampUtc), tx.AccountId, group.Key,
                    kind, main, amountEur, feeEur, rate.Value.Source, tx.Note));
                if (!IsTracked(group.Key)) continue;
                var key = (tx.AccountId, group.Key);
                _unsettled[key] = new Unsettled((_unsettled.GetValueOrDefault(key)?.Net ?? 0m) + main - fee, tx, rate.Value.Value, rate.Value.Source);
            }
        }

        /// <summary>Was Futures seit der letzten anderen Buchung des Tages an Coins gebracht oder genommen haben.</summary>
        private sealed record Unsettled(decimal Net, Transaction Last, decimal Rate, string Source);

        private readonly Dictionary<(Guid Account, Guid Asset), Unsettled> _unsettled = [];

        /// <summary>Coins, die Futures verbrauchten, ohne dass ein Zugang bekannt ist, je Coin und Jahr.</summary>
        private readonly Dictionary<(Guid Asset, int Year), decimal> _uncovered = [];

        /// <summary>
        /// Futures werden in Coins abgerechnet: Ein Gewinn ist ein Zugang zum Marktwert, ein Verlust bezahlt mit Coins und ist damit ihr Abgang zum Marktwert.
        /// Zusammengefasst wird je Tag und Coin, aber nie über eine andere Buchung des Kontos hinweg, damit jeder Handel den Bestand vorfindet, der da war.
        /// </summary>
        private void SettleFutures(Transaction? next = null)
        {
            if (_unsettled.Count == 0) return;
            var futures = next?.Type is TransactionType.FuturesPnL or TransactionType.FundingFee or TransactionType.Liquidation or TransactionType.Fee;
            var day = next is null ? default : BerlinTime.DateOf(next.TimestampUtc);
            foreach (var (key, u) in _unsettled.ToList())
            {
                // Umbuchungen innerhalb der Börse haben keine Beine und ändern den Bestand nicht.
                if (next is not null && (futures || next.AccountId != key.Account || next.Legs.Count == 0) && BerlinTime.DateOf(u.Last.TimestampUtc) == day) continue;
                _unsettled.Remove(key);
                if (u.Net == 0 || IsBlocked(u.Last, key.Asset)) continue;
                if (u.Net > 0) Acquire(u.Last, key.Asset, u.Net, u.Net * u.Rate, LotKind.Futures, u.Last.TimestampUtc);
                else PayFutures(u, key.Asset, -u.Net);
            }
        }

        private void PayFutures(Unsettled u, Guid asset, decimal quantity)
        {
            if (AssetOf(asset)?.Class == AssetClass.Stablecoin)
            {
                // Bei Stablecoins hielte eine fehlende Einzahlung sonst jede spätere Buchung an, obwohl fast nichts am Ergebnis hängt.
                if (OpeningUnresolved(u.Last, asset, quantity)) return;
                var held = Pool(u.Last.AccountId, asset).Sum(l => l.Remaining);
                if (held + Dust < quantity)
                {
                    var year = (asset, BerlinTime.YearOf(u.Last.TimestampUtc));
                    _uncovered[year] = _uncovered.GetValueOrDefault(year) + quantity - held;
                    quantity = held;
                }

                if (quantity <= Dust) return;
            }

            Dispose(u.Last, u.Last.AccountId, asset, quantity, quantity * u.Rate, 0m, u.Source, "Futures: Verlust, Gebühren und Funding des Tages, mit Coins bezahlt (Abgang zum Marktwert)");
        }

        // ---- Transfers ----

        private void ProcessTransferOut(Transaction tx)
        {
            var main = tx.Legs.FirstOrDefault(l => !l.IsFee);
            if (main is null || !IsTracked(main.AssetId)) return;
            if (IsBlocked(tx, main.AssetId)) return;
            if (!_matchByOut.TryGetValue(tx.Id, out var match)) return; // Befund wurde bereits erzeugt; Lots bleiben

            var asset = main.AssetId;
            var outTotal = match.OutQuantity;
            var inQty = match.InQuantity;
            if (OpeningUnresolved(tx, asset, outTotal)) return;
            var pool = Pool(tx.AccountId, asset);
            var held = pool.Sum(l => l.Remaining);
            if (held + Dust < outTotal) held = FillUnexplained(tx, asset, outTotal, held);
            if (held + Dust < outTotal)
            {
                NegativeHolding(tx, asset, outTotal, held);
                return;
            }

            var slices = _strategy.Consume(Ordered(pool), Math.Min(outTotal, held));
            var pieces = new List<TransitPiece>();
            var movedLeft = inQty;
            var feeQtyTotal = outTotal - inQty;

            for (var i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                var last = i == slices.Count - 1;
                var moved = last ? movedLeft : s.Quantity * inQty / outTotal;
                var feePart = s.Quantity - moved;
                var movedCost = s.Quantity == 0 ? 0m : last ? s.CostEur * moved / s.Quantity : s.CostEur * moved / s.Quantity;
                movedLeft -= moved;
                var movedFee = s.Quantity == 0 ? 0m : s.FeeEur * moved / s.Quantity;
                pieces.Add(new TransitPiece(s.Lot.AcquiredAtUtc, moved, movedCost, s.Lot.Regime, LotKind.Transfer, s.Lot.SourceTransactionId, s.Lot.SourceExternalId, movedFee));

                if (feePart > 0 && _settings.NetworkFees == NetworkFeeTreatment.DisposalAtMarketValue)
                {
                    var v = ValueOf(asset, feePart, tx.TimestampUtc);
                    if (v is null) { MissingPrice(tx, asset, "Netzwerkgebühr als Veräußerung"); Block(asset); return; }
                    var feeCost = s.CostEur - movedCost;
                    _disposals.Add(MakeDisposal(tx, s.Lot, feePart, v.Value.Value, feeCost, 0m, v.Value.Source, "Netzwerkgebühr (Option b: Veräußerung zum Marktwert)",
                        s.FeeEur - movedFee));
                }
            }

            if (feeQtyTotal > 0)
            {
                var value = _settings.NetworkFees == NetworkFeeTreatment.DisposalAtMarketValue ? ValueOf(asset, feeQtyTotal, tx.TimestampUtc)?.Value : null;
                _networkFees.Add(new NetworkFeeRecord(tx.Id, tx.TimestampUtc, BerlinTime.YearOf(tx.TimestampUtc), asset, feeQtyTotal, value,
                    _settings.NetworkFees == NetworkFeeTreatment.NeutralWithoutProceeds ? TaxTreatment.NetworkFeeNeutral : TaxTreatment.Section23Taxable));
            }

            _transfers.Add(new TransferRecord(match.Out.Id, match.In.Id, asset, match.Out.AccountId, match.In.AccountId, outTotal, inQty, feeQtyTotal, match.Confidence));
            _transit[match.Out.Id] = pieces;
            ConsumeNetworkFee(tx, asset);
            // Falls der Eingang vor der Auszahlung einsortiert wurde (gleicher Zeitstempel), wurde er zurückgestellt.
            if (_pendingIn.Remove(match.In.Id, out var pending)) Materialize(pending, match);
        }

        private readonly Dictionary<Guid, Transaction> _pendingIn = [];

        private sealed record MissingRange(int Count, DateTimeOffset From, DateTimeOffset To);

        private readonly Dictionary<Guid, MissingRange> _missingFuturesRates = [];

        private void ProcessTransferIn(Transaction tx)
        {
            var main = tx.Legs.FirstOrDefault(l => !l.IsFee);
            if (main is null || !IsTracked(main.AssetId)) return;
            if (IsBlocked(tx, main.AssetId)) return;
            if (!_matchByIn.TryGetValue(tx.Id, out var match)) return; // unmatched: Befund bereits erzeugt

            if (_transit.TryGetValue(match.Out.Id, out var pieces)) Materialize(tx, match, pieces);
            else _pendingIn[tx.Id] = tx;
            ConsumeNetworkFee(tx, main.AssetId);
        }

        /// <summary>
        /// Netzwerkgebühr in einem anderen Coin als dem bewegten (etwa Ether für einen Token): Sie geht vom Bestand dieses Coins ab, steuerlich wie jede Netzwerkgebühr.
        /// </summary>
        private void ConsumeNetworkFee(Transaction tx, Guid moved)
        {
            var fee = tx.Legs.FirstOrDefault(l => l.IsFee && l.AssetId != moved);
            if (fee is null || !IsTracked(fee.AssetId) || IsBlocked(tx, fee.AssetId)) return;

            var disposal = _settings.NetworkFees == NetworkFeeTreatment.DisposalAtMarketValue;
            var worth = disposal ? ValueOf(fee.AssetId, fee.Amount, tx.TimestampUtc) : null;
            if (disposal && worth is null) { MissingPrice(tx, fee.AssetId, "Netzwerkgebühr als Veräußerung"); Block(fee.AssetId); return; }

            if (worth is { } v)
            {
                if (!Dispose(tx, tx.AccountId, fee.AssetId, fee.Amount, v.Value, 0m, v.Source, "Netzwerkgebühr (Option b: Veräußerung zum Marktwert)")) return;
            }
            else if (Take(tx, tx.AccountId, fee.AssetId, fee.Amount) is null) return;

            _networkFees.Add(new NetworkFeeRecord(tx.Id, tx.TimestampUtc, BerlinTime.YearOf(tx.TimestampUtc), fee.AssetId, fee.Amount, worth?.Value,
                disposal ? TaxTreatment.Section23Taxable : TaxTreatment.NetworkFeeNeutral));
        }

        private void Materialize(Transaction inTx, TransferMatch match) => Materialize(inTx, match, _transit[match.Out.Id]);

        private void Materialize(Transaction inTx, TransferMatch match, List<TransitPiece> pieces)
        {
            foreach (var p in pieces.Where(p => p.Quantity > 0))
                AddLot(inTx.AccountId, match.AssetId, p.AcquiredAtUtc, p.Quantity, p.CostEur, p.Regime, p.Kind, inTx.Id, inTx.ExternalId, p.FeeEur);
            _transit.Remove(match.Out.Id);
        }

        // ---- Anfangsbestand ----

        private readonly List<OpeningRecord> _openings = [];
        private readonly List<OpeningBalance> _unresolvedOpenings = [];

        /// <summary>
        /// Im Futures-Bereich verschwanden Coins, bevor die Buchungen dort beginnen oder in einer Lücke. Sie sind weg, aber wann und wofür, ist unbekannt:
        /// Sie verlassen den Bestand ohne Verkauf, und ein Hinweis nennt den Zeitraum.
        /// </summary>
        private void RemoveLost(OpeningBalance o)
        {
            SettleFutures();
            var pool = Pool(o.AccountId, o.AssetId);
            _strategy.Consume(Ordered(pool), Math.Min(-o.Quantity, pool.Sum(l => l.Remaining)));
            var key = (o.AccountId, o.AssetId, BerlinTime.YearOf(o.HeldAtUtc));
            if (!_lost.TryGetValue(key, out var spans)) _lost[key] = spans = [];
            spans.Add(new MissingSpan(o.AfterUtc, o.HeldAtUtc, -o.Quantity));
        }

        private readonly Dictionary<(Guid Account, Guid Asset, int Year), List<MissingSpan>> _lost = [];

        /// <summary>Ein Hinweis je Konto, Coin und Jahr, egal an wie vielen Stellen etwas fehlt; die Stellen stehen dabei.</summary>
        private ReviewFinding Lost(Guid account, Guid asset, int year, List<MissingSpan> spans)
        {
            var (first, last, total) = (spans[0], spans[^1], spans.Sum(s => s.Quantity));
            var until = Day(last.UntilUtc);
            var from = first.FromUtc is { } f ? Day(f) : spans.Count > 1 ? Day(first.UntilUtc) : until;
            return new ReviewFinding(FindingKind.MissingFutures,
                $"{(from != until ? $"Zwischen dem {from} und dem {until}" : first.FromUtc is null ? $"Bis zum {until}" : $"Am {until}")} gingen im Futures-Bereich " +
                $"{(spans.Count > 1 ? $"an {spans.Count} Stellen zusammen " : "")}{(total < 1 ? Amount(total) : total.ToString("0.##", German))} {Sym(asset)} ab, zu denen die Buchungen fehlen. Wahrscheinlich sind es Verluste, Gebühren oder Funding. " +
                "Im Bestand sind sie schon abgezogen, in der Futures-Summe fehlen sie. Ein Export der Futures-Buchungen für diesen Zeitraum schließt die Lücke.",
                AssetId: asset, AccountId: account, TaxYear: year, AtUtc: last.UntilUtc, Quantity: total, Spans: spans);
        }

        private static string Amount(decimal quantity) => quantity.ToString("0.########", German);

        private void SeedOpening(OpeningBalance o)
        {
            if (!IsTracked(o.AssetId)) return;
            if (o.Quantity < 0) { RemoveLost(o); return; }
            if (o.Quantity == 0) return;
            var at = o.Purchase?.AcquiredAtUtc ?? o.HeldAtUtc;
            var market = o.Purchase is { CostEur: null } ? ValueOf(o.AssetId, o.Quantity, at) : null;
            if (o.Purchase is null || (o.Purchase.CostEur ?? market?.Value) is not { } cost)
            {
                // Erst fragen, wenn die Antwort gebraucht wird: beim ersten Abgang dieses Coins.
                _unresolvedOpenings.Add(o);
                return;
            }

            _openings.Add(new OpeningRecord(o.AccountId, o.AssetId, o.Quantity, o.HeldAtUtc, at, cost, o.Purchase, market?.Source, o.Origin));
            var first = o.Origin == OpeningOrigin.BeforeExport;
            AddLot(o.AccountId, o.AssetId, at, o.Quantity, cost, RegimeOf(o.AssetId, at), LotKind.Opening,
                first ? Id("opening", o.AccountId, o.AssetId) : Id("opening", o.AccountId, o.AssetId, o.HeldAtUtc.UtcTicks),
                (first ? "Anfangsbestand" : "Zugang ohne Beleg") + (o.Purchase.IsEstimate ? " (geschätzt)" : " (eigene Angabe)"));
        }

        /// <summary>
        /// Braucht der Abgang Coins, deren Kauf noch offen ist, wird das gemeldet und das Asset gestoppt. Ein Anfangsbestand kommt immer zuerst dran,
        /// ein späterer Zugang erst, wenn die Coins davor nicht reichen.
        /// </summary>
        private bool OpeningUnresolved(Transaction tx, Guid asset, decimal quantity)
        {
            var o = _unresolvedOpenings.Where(o => o.AccountId == tx.AccountId && o.AssetId == asset).OrderBy(o => o.HeldAtUtc).FirstOrDefault(o =>
                o.Origin == OpeningOrigin.BeforeExport
                || Pool(o.AccountId, asset).Where(l => l.AcquiredAtUtc < o.HeldAtUtc).Sum(l => l.Remaining) + Dust < quantity);
            if (o is null) return false;
            _unresolvedOpenings.Remove(o);
            if (o.Purchase is null)
                Finding(o.Origin == OpeningOrigin.BeforeExport ? FindingKind.UnknownAcquisition : FindingKind.UnknownInflow,
                    $"{Reason(o)} Kaufdatum und Kaufpreis fehlen. Es wird nie 0 EUR angenommen.", tx, asset, o.HeldAtUtc, o.Quantity);
            else
                MissingPrice(tx, asset, "Kauf des Anfangsbestands", o.Purchase.AcquiredAtUtc ?? o.HeldAtUtc, o.Quantity);
            Block(asset);
            return true;
        }

        private string Reason(OpeningBalance o)
        {
            var coins = $"{o.Quantity.ToString("0.########", German)} {Sym(o.AssetId)}";
            var day = Day(o.HeldAtUtc);
            return o.Origin switch
            {
                OpeningOrigin.MissingRows when o.AfterUtc is { } after => Day(after) == day
                    ? $"Am {day} stieg der Bestand laut Datei um {coins}, ohne dass die Datei einen Kauf oder eine Einzahlung nennt."
                    : $"Zwischen dem {Day(after)} und dem {day} stieg der Bestand laut Datei um {coins}, ohne dass die Datei einen Kauf oder eine Einzahlung nennt.",
                OpeningOrigin.OtherArea => $"Am {day} kamen {coins} aus einem anderen Bereich der Plattform (z. B. Funding, Earn, Futures) in den Spot-Bereich. Wie sie dorthin kamen, steht nicht in der Datei.",
                OpeningOrigin.FuturesWallet => $"Im Futures-Bereich lagen am {day} {coins} mehr, als die Buchungen erklären.",
                OpeningOrigin.ReviewedBooking => $"Am {day} kamen {coins} über eine Buchung dazu, die du nur als geprüft bestätigt hast. Ohne Kaufpreis zählen sie nicht mit.",
                _ => $"{coins} lagen am {day} schon auf dem Konto.",
            };
        }

        private static readonly System.Globalization.CultureInfo German = System.Globalization.CultureInfo.GetCultureInfo("de-DE");

        private static string Day(DateTimeOffset at) => BerlinTime.DateOf(at).ToString("dd.MM.yyyy", German);

        /// <summary>
        /// Reicht der Bestand nicht, gilt für den fehlenden Rest die Angabe des Nutzers zu genau diesem Abgang. Taucht der Kauf später doch in einer Datei auf,
        /// fehlt nichts mehr, und die Angabe bleibt ohne Wirkung.
        /// </summary>
        private decimal FillUnexplained(Transaction tx, Guid asset, decimal needed, decimal held)
        {
            var missing = needed - held;
            var stated = input.Openings.FirstOrDefault(o => o.Origin == OpeningOrigin.Unexplained && o.AccountId == tx.AccountId && o.AssetId == asset
                && o.HeldAtUtc == tx.TimestampUtc && o.Quantity + Dust >= missing);
            if (stated?.Purchase is not { } purchase) return held;
            SeedOpening(stated with { Quantity = missing, Purchase = purchase with { CostEur = purchase.CostEur * missing / stated.Quantity } });
            return Pool(tx.AccountId, asset).Sum(l => l.Remaining);
        }

        // ---- Lots ----

        private List<LotState> Pool(Guid account, Guid asset)
        {
            if (!_lots.TryGetValue((account, asset), out var list)) _lots[(account, asset)] = list = [];
            return list;
        }

        /// <summary>Verbrauchsreihenfolge: nach Anschaffungsdatum (FIFO), optional Neubestand zuerst.</summary>
        private IReadOnlyList<LotState> Ordered(List<LotState> pool)
        {
            var q = pool.Where(l => l.Remaining > 0);
            q = _settings.RegimeOrder == RegimeOrder.NeuFirst
                ? q.OrderByDescending(l => l.Regime == TaxRegime.Neu).ThenBy(l => l.AcquiredAtUtc).ThenBy(l => l.Sequence)
                : q.OrderBy(l => l.AcquiredAtUtc).ThenBy(l => l.Sequence);
            return q.ToList();
        }

        private void Acquire(Transaction tx, Guid asset, decimal qty, decimal costEur, LotKind kind, DateTimeOffset at, decimal acquisitionFeeEur = 0m) =>
            AddLot(tx.AccountId, asset, at, qty, costEur, RegimeOf(asset, at), kind, tx.Id, tx.ExternalId, acquisitionFeeEur);

        private void AddLot(
            Guid account, Guid asset, DateTimeOffset at, decimal qty, decimal cost, TaxRegime regime, LotKind kind, Guid txId, string? externalId,
            decimal acquisitionFeeEur = 0m)
        {
            var seq = ++_sequence;
            Pool(account, asset).Add(new LotState
            {
                Id = Id("lot", txId, asset, account, seq), Sequence = seq, AccountId = account, AssetId = asset,
                AcquiredAtUtc = at, AcquiredBerlinDate = BerlinTime.DateOf(at), Quantity = qty, CostEur = cost,
                Regime = regime, Kind = kind, SourceTransactionId = txId, SourceExternalId = externalId,
                Remaining = qty, RemainingCost = cost, AcquisitionFeeEur = acquisitionFeeEur, RemainingFee = acquisitionFeeEur,
            });
        }

        /// <summary>Nimmt eine Menge aus dem Bestand. Fehlt etwas davon, wird nichts entnommen, das Asset gestoppt und <c>null</c> geliefert.</summary>
        private IReadOnlyList<LotSlice>? Take(Transaction tx, Guid account, Guid asset, decimal qty)
        {
            if (OpeningUnresolved(tx, asset, qty)) return null;
            var pool = Pool(account, asset);
            var held = pool.Sum(l => l.Remaining);
            if (held + Dust < qty) held = FillUnexplained(tx, asset, qty, held);
            if (held + Dust < qty)
            {
                NegativeHolding(tx, asset, qty, held);
                return null;
            }

            return _strategy.Consume(Ordered(pool), Math.Min(qty, held));
        }

        /// <summary>Verbraucht Lots und erzeugt je Lot einen Disposal-Datensatz. Bei fehlendem Bestand wird nichts gebucht und das Asset gestoppt.</summary>
        private bool Dispose(Transaction tx, Guid account, Guid asset, decimal qty, decimal proceedsEur, decimal feeEur, string priceSource, string? note)
        {
            if (Take(tx, account, asset, qty) is not { } slices) return false;
            var proceedsLeft = proceedsEur;
            var feeLeft = feeEur;
            var qtyLeft = qty;

            for (var i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                var last = i == slices.Count - 1;
                var proceeds = last ? proceedsLeft : proceedsEur * s.Quantity / qty;
                var fee = last ? feeLeft : feeEur * s.Quantity / qty;
                proceedsLeft -= proceeds;
                feeLeft -= fee;
                qtyLeft -= s.Quantity;
                _disposals.Add(MakeDisposal(tx, s.Lot, s.Quantity, proceeds, s.CostEur, fee, priceSource, note, s.FeeEur));
            }

            return true;
        }

        private DisposalRecord MakeDisposal(
            Transaction tx, LotState lot, decimal qty, decimal proceeds, decimal cost, decimal fee, string priceSource, string? note, decimal acquisitionFee = 0m)
        {
            var saleDate = BerlinTime.DateOf(tx.TimestampUtc);
            var years = (int)input.Law.Get("HoldingPeriodYears", saleDate.Year);
            var free = HoldingPeriod.TaxFreeFrom(lot.AcquiredBerlinDate, years);
            var within = saleDate < free;

            var treatment = lot.Regime == TaxRegime.Neu && _settings.ApplyReform2027 ? TaxTreatment.ReformCapital
                : within ? TaxTreatment.Section23Taxable : TaxTreatment.TaxFreeAfterHoldingPeriod;

            return new DisposalRecord(
                Id("disposal", tx.Id, lot.Id, qty, _disposals.Count), tx.Id, tx.ExternalId, tx.TimestampUtc, saleDate.Year,
                tx.AccountId, lot.AssetId, lot.Id, qty, proceeds, cost, fee, proceeds - cost - fee,
                lot.AcquiredAtUtc, HoldingPeriod.Days(lot.AcquiredBerlinDate, saleDate), free, within, lot.Regime, treatment, priceSource, note, acquisitionFee);
        }

        private static LotRecord ToRecord(LotState l)
        {
            var free = HoldingPeriod.TaxFreeFrom(l.AcquiredBerlinDate);
            return new LotRecord(l.Id, l.Sequence, l.AccountId, l.AssetId, l.AcquiredAtUtc, l.AcquiredBerlinDate, l.Quantity, l.Remaining,
                l.CostEur, l.RemainingCost, l.Regime, free, l.Kind, l.SourceTransactionId, l.SourceExternalId);
        }

        private void NegativeHolding(Transaction tx, Guid asset, decimal needed, decimal held)
        {
            // Fehlt zum angegebenen Kaufdatum nur der Kurs, ist genau das der offene Punkt.
            if (_unresolvedOpenings.FirstOrDefault(o => o.Origin == OpeningOrigin.Unexplained && o.AccountId == tx.AccountId && o.AssetId == asset) is { } open)
            {
                _unresolvedOpenings.Remove(open);
                MissingPrice(tx, asset, "Kauf der fehlenden Coins", open.Purchase!.AcquiredAtUtc ?? open.HeldAtUtc, open.Quantity);
            }
            else
                Finding(FindingKind.NegativeHolding,
                    $"Am {Day(tx.TimestampUtc)} gingen {needed.ToString("0.########", German)} {Sym(asset)} ab, in den Daten stehen davor aber nur {held.ToString("0.########", German)}. " +
                    $"Woher die übrigen {(needed - held).ToString("0.########", German)} kamen, geht aus keiner Datei hervor ({Describe(tx)}). " +
                    "Die Berechnung für diesen Coin wartet; es wird nie mit 0 EUR Kosten weitergerechnet, ohne dass du es entscheidest.",
                    tx, asset, tx.TimestampUtc, needed - held);
            Block(asset);
        }

        private void MissingPrice(Transaction tx, Guid asset, string purpose, DateTimeOffset? at = null, decimal? quantity = null)
        {
            var when = at ?? tx.TimestampUtc;
            Finding(FindingKind.MissingPrice, $"EUR-Kurs für {Sym(asset)} fehlt ({purpose}, {when:yyyy-MM-dd HH:mm}Z). Es wird nie 0 EUR angenommen.", tx, asset, when, quantity);
        }
    }
}
