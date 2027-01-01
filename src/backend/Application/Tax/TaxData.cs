using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Pricing;
using KryptoSteuer.TaxEngine.Rules;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Tax;

/// <summary>
/// Alle Eingabedaten der Steuerberechnung zu einem Stand der Datenbank, dazu die daraus bereits gerechneten Ergebnisse der Engine.
/// Wird von mehreren Anfragen gleichzeitig gelesen und nie verändert.
/// </summary>
public sealed class TaxData
{
    /// <summary>So viele Rechnungen (Jahr, Konten, Einstellungen) bleiben im Speicher; danach beginnt die Sammlung neu.</summary>
    private const int MaxRuns = 24;

    /// <summary>
    /// Kurse schwankender Coins gelten nur für Buchungen kurz danach; Tageskurse der EZB für Stablecoins überbrücken dagegen Wochenenden.
    /// </summary>
    private static readonly TimeSpan CoinPriceMaxAge = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<string, Lazy<EngineRun>> _runs = new(StringComparer.Ordinal);
    private readonly InMemoryPriceBook _prices = new();
    private readonly Lazy<byte[]> _shared;

    public TaxData(
        IReadOnlyList<Transaction> transactions, IReadOnlyList<Asset> assets, IReadOnlyList<Price> prices, IReadOnlyList<ReviewDecision> decisions,
        IReadOnlyList<OpeningBalance>? openings = null)
    {
        Openings = openings ?? [];
        TransactionsById = transactions.ToDictionary(t => t.Id);
        (Transactions, Assets, Prices, Decisions) = (transactions, assets, prices, decisions);
        _shared = new Lazy<byte[]>(SharedText);
        AssetsById = assets.ToDictionary(a => a.Id);
        // Bei gleichem Zeitpunkt gilt der zuletzt hinzugefügte: Von Hand eingetragene Kurse gehen selbst ermittelten vor.
        foreach (var p in prices.OrderBy(p => !p.Source.StartsWith(PriceFiller.SourcePrefix, StringComparison.Ordinal)).ThenBy(p => p.Source, StringComparer.Ordinal))
            _prices.Add(p.AssetId, p.TimestampUtc, p.EurPrice, p.Source, 
                p.Source.EndsWith(PriceFiller.FuturesDay, StringComparison.Ordinal) ? TimeSpan.Zero : AssetsById.GetValueOrDefault(p.AssetId)?.Class == AssetClass.Crypto ? CoinPriceMaxAge : null);
        EngineDecisions = new EngineDecisions(
            decisions.Where(d => d is { Kind: ReviewDecisionKind.TransferToOwnAccount, TargetAccountId: not null }).ToDictionary(d => d.TransactionId, d => d.TargetAccountId!.Value),
            decisions.Where(d => d.Kind == ReviewDecisionKind.Acknowledged).Select(d => d.TransactionId).ToHashSet());
        DecisionNotes = decisions.Where(d => !string.IsNullOrWhiteSpace(d.Note)).GroupBy(d => d.TransactionId)
            .ToDictionary(g => g.Key, g => g.OrderBy(d => d.CreatedAtUtc).Last().Note!);
    }

    public IReadOnlyList<Transaction> Transactions { get; }
    public IReadOnlyDictionary<Guid, Transaction> TransactionsById { get; }
    public IReadOnlyList<Asset> Assets { get; }
    /// <summary>Bestände vor der ersten Buchung, mit der Entscheidung des Nutzers oder dem automatischen Ansatz.</summary>
    public IReadOnlyList<OpeningBalance> Openings { get; }
    public IPriceBook PriceBook => _prices;
    public IReadOnlyDictionary<Guid, Asset> AssetsById { get; }
    public IReadOnlyList<Price> Prices { get; }
    public IReadOnlyList<ReviewDecision> Decisions { get; }
    public EngineDecisions EngineDecisions { get; }
    public IReadOnlyDictionary<Guid, string> DecisionNotes { get; }

    /// <summary>
    /// Rechnung der Engine für diese Konten und Einstellungen; mit <paramref name="throughYear"/> nur Buchungen bis zu dessen Ende (Europe/Berlin).
    /// Angaben, die erst die Jahressumme betreffen (z. B. Verlustvortrag), gehören nicht dazu, deshalb teilen sich Vorschau, Prüfung und Steuererklärung eine Rechnung.
    /// </summary>
    public EngineRun Run(TaxRunRequest request, int? throughYear)
    {
        var accounts = request.AccountIds is null ? "alle" : string.Join(',', request.AccountIds.Order());
        var key = string.Create(CultureInfo.InvariantCulture,
            $"{throughYear}|{accounts}|{request.ApplyReform2027}|{request.Method}|{request.RegimeOrder}|{request.NetworkFees}|{request.Airdrops}|{JsonSerializer.Serialize(request.NotTauschkrypto)}");
        if (_runs.Count >= MaxRuns && !_runs.ContainsKey(key)) _runs.Clear();
        return _runs.GetOrAdd(key, _ => new Lazy<EngineRun>(() => Execute(request, throughYear))).Value;
    }

    private EngineRun Execute(TaxRunRequest request, int? throughYear)
    {
        // Obergrenze einmal ausrechnen statt je Buchung die Zeitzone umzurechnen.
        var end = throughYear is { } y ? BerlinTime.ToUtc(new DateOnly(y + 1, 1, 1), TimeOnly.MinValue) : DateTimeOffset.MaxValue;
        var transactions = Transactions.Where(t => t.TimestampUtc < end && request.Includes(t.AccountId)).ToList();
        var openings = Openings.Where(o => o.HeldAtUtc < end && request.Includes(o.AccountId)).ToList();
        var book = new RecordingPriceBook(_prices);
        var settings = request.ToSettings();
        // Was am 31.12. losging und am 1.1. ankam, ist ein Transfer und keine Auszahlung ins Ungewisse.
        var arrivals = throughYear is null ? [] : Transactions.Where(t => t.TimestampUtc >= end && t.TimestampUtc < end + settings.TransferWindow
            && t.Type is TransactionType.TransferIn or TransactionType.Deposit && request.Includes(t.AccountId)).ToList();
        var input = TaxEngineInput.Create(transactions, Assets, book, settings) with { Decisions = EngineDecisions, Openings = openings, Arrivals = arrivals };
        var result = TaxCalculator.Calculate(input);
        var arrived = result.Transfers.Select(t => t.InTransactionId).ToHashSet();
        List<Transaction> used = [.. transactions, .. arrivals.Where(t => arrived.Contains(t.Id))];
        // Spätere Kursabfragen (z. B. im Bericht) gehören nicht in den Kursnachweis dieser Rechnung.
        return new EngineRun(input with { Prices = _prices }, result, book.Uses.ToList(), new Lazy<byte[]>(() => TransactionText(used, openings)), _shared);
    }

    // ---- Text für die Prüfsumme: Buchungen, Assets, Kurse, Entscheidungen; feste Reihenfolge, damit gleiche Eingaben gleiche Prüfsummen ergeben. ----

    private static byte[] TransactionText(List<Transaction> transactions, List<OpeningBalance> openings)
    {
        var sb = new StringBuilder();
        foreach (var t in transactions.OrderBy(t => t.TimestampUtc).ThenBy(t => t.ExternalId, StringComparer.Ordinal).ThenBy(t => t.Id))
        {
            sb.Append("tx|").Append(t.Id).Append('|').Append(t.Type).Append('|').Append(t.TimestampUtc.UtcTicks).Append('|').Append(t.AccountId)
              .Append('|').Append(t.Status).Append('|').Append(t.ExternalId).Append('|');
            foreach (var l in t.Legs.OrderBy(l => l.Id))
                sb.Append(l.AssetId).Append(':').Append(l.Direction).Append(':').Append(l.Amount.ToString(CultureInfo.InvariantCulture)).Append(l.IsFee ? "F" : "L").Append(';');
            sb.Append('\n');
        }

        foreach (var o in openings.OrderBy(o => o.AccountId).ThenBy(o => o.AssetId).ThenBy(o => o.HeldAtUtc).ThenBy(o => o.Origin))
            sb.Append("opening|").Append(o.AccountId).Append('|').Append(o.AssetId).Append('|').Append(o.Quantity.ToString(CultureInfo.InvariantCulture))
              .Append('|').Append(o.HeldAtUtc.UtcTicks).Append('|').Append(o.Purchase is null ? "offen" : "bekannt").Append('|')
              .Append(o.Purchase?.AcquiredAtUtc?.UtcTicks).Append('|').Append(o.Purchase?.CostEur?.ToString(CultureInfo.InvariantCulture))
              .Append(o.Origin == OpeningOrigin.BeforeExport ? "" : "|" + o.Origin).Append('\n');

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private byte[] SharedText()
    {
        var sb = new StringBuilder();
        foreach (var a in Assets.OrderBy(a => a.Id)) sb.Append("asset|").Append(a.Id).Append('|').Append(a.Symbol).Append('|').Append(a.Class).Append('\n');
        foreach (var p in Prices.OrderBy(p => p.AssetId).ThenBy(p => p.TimestampUtc).ThenBy(p => p.Source, StringComparer.Ordinal))
            sb.Append("price|").Append(p.AssetId).Append('|').Append(p.TimestampUtc.UtcTicks).Append('|').Append(p.EurPrice.ToString(CultureInfo.InvariantCulture)).Append('|').Append(p.Source).Append('\n');
        foreach (var d in Decisions.OrderBy(d => d.TransactionId))
            sb.Append("decision|").Append(d.TransactionId).Append('|').Append(d.Kind).Append('|').Append(d.TargetAccountId).Append('\n');

        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}

/// <summary>Eine Rechnung der Engine mit den verwendeten Kursen.</summary>
public sealed class EngineRun(TaxEngineInput input, TaxEngineResult result, IReadOnlyList<PriceUse> priceUses, Lazy<byte[]> transactions, Lazy<byte[]> shared)
{
    public TaxEngineInput Input { get; } = input;
    public TaxEngineResult Result { get; } = result;
    public IReadOnlyList<PriceUse> PriceUses { get; } = priceUses;

    /// <summary>SHA-256 der Eingabedaten samt <paramref name="suffix"/> (Einstellungen und Regelsatz).</summary>
    public string HashWith(string suffix)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(transactions.Value);
        hash.AppendData(shared.Value);
        hash.AppendData(Encoding.UTF8.GetBytes(suffix));
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
}

/// <summary>
/// Hält die Eingabedaten im Speicher, solange sich in der Datenbank nichts daran ändert. Ob das so ist, sagt bei jeder Anfrage der Stempel, den die
/// Datenbank selbst bei jeder Änderung erneuert (Trigger, siehe Migration <c>TaxDataStamp</c>); auch Änderungen an der App vorbei werden so bemerkt.
/// </summary>
public sealed class TaxDataCache(IEnumerable<IOpeningBalanceReader> readers)
{
    private readonly List<IOpeningBalanceReader> _readers = [.. readers];
    private readonly SemaphoreSlim _gate = new(1, 1);
    private (Guid Stamp, TaxData Data)? _last;

    public async Task<TaxData> GetAsync(ITaxDataStore store, CancellationToken cancellationToken)
    {
        // Erst der Stempel, dann die Daten: Ändert sich dazwischen etwas, passt der Stempel beim nächsten Mal nicht mehr und es wird neu gelesen.
        var stamp = await store.GetStampAsync(cancellationToken);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_last is { } last && last.Stamp == stamp) return last.Data;
            var transactions = await store.GetTransactionsAsync(cancellationToken);
            var assets = await store.GetAssetsAsync(cancellationToken);
            var records = new List<AccountRawRecord>();
            foreach (var (source, prefix) in _readers.SelectMany(r => r.Companions.Prepend((r.Source, r.ExternalIdPrefix))).Distinct())
                records.AddRange(await store.GetRawRecordsAsync(source, prefix, cancellationToken));
            var decisions = await store.GetDecisionsAsync(cancellationToken);
            var openings = OpeningBalances.Build(_readers, records, transactions, assets.ToDictionary(a => a.Id), await store.GetOpeningDecisionsAsync(cancellationToken), decisions);
            var data = new TaxData(transactions, assets, await store.GetPricesAsync(cancellationToken), decisions, openings);
            _last = (stamp, data);
            return data;
        }
        finally
        {
            _gate.Release();
        }
    }
}
