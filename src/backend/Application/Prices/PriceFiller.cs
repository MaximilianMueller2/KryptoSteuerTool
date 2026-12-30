using System.Collections.Concurrent;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Prices;

/// <param name="Added">Neu gespeicherte Kurse.</param>
/// <param name="Problem">Verständlicher Grund, wenn eine Kursquelle nicht erreichbar war.</param>
public sealed record PriceFillResult(int Added, string? Problem);

/// <summary>Merkt sich über Anfragen hinweg, wofür es keinen Kurs gibt, damit nicht jeder Aufruf dieselben Börsen fragt.</summary>
public sealed class PriceFillState
{
    internal static readonly TimeSpan RetryAfter = TimeSpan.FromHours(6);

    internal SemaphoreSlim Gate { get; } = new(1, 1);
    internal ConcurrentDictionary<(Guid Asset, DateTimeOffset At), DateTimeOffset> NotFound { get; } = new();
}

/// <summary>
/// Ermittelt fehlende EUR-Kurse selbst: USD-Stablecoins und fremde Währungen über die EZB, alle anderen Coins über die Kurshistorie der Börsen, zuerst die des Kontos.
/// Gerechnet und nachgeladen wird abwechselnd, weil ein gelöster Punkt den nächsten erst sichtbar macht. Jeder Kurs wird mit seiner Quelle gespeichert.
/// Findet sich nichts, bleibt der Punkt offen und lässt sich von Hand eintragen; es wird nie 0 EUR angenommen.
/// </summary>
public sealed class PriceFiller(
    TaxRunService taxRuns, PriceService prices, IPriceStore store, IAccountRepository accounts, IEcbRateSource ecb, IEnumerable<IMarketPriceSource> markets,
    PriceFillState state, TimeProvider clock, ILogger<PriceFiller> logger)
{
    /// <summary>Anfang der Quellenangabe aller selbst ermittelten Börsenkurse; von Hand eingetragene Kurse gehen ihnen vor.</summary>
    public const string SourcePrefix = "Börsenkurs ";

    /// <summary>
    /// Ende der Quellenangabe von Tageskursen für Futures, die in einem Coin abgerechnet werden. Finanzierungskosten fallen dort bis zu stündlich an; ein Tageskurs je Buchung
    /// genügt, gilt aber nur für sie und nie für einen Kauf oder Verkauf kurz danach.
    /// </summary>
    public const string FuturesDay = ", Tageskurs für Futures";

    private const int MaxRounds = 40;
    private const int Parallel = 4;
    private static readonly TimeSpan MaxSwapDistance = TimeSpan.FromDays(3);

    private sealed record Want(Guid AssetId, DateTimeOffset At, IReadOnlyList<Guid> Candidates, string? Platform, Swap? Swap = null);

    /// <summary>Tausch, aus dem sich der Kurs ableiten lässt: 1 Coin war <c>Ratio</c> des anderen wert.</summary>
    private sealed record Swap(Guid Other, DateTimeOffset At, decimal Ratio);

    private sealed class Attempt
    {
        public bool EcbTried;
        public bool EcbFailed;
        public ConcurrentDictionary<string, bool> Unreachable { get; } = new(StringComparer.Ordinal);
    }

    public async Task<PriceFillResult> FillAsync(CancellationToken cancellationToken)
    {
        // Nacheinander: zwei gleichzeitige Läufe würden dieselben Kurse laden und speichern.
        await state.Gate.WaitAsync(cancellationToken);
        try
        {
            var platforms = (await accounts.ListAsync(cancellationToken)).ToDictionary(a => a.Id, a => a.Platform);
            var attempt = new Attempt();
            var asked = new HashSet<(Guid, DateTimeOffset)>();
            var added = 0;
            var futuresTried = false;
            for (var round = 0; round < MaxRounds; round++)
            {
                var data = await taxRuns.DataAsync(cancellationToken);
                var computed = await taxRuns.ComputeAsync(TaxRunRequest.Current(clock), cancellationToken);
                var wants = Wants(computed, data, platforms).Where(w => !asked.Contains((w.AssetId, w.At)) && !KnownMissing(w)).ToList();
                var futures = futuresTried ? [] : OpenFutures(computed, data);
                if (!attempt.EcbTried && NeedsEcb(computed, data, [.. wants.Select(w => w.At), .. futures.Select(f => f.At)]))
                {
                    added += await LoadEcbAsync(attempt, cancellationToken);
                    continue;
                }

                futuresTried = true;
                if (futures.Count > 0 && await FillFuturesAsync(futures, data, platforms, attempt, cancellationToken) is var filled and > 0)
                {
                    added += filled;
                    continue;
                }

                if (wants.Count == 0) break;
                foreach (var w in wants) asked.Add((w.AssetId, w.At));

                var found = new ConcurrentBag<Price>();
                await System.Threading.Tasks.Parallel.ForEachAsync(wants,
                    new ParallelOptions { MaxDegreeOfParallelism = Parallel, CancellationToken = cancellationToken },
                    async (want, ct) =>
                    {
                        if (await FindAsync(want, data, attempt, ct) is { } price) found.Add(price);
                        // Nur merken, wenn wirklich alle Quellen geantwortet haben.
                        else if (attempt.Unreachable.IsEmpty && !attempt.EcbFailed) state.NotFound[(want.AssetId, want.At)] = clock.GetUtcNow();
                    });
                if (found.IsEmpty) break;
                added += await store.UpsertAsync(found.GroupBy(p => (p.AssetId, p.TimestampUtc, p.Source)).Select(g => g.First()).ToList(), cancellationToken);
            }

            return new PriceFillResult(added, Problem(attempt));
        }
        finally
        {
            state.Gate.Release();
        }
    }

    private static string? Problem(Attempt attempt)
    {
        var names = attempt.Unreachable.Keys.Order(StringComparer.Ordinal).ToList();
        if (attempt.EcbFailed) names.Insert(0, "Europäische Zentralbank");
        return names.Count == 0 ? null : $"Nicht erreichbar: {string.Join(", ", names)}. Prüfe deine Internetverbindung.";
    }

    /// <summary>Futures, die in einem schwankenden Coin abgerechnet sind und noch keinen Kurs haben.</summary>
    private List<(Guid Asset, DateTimeOffset At, Guid Account)> OpenFutures(TaxRunService.ComputedRun computed, TaxData data) =>
        computed.Input.Transactions
            .Where(t => t.Status == TransactionStatus.Ok && t.Type is TransactionType.FuturesPnL or TransactionType.FundingFee or TransactionType.Liquidation or TransactionType.Fee)
            .SelectMany(t => t.Legs.Select(l => l.AssetId).Distinct().Select(a => (Asset: a, At: t.TimestampUtc, Account: t.AccountId)))
            .Where(x => data.AssetsById[x.Asset].Class is AssetClass.Crypto or AssetClass.Stablecoin && !FollowsEcb(x.Asset, data)
                && data.PriceBook.Find(x.Asset, x.At) is null && !KnownMissing(x.Asset, x.At))
            .ToList();

    /// <summary>Tageskurse für diese Futures: je Coin eine Reihe statt einer Frage je Buchung.</summary>
    private async Task<int> FillFuturesAsync(
        List<(Guid Asset, DateTimeOffset At, Guid Account)> open, TaxData data, Dictionary<Guid, string> platforms, Attempt attempt, CancellationToken cancellationToken)
    {
        var found = new List<Price>();
        foreach (var coin in open.GroupBy(x => x.Asset))
        {
            var missing = coin.DistinctBy(x => x.At).ToDictionary(x => x.At, x => DateOnly.FromDateTime(x.At.UtcDateTime));
            var own = platforms.GetValueOrDefault(coin.First().Account);
            foreach (var market in markets.OrderBy(m => !m.Platform.Equals(own, StringComparison.OrdinalIgnoreCase)))
            {
                if (missing.Count == 0) break;
                if (attempt.Unreachable.ContainsKey(market.Platform)) continue;
                var closes = await DailyAsync(market, data.AssetsById[coin.Key].Symbol, missing.Values.Min(), missing.Values.Max(), attempt, cancellationToken);
                foreach (var (at, day) in missing.ToList())
                    if (closes.TryGetValue(day, out var close) && InEur(new MarketPrice(close, market.DailyQuote, at, "", ""), data) is { } eur && eur > 0)
                    {
                        found.Add(new Price
                        {
                            AssetId = coin.Key, TimestampUtc = at, EurPrice = decimal.Round(eur, 18),
                            Source = $"{SourcePrefix}{market.Platform} {data.AssetsById[coin.Key].Symbol}/{market.DailyQuote}{(market.DailyQuote == "EUR" ? "" : " × EZB-Kurs")}{FuturesDay}",
                        });
                        missing.Remove(at);
                    }
            }

            if (attempt.Unreachable.IsEmpty && !attempt.EcbFailed)
                foreach (var at in missing.Keys) state.NotFound[(coin.Key, at)] = clock.GetUtcNow();
        }

        return found.Count == 0 ? 0 : await store.UpsertAsync(found, cancellationToken);
    }

    private async Task<Dictionary<DateOnly, decimal>> DailyAsync(IMarketPriceSource market, string symbol, DateOnly from, DateOnly to, Attempt attempt, CancellationToken cancellationToken)
    {
        try
        {
            return (await market.DailyAsync(symbol, from, to, cancellationToken)).Where(c => c.Price > 0).GroupBy(c => c.Day).ToDictionary(g => g.Key, g => g.First().Price);
        }
        catch (Exception ex) when (IsUnreachable(ex, cancellationToken))
        {
            logger.LogWarning("Tageskurse von {Market} nicht abrufbar: {Message}", market.Platform, ex.Message);
            attempt.Unreachable[market.Platform] = true;
            return [];
        }
    }

    private bool KnownMissing(Want w) => KnownMissing(w.AssetId, w.At);

    private bool KnownMissing(Guid asset, DateTimeOffset at) => state.NotFound.TryGetValue((asset, at), out var asked) && clock.GetUtcNow() - asked < PriceFillState.RetryAfter;

    /// <summary>Fehlt der EZB-Kurs für einen USD-Stablecoin oder eine fremde Währung (auch in der Sammelmeldung der Futures) oder für die Umrechnung eines Börsenkurses?</summary>
    private static bool NeedsEcb(TaxRunService.ComputedRun computed, TaxData data, IReadOnlyList<DateTimeOffset> times) =>
        (Dollar(data) is { } stable && times.Any(t => data.PriceBook.Find(stable.Id, t) is null))
        || computed.Result.Findings.Any(f => f.Kind == FindingKind.MissingPrice && f.AssetId is { } id
            && (FollowsEcb(id, data) || SwapCandidates(f, computed, data).Any(c => FollowsEcb(c, data))));

    private async Task<int> LoadEcbAsync(Attempt attempt, CancellationToken cancellationToken)
    {
        attempt.EcbTried = true;
        try
        {
            return (await prices.ImportEcbAsync(await ecb.FetchCsvAsync(cancellationToken), cancellationToken)).PricesStored;
        }
        catch (Exception ex) when (IsUnreachable(ex, cancellationToken) || ex is InvalidDataException or FormatException)
        {
            logger.LogWarning(ex, "Abruf der EZB-Kurse fehlgeschlagen");
            attempt.EcbFailed = true;
            return 0;
        }
    }

    private static List<Want> Wants(TaxRunService.ComputedRun computed, TaxData data, Dictionary<Guid, string> platforms)
    {
        var wants = new Dictionary<(Guid, DateTimeOffset), Want>();
        foreach (var f in computed.Result.Findings)
        {
            if (f.AssetId is not { } asset || f.AtUtc is not { } at || f.Kind is not (FindingKind.MissingPrice or FindingKind.UnknownAcquisition or FindingKind.UnknownInflow)) continue;
            // Für die offene Frage nach dem Kauf hilft der Kurs des ersten bekannten Tags als Vorschlag.
            if (f.Kind is FindingKind.UnknownAcquisition or FindingKind.UnknownInflow && computed.Input.Prices.Find(asset, at) is not null) continue;
            var candidates = f.Kind == FindingKind.MissingPrice ? SwapCandidates(f, computed, data) : [asset];
            // Stablecoins und fremde Währungen bewertet die EZB, nicht eine Börse.
            if (data.AssetsById[asset].Class == AssetClass.Fiat) continue;
            candidates = candidates.Where(c => !FollowsEcb(c, data)).ToList();
            if (candidates.Count > 0)
                wants.TryAdd((asset, at), new Want(asset, at, candidates, f.AccountId is { } a ? platforms.GetValueOrDefault(a) : null,
                    f.Kind is FindingKind.UnknownAcquisition or FindingKind.UnknownInflow ? SwapOf(f, asset, at, data) : null));
        }

        return [.. wants.Values];
    }

    /// <summary>Bei einem Tausch genügt der Kurs eines der beiden Coins: zuerst der des erhaltenen (wie in der Berechnung), sonst der des hingegebenen.</summary>
    private static IReadOnlyList<Guid> SwapCandidates(ReviewFinding f, TaxRunService.ComputedRun computed, TaxData data)
    {
        var asset = f.AssetId!.Value;
        if (f.TransactionId is not { } id || data.TransactionsById.GetValueOrDefault(id) is not { } tx || f.AtUtc != tx.TimestampUtc) return [asset];
        var main = tx.Legs.Where(l => !l.IsFee).Select(l => l.AssetId).ToList();
        return main.Contains(asset) && tx.Type is TransactionType.Buy or TransactionType.Sell or TransactionType.Trade
            ? main.Where(a => computed.Input.Assets[a].Class is AssetClass.Crypto or AssetClass.Stablecoin).OrderBy(a => a != asset).Distinct().ToList()
            : [asset];
    }

    /// <summary>
    /// Umbenannte oder eingestellte Coins (z. B. FTM nach S) haben oft an keiner Börse mehr einen Kurs. Wurde der Bestand kurz darauf getauscht,
    /// ergibt sich der Wert aus dem erhaltenen Coin.
    /// </summary>
    private static Swap? SwapOf(ReviewFinding f, Guid asset, DateTimeOffset at, TaxData data)
    {
        if (f.TransactionId is not { } id || data.TransactionsById.GetValueOrDefault(id) is not { } tx || (tx.TimestampUtc - at).Duration() > MaxSwapDistance) return null;
        var main = tx.Legs.Where(l => !l.IsFee).ToList();
        return main.SingleOrDefault(l => l.AssetId == asset && l.Direction == LegDirection.Out)?.Amount is { } given and > 0
            && main.Where(l => l.AssetId != asset).ToList() is [{ Direction: LegDirection.In, Amount: > 0 } received] ? new Swap(received.AssetId, tx.TimestampUtc, received.Amount / given) : null;
    }

    private async Task<Price?> FindAsync(Want want, TaxData data, Attempt attempt, CancellationToken cancellationToken)
    {
        if (await FindOnMarketsAsync(want, data, attempt, cancellationToken) is { } price) return price;
        if (want.Swap is not { } swap) return null;
        var other = data.PriceBook.Find(swap.Other, swap.At);
        var found = other is null
            ? await FindOnMarketsAsync(new Want(swap.Other, swap.At, [swap.Other], want.Platform), data, attempt, cancellationToken) : null;
        if ((other?.EurPrice ?? found?.EurPrice) is not { } eur) return null;
        var origin = (other?.Source ?? found!.Source).Replace(SourcePrefix, "", StringComparison.Ordinal);
        return new Price
        {
            AssetId = want.AssetId, TimestampUtc = want.At, EurPrice = decimal.Round(eur * swap.Ratio, 18),
            Source = $"{SourcePrefix}abgeleitet aus dem Tausch in {data.AssetsById[swap.Other].Symbol} am {BerlinTime.DateOf(swap.At):dd.MM.yyyy} ({origin})",
        };
    }

    private async Task<Price?> FindOnMarketsAsync(Want want, TaxData data, Attempt attempt, CancellationToken cancellationToken)
    {
        var ordered = markets.OrderBy(m => !m.Platform.Equals(want.Platform, StringComparison.OrdinalIgnoreCase)).ToList();
        // Erst der genaue Zeitpunkt auf allen Wegen, dann der nächstliegende Kurs.
        foreach (var nearest in new[] { false, true })
            foreach (var candidate in want.Candidates)
                foreach (var market in ordered)
                {
                    if (attempt.Unreachable.ContainsKey(market.Platform)) continue;
                    try
                    {
                        if (await market.FindAsync(data.AssetsById[candidate].Symbol, want.At, nearest, cancellationToken) is { } p && InEur(p, data) is { } eur && eur > 0)
                            return new Price
                            {
                                AssetId = candidate, TimestampUtc = want.At, EurPrice = decimal.Round(eur, 18),
                                Source = $"{SourcePrefix}{p.Market}, {p.Precision}{(p.Quote == "EUR" ? "" : " × EZB-Kurs")}",
                            };
                    }
                    catch (Exception ex) when (IsUnreachable(ex, cancellationToken))
                    {
                        logger.LogWarning("Kurshistorie von {Market} nicht abrufbar: {Message}", market.Platform, ex.Message);
                        attempt.Unreachable[market.Platform] = true;
                    }
                }

        return null;
    }

    /// <summary>USDT gilt wie überall in der App als US-Dollar und wird mit dem EZB-Kurs des Tages umgerechnet.</summary>
    private static decimal? InEur(MarketPrice p, TaxData data)
    {
        if (p.Quote == "EUR") return p.Price;
        return Dollar(data) is { } stable ? data.PriceBook.Find(stable.Id, p.QuotedAtUtc)?.EurPrice * p.Price : null;
    }

    private static Asset? Dollar(TaxData data) => data.Assets.FirstOrDefault(a => PriceService.EcbCurrency(a) == "USD");

    private static bool FollowsEcb(Guid asset, TaxData data) => PriceService.EcbCurrency(data.AssetsById[asset]) is not null;

    private static bool IsUnreachable(Exception ex, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
