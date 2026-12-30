using System.Globalization;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Securities;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Securities;

/// <summary>Ein Depot in einem Jahr.</summary>
/// <param name="WithholdsTax">Der Broker führt deutsche Kapitalertragsteuer ab und stellt eine Steuerbescheinigung aus.</param>
/// <param name="FlatTaxEur">25 % und Solidaritätszuschlag auf die Kapitalerträge, ohne Pauschbetrag und Kirchensteuer.</param>
/// <param name="BonusEur">Prämien in Euro (Saveback, Stockperk); nicht in den Kapitalerträgen.</param>
public sealed record SecurityAccountYear(Guid AccountId, string Account, bool WithholdsTax, SecurityYear Values, decimal FlatTaxEur, decimal BonusEur);

/// <param name="Needed">Ohne die Antwort fehlt etwas in der Steuererklärung; sonst betrifft sie nur den Vergleich mit dem Broker.</param>
public sealed record SecurityQuestionView(SecurityQuestion Question, bool Needed, string? Account, string? Paper);

public sealed record SecuritySale(
    Guid BookingId, string Account, Guid AssetId, string Paper, string? Isin, SecurityKind Kind, DateOnly? AcquiredOn, DateOnly DisposedOn, decimal Quantity,
    decimal ProceedsEur, decimal FeeEur, decimal? CostEur, decimal AdvanceEur, decimal? GainEur, bool TaxFree, bool AdvanceMissing, SecurityGap? Gap);

public sealed record SecurityIncomeRow(string Account, string? Paper, string? Isin, SecurityKind? Kind, DateOnly On, SecurityIncomeType Type, decimal AmountEur);

public sealed record SecurityActionView(SettledAction Action, string Account, string Paper);

/// <summary>Eigene Angabe zu Käufen oder Preisen, zum Nachlesen und Ändern.</summary>
public sealed record SecurityGiven(SecurityQuestionType Type, Guid? AccountId, Guid AssetId, int? Year, string? Account, string Paper, SecurityValue Value);

public sealed record SecurityYearView(
    int Year, IReadOnlyList<int> Years, IReadOnlyList<SecurityAccountYear> Accounts, IReadOnlyList<SecurityQuestionView> Questions, IReadOnlyList<SecuritySale> Sales,
    IReadOnlyList<SecurityIncomeRow> Incomes, IReadOnlyList<SecurityPaper> Papers, IReadOnlyList<SecurityActionView> Actions, bool LossOffsetOpen)
{
    public IReadOnlyList<SecurityGiven> Given { get; init; } = [];
}

/// <summary>Antwort des Nutzers auf eine Frage; welche Felder nötig sind, hängt an <see cref="Type"/>.</summary>
public sealed record SecurityAnswer(SecurityQuestionType Type, Guid? AssetId, Guid? AccountId, Guid? TransactionId, int? Year, SecurityValue? Value);

public sealed class SecurityException(string message) : Exception(message);

/// <summary>Merkt sich die gelesenen Rohzeilen, solange sich an den Buchungen nichts ändert.</summary>
public sealed class SecurityRowCache
{
    internal (Guid Stamp, IReadOnlyDictionary<Guid, SecurityRow> Rows)? Last { get; set; }
}

/// <summary>Aktien, Fonds und andere Wertpapiere je Jahr. Rechnet bei jedem Aufruf neu aus den Buchungen; gespeichert werden nur Angaben des Nutzers.</summary>
public sealed class SecurityService(
    ITaxDataStore store, TaxDataCache cache, SecurityRowCache rowCache, IEnumerable<ISecurityRowReader> readers, ISecurityDecisionStore decisionStore, IAccountRepository accounts, TimeProvider clock)
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    /// <param name="accountIds">Nur diese Konten; <c>null</c> für alle.</param>
    public async Task<SecurityYearView> GetAsync(int? wantedYear, IReadOnlyCollection<Guid>? accountIds, CancellationToken cancellationToken)
    {
        var today = BerlinTime.YearOf(clock.GetUtcNow());
        var decisions = new SecurityDecisions(await decisionStore.ListSecurityDecisionsAsync(cancellationToken));
        var known = (await accounts.ListAsync(cancellationToken)).Where(a => accountIds is null || accountIds.Contains(a.Id)).ToDictionary(a => a.Id);
        var data = await cache.GetAsync(store, cancellationToken);
        var own = data.Transactions.Where(t => known.ContainsKey(t.AccountId)).ToList();
        var ledger = SecurityLedger.Build(own, data.Assets.ToDictionary(a => a.Id), await RowsAsync(cancellationToken), decisions);
        if (ledger.Bookings.Count == 0 && ledger.Questions.Count == 0) return new(wantedYear ?? today, [], [], [], [], [], [], [], false);

        var first = ledger.Bookings.Select(b => BerlinTime.YearOf(b.AtUtc)).Concat(ledger.Questions.Where(q => q.On is not null).Select(q => q.On!.Value.Year)).DefaultIfEmpty(today).Min();
        var last = Math.Max(today, first);
        var year = Math.Clamp(wantedYear ?? last, first, last);

        var given = new List<SecurityGiven>();
        var result = Calculate(ledger, decisions, year, given);
        var bonuses = own.Where(t => t.Type == TransactionType.Bonus && t.Status == TransactionStatus.Ok && BerlinTime.YearOf(t.TimestampUtc) == year)
            .SelectMany(t => t.Legs.Where(l => l.Direction == LegDirection.In && data.Assets.Any(a => a.Id == l.AssetId && a.Class == AssetClass.Fiat)).Select(l => (t.AccountId, l.Amount)))
            .ToLookup(x => x.AccountId, x => x.Amount);
        var taxed = ledger.Bookings.Where(b => b.Move == SecurityMove.TaxWithheld).Select(b => b.AccountId).ToHashSet();
        bool Withholds(Guid id) => taxed.Contains(id) || known[id] is { Country: "DE", Type: AccountType.Broker or AccountType.Bank };
        var years = result.Years.Where(y => y.Year == year)
            .Select(y => new SecurityAccountYear(y.AccountId, known[y.AccountId].Name, Withholds(y.AccountId), y, y.Income * SecurityRules.FlatRate, bonuses[y.AccountId].Sum()))
            .OrderByDescending(a => a.Values.Income).ThenBy(a => a.Account, StringComparer.Ordinal).ToList();

        var papers = ledger.Papers;
        string Name(Guid id) => papers[id].Name;
        var taxedAtSource = years.Where(a => a.WithholdsTax).ToList();
        return new(year, [.. Enumerable.Range(first, last - first + 1).Reverse()], years, Questions(ledger, result, year, Withholds, known),
            [.. result.Disposals.Where(d => d.TaxYear == year).Select(d => new SecuritySale(d.BookingId, known[d.AccountId].Name, d.AssetId, Name(d.AssetId), papers[d.AssetId].Isin, d.Kind, d.AcquiredOn, d.DisposedOn,
                d.Quantity, d.ProceedsEur, d.FeeEur, d.CostEur, d.AdvanceEur, d.GainEur, d.TaxFree, d.AdvanceMissing, d.Gap))],
            [.. result.Incomes.Where(i => i.On.Year == year).OrderBy(i => i.On).Select(i => new SecurityIncomeRow(known[i.AccountId].Name, i.AssetId is { } a ? Name(a) : null, i.AssetId is { } b ? papers[b].Isin : null, i.Kind, i.On, i.Type, i.AmountEur))],
            [.. papers.Values.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)],
            [.. ledger.Actions.Where(a => a.On.Year <= year).OrderByDescending(a => a.On).Select(a => new SecurityActionView(a, known[a.AccountId].Name, Name(a.AssetId)))],
            taxedAtSource.Any(a => a.Values is { StockLossOut: > 0m } or { OtherLossOut: > 0m } && taxedAtSource.Any(b => b.AccountId != a.AccountId
                && ((a.Values.OtherLossOut > 0m && b.Values.Income > 0m) || (a.Values.StockLossOut > 0m && b.Values.StockGainsWithin > 0m)))))
        {
            Given = [.. given.Select(g => g with { Account = g.AccountId is { } a ? known[a].Name : null }).OrderBy(g => g.Paper, StringComparer.CurrentCultureIgnoreCase).ThenBy(g => g.Year)],
        };
    }

    private static SecurityResult Calculate(SecurityLedgerResult ledger, SecurityDecisions decisions, int year, List<SecurityGiven> given)
    {
        var prices = new Dictionary<(Guid, int), FundPrice>();
        var advances = new Dictionary<(Guid, Guid, int), decimal>();
        var held = ledger.Bookings.Where(b => b.AssetId is not null).SelectMany(b => new[] { (b.AccountId, Asset: b.AssetId!.Value), (AccountId: b.ToAccountId ?? b.AccountId, Asset: b.ToAssetId ?? b.AssetId!.Value) }).ToHashSet();
        foreach (var (account, asset) in held)
        {
            var paper = ledger.Papers[asset];
            if (decisions[SecurityDecisions.PurchaseOf(account, paper)] is { } bought) given.Add(new(SecurityQuestionType.Purchase, account, asset, null, null, paper.Name, bought));
            if (!SecurityRules.IsFund(paper.Kind)) continue;
            for (var y = 2018; y < year; y++)
            {
                if (decisions[SecurityDecisions.PriceOf(paper, y)] is { Start: { } start, End: { } end } price && prices.TryAdd((asset, y), new(asset, y, start, end)))
                    given.Add(new(SecurityQuestionType.FundPrice, null, asset, y, null, paper.Name, price));
                if (decisions[SecurityDecisions.AdvanceOf(account, paper, y)] is { AmountEur: { } stated } advance)
                {
                    advances[(account, asset, y)] = stated;
                    given.Add(new(SecurityQuestionType.FundPrice, account, asset, y, null, paper.Name, advance));
                }
            }
        }

        return SecurityCalculator.Calculate(new(ledger.Bookings, ledger.Papers.ToDictionary(p => p.Key, p => p.Value.Kind), year) { FundPrices = prices, StatedAdvances = advances });
    }

    /// <summary>Nur, was das Ergebnis bis zu diesem Jahr wirklich ändert, damit niemand Fragen ohne Folgen beantwortet.</summary>
    private static List<SecurityQuestionView> Questions(SecurityLedgerResult ledger, SecurityResult result, int year, Func<Guid, bool> withholds, Dictionary<Guid, Account> known)
    {
        var list = new List<SecurityQuestionView>();
        void Add(SecurityQuestion q, bool needed) => list.Add(new(q, needed, q.AccountId is { } a ? known[a].Name : null, q.AssetId is { } p ? ledger.Papers[p].Name : null));

        foreach (var q in ledger.Questions.Where(q => q.On is null || q.On.Value.Year <= year))
        {
            if (q.Type != SecurityQuestionType.Kind) { Add(q, !withholds(q.AccountId!.Value)); continue; }
            var used = result.Disposals.Where(d => d.AssetId == q.AssetId).Select(d => d.AccountId).Concat(result.Incomes.Where(i => i.AssetId == q.AssetId).Select(i => i.AccountId)).ToHashSet();
            if (used.Count == 0) continue;
            // Papiere mit Lieferanspruch stehen auf keiner Steuerbescheinigung, der Verkauf gehört in die eigene Erklärung.
            var maybePrivateSale = ledger.Papers[q.AssetId!.Value] is var paper && (paper.Class == AssetClass.Etn || SecurityLedger.IsMetal(paper.Name)) && result.Disposals.Any(d => d.AssetId == q.AssetId && d.TaxYear == year);
            Add(q, maybePrivateSale || used.Any(a => !withholds(a)));
        }

        foreach (var g in result.Disposals.Where(d => d.Gap is not null).GroupBy(d => (d.AccountId, d.AssetId, d.Gap)))
            Add(new(g.Key.Gap == SecurityGap.MissingPurchase ? SecurityQuestionType.Purchase : SecurityQuestionType.OldFund, g.Key.AccountId, g.Key.AssetId, null, g.Min(d => d.DisposedOn), null, g.Sum(d => d.Quantity), null, null),
                !withholds(g.Key.AccountId));

        // Preise zählen erst, wenn die Vorabpauschale in diesem Jahr zufließt oder ein Verkauf sie abzieht.
        foreach (var m in result.MissingPrices.Where(m => m.Year == year - 1 || result.Disposals.Any(d => d.TaxYear == year && d.AssetId == m.AssetId && d.AccountId == m.AccountId && d.AdvanceMissing)))
            Add(new(SecurityQuestionType.FundPrice, m.AccountId, m.AssetId, null, null, m.Year, m.Quantity, null, null), !withholds(m.AccountId));
        return [.. list.OrderByDescending(q => q.Needed).ThenBy(q => q.Question.Type).ThenBy(q => q.Paper, StringComparer.CurrentCultureIgnoreCase).ThenBy(q => q.Question.Year)];
    }

    private async Task<IReadOnlyDictionary<Guid, SecurityRow>> RowsAsync(CancellationToken cancellationToken)
    {
        var stamp = await store.GetStampAsync(cancellationToken);
        if (rowCache.Last is { } last && last.Stamp == stamp) return last.Rows;
        var rows = new Dictionary<Guid, SecurityRow>();
        foreach (var reader in readers)
            foreach (var r in await store.GetRawRecordsAsync(reader.Source, "", cancellationToken))
                if (reader.Read(r.Record) is { } row) rows[row.RecordId] = row;
        rowCache.Last = (stamp, rows);
        return rows;
    }

    public async Task AnswerAsync(SecurityAnswer answer, CancellationToken cancellationToken)
    {
        var subject = await SubjectAsync(answer, cancellationToken);
        var before = (await decisionStore.ListSecurityDecisionsAsync(cancellationToken)).FirstOrDefault(d => d.Subject == subject);
        if (answer.Value is null)
        {
            if (before is null) return;
            await decisionStore.RemoveSecurityDecisionAsync(subject, Audit(before.Id, before.ValueJson, null, "Angabe zu einem Wertpapier zurückgenommen"), cancellationToken);
            return;
        }

        Validate(answer);
        var decision = new SecurityDecision { Subject = subject, ValueJson = JsonSerializer.Serialize(answer.Value, SecurityDecisions.Json), CreatedAtUtc = clock.GetUtcNow() };
        await decisionStore.SaveAsync(decision, Audit(decision.Id, before?.ValueJson, decision.ValueJson, $"Angabe zu einem Wertpapier: {answer.Type}"), cancellationToken);
    }

    private AuditLogEntry Audit(Guid id, string? before, string? after, string reason) =>
        new() { TimestampUtc = clock.GetUtcNow(), EntityType = nameof(SecurityDecision), EntityId = id, BeforeJson = before, AfterJson = after, Reason = reason };

    private async Task<string> SubjectAsync(SecurityAnswer a, CancellationToken cancellationToken)
    {
        if (a.Type is SecurityQuestionType.Action or SecurityQuestionType.Booking) return SecurityDecisions.ActionOf(a.TransactionId ?? throw new SecurityException("Die Buchung fehlt."));
        var data = await cache.GetAsync(store, cancellationToken);
        var ledger = SecurityLedger.Build(data.Transactions, data.Assets.ToDictionary(x => x.Id), await RowsAsync(cancellationToken), new([]));
        if (a.AssetId is not { } id || !ledger.Papers.TryGetValue(id, out var paper)) throw new SecurityException("Dieses Papier gibt es in deinen Buchungen nicht.");
        if (a.Type == SecurityQuestionType.Kind) return SecurityDecisions.KindOf(paper);
        if (a.Type == SecurityQuestionType.FundPrice && a.Year is < 2018 or > 2100) throw new SecurityException("Das Jahr passt nicht.");
        if (a is { Type: SecurityQuestionType.FundPrice, AccountId: null, Year: { } priced }) return SecurityDecisions.PriceOf(paper, priced);
        if (a.AccountId is not { } account || (await accounts.ListAsync(cancellationToken)).All(x => x.Id != account)) throw new SecurityException("Das Konto gibt es nicht.");
        return a switch
        {
            { Type: SecurityQuestionType.Purchase } => SecurityDecisions.PurchaseOf(account, paper),
            { Type: SecurityQuestionType.FundPrice, Year: { } y } => SecurityDecisions.AdvanceOf(account, paper, y),
            _ => throw new SecurityException("Dazu lässt sich nichts angeben."),
        };
    }

    private void Validate(SecurityAnswer a)
    {
        var v = a.Value!;
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        if (v.AmountEur is < 0m or > 1_000_000_000m || v.Quantity is <= 0m) throw new SecurityException("Betrag und Stückzahl dürfen nicht negativ sein.");
        var error = a.Type switch
        {
            SecurityQuestionType.Kind when v.Kind is null => "Bitte eine Art wählen.",
            SecurityQuestionType.Action or SecurityQuestionType.Booking when v.Action is null => "Bitte wählen, was geschehen ist.",
            SecurityQuestionType.Action when v is { Action: SecurityAction.Allotment, AmountEur: null } => "Bitte den Kaufpreis laut Abrechnung angeben; steht dort keiner, dann 0.",
            SecurityQuestionType.Action when v is { Action: SecurityAction.Exchange } and ({ OtherAssetId: null } or { Quantity: null }) => "Bitte das alte Papier und seine Stückzahl angeben.",
            SecurityQuestionType.Action when v is { Action: SecurityAction.FromOwnAccount, OtherAccountId: null } => "Bitte das andere Depot wählen.",
            SecurityQuestionType.Purchase when v.Purchases is not { Count: > 0 and <= 200 } => "Bitte mindestens einen Kauf angeben.",
            SecurityQuestionType.Purchase when v.Purchases!.Any(p => p.Quantity <= 0m || p.CostEur < 0m || p.On > today || p.On.Year < 1950) => "Bitte Kauftag, Stückzahl und Kaufpreis prüfen.",
            SecurityQuestionType.FundPrice when a.AccountId is null && v is not { Start: > 0m, End: > 0m } => "Bitte beide Preise angeben.",
            SecurityQuestionType.FundPrice when a.AccountId is not null && v.AmountEur is null => "Bitte den Betrag angeben.",
            _ => null,
        };
        if (error is not null) throw new SecurityException(error);
    }

    /// <summary>Alle Verkäufe und Erträge eines Jahres als Tabelle für die eigenen Unterlagen.</summary>
    public async Task<string> CsvAsync(int year, CancellationToken cancellationToken)
    {
        var v = await GetAsync(year, null, cancellationToken);
        var sb = new StringBuilder("Vorgang;Depot;Papier;ISIN;Art;Gekauft am;Datum;Stück;Erlös oder Ertrag EUR;Verkaufsgebühr EUR;Kaufpreis EUR;Versteuerte Vorabpauschalen EUR;Gewinn vor Teilfreistellung EUR;Hinweis\r\n");
        static string M(decimal? x) => x?.ToString("N2", De) ?? "unbekannt";
        static string D(DateOnly? x) => x?.ToString("dd.MM.yyyy", De) ?? "unbekannt";
        void Row(params string?[] cells) => sb.AppendJoin(';', cells.Select(Cell)).Append("\r\n");
        foreach (var s in v.Sales)
            Row("Verkauf", s.Account, s.Paper, s.Isin, SecurityLabels.Of(s.Kind), D(s.AcquiredOn), D(s.DisposedOn), s.Quantity.ToString("0.##########", De), M(s.ProceedsEur), M(s.FeeEur), M(s.CostEur), M(s.AdvanceEur), M(s.GainEur),
                s.Gap switch { SecurityGap.MissingPurchase => "Kauf fehlt", SecurityGap.FundBefore2018 => "Fonds vor 2018 gekauft, nicht gerechnet", _ => s.TaxFree ? "steuerfrei" : s.AdvanceMissing ? "Vorabpauschalen fehlen" : "" });
        foreach (var i in v.Incomes)
            Row(SecurityLabels.Of(i.Type), i.Account, i.Paper, i.Isin, i.Kind is { } k ? SecurityLabels.Of(k) : "", "", D(i.On), "", M(i.AmountEur), "", "", "", "", "");
        return sb.ToString();
    }

    private static string Cell(string? text)
    {
        var t = text ?? "";
        // Ein Name, der wie eine Formel beginnt, soll in Excel Text bleiben; negative Beträge sind keine Formel.
        if (t.Length > 0 && (t[0] is '=' or '+' or '@' || (t[0] == '-' && t.Length > 1 && !char.IsDigit(t[1])))) t = "'" + t;
        return t.IndexOfAny([';', '"', '\n', '\r']) < 0 ? t : $"\"{t.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}

public static class SecurityLabels
{
    public static string Of(SecurityKind kind) => kind switch
    {
        SecurityKind.Stock => "Aktie", SecurityKind.EquityFund => "Aktienfonds", SecurityKind.MixedFund => "Mischfonds", SecurityKind.PropertyFund => "Immobilienfonds",
        SecurityKind.ForeignPropertyFund => "Auslands-Immobilienfonds", SecurityKind.OtherFund => "Sonstiger Fonds", SecurityKind.Note => "Anleihe, ETN oder ETC",
        SecurityKind.Derivative => "Derivat", SecurityKind.DeliveryNote => "ETC mit Lieferanspruch", _ => kind.ToString(),
    };

    public static string Of(SecurityIncomeType type) => type switch
    {
        SecurityIncomeType.Distribution => "Dividende oder Ausschüttung", SecurityIncomeType.Interest => "Zinsen", SecurityIncomeType.Advance => "Vorabpauschale", _ => type.ToString(),
    };
}
