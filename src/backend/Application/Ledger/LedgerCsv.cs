using System.Globalization;
using System.Text;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Ledger;

/// <summary>
/// Fortlaufende CSV eines Kontos: Kopfblock (Konto, Kennung, zuletzt aktualisiert, lückenlos bis, Quellen) und darunter jede Buchung
/// chronologisch, mit Jahr, deutscher Zeit, Art, Mengen und Herkunft (Datei oder API-Abruf). Semikolon und Dezimalkomma für Excel.
/// </summary>
public static class LedgerCsv
{
    /// <summary>Erste Zelle der Datei; daran wird ein erneut hochgeladener Datenbestand erkannt.</summary>
    public const string Marker = "Datenbestand";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static readonly string[] Columns =
    [
        "Nr", "Jahr", "Datum", "Uhrzeit", "Zeitpunkt (UTC)", "Art", "Status",
        "Eingang Menge", "Eingang Asset", "Ausgang Menge", "Ausgang Asset", "Gebühr Menge", "Gebühr Asset",
        "Notiz", "Herkunft", "Quelle", "Externe ID", "Buchungs-ID",
    ];

    public static byte[] Build(
        Account account, AccountLedgerStatus status, IReadOnlyList<Transaction> transactions,
        IReadOnlyDictionary<Guid, string> assetSymbols, Func<Transaction, string> origin, DateTimeOffset now, string? platformName = null)
    {
        var sb = new StringBuilder();
        void Line(params string[] cells) => sb.Append(string.Join(';', cells.Select(Escape))).Append("\r\n");

        Line(Marker, account.Name);
        Line("Plattform", platformName ?? account.Platform);
        if (!string.IsNullOrWhiteSpace(account.Identifier)) Line("Kennung", account.Identifier);
        Line("Zuletzt aktualisiert am", status.LastUpdatedUtc is { } updated ? DateTime(updated) : "noch nie");
        Line("Lückenlos bis", CompleteText(status));
        if (status.FirstTransactionUtc is { } firstTx && status.LastTransactionUtc is { } lastTx)
            Line("Buchungen", $"{status.TransactionCount} vom {Day(firstTx)} bis {Day(lastTx)}");
        else
            Line("Buchungen", "0");
        Line("Quellen", SourcesText(status));
        foreach (var hint in status.Hints) Line("Hinweis", hint);
        Line("Erstellt am", DateTime(now));
        sb.Append("\r\n");

        Line(Columns);
        var number = 0;
        foreach (var t in transactions.OrderBy(t => t.TimestampUtc).ThenBy(t => t.Id))
        {
            var local = t.TimestampUtc.ToUniversalTime() + BerlinTime.OffsetAt(t.TimestampUtc);
            var main = t.Legs.Where(l => !l.IsFee).ToList();
            var ins = main.Where(l => l.Direction == LegDirection.In).ToList();
            var outs = main.Where(l => l.Direction == LegDirection.Out).ToList();
            var fees = t.Legs.Where(l => l.IsFee).ToList();
            Line(
                (++number).ToString(CultureInfo.InvariantCulture),
                local.Year.ToString(CultureInfo.InvariantCulture),
                local.ToString("dd.MM.yyyy", German),
                local.ToString("HH:mm:ss", German),
                t.TimestampUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                TypeLabel(t.Type),
                StatusLabel(t.Status),
                Amounts(ins), Symbols(ins, assetSymbols),
                Amounts(outs), Symbols(outs, assetSymbols),
                Amounts(fees), Symbols(fees, assetSymbols),
                t.Note ?? string.Empty,
                origin(t),
                t.Source,
                t.ExternalId ?? string.Empty,
                t.Id.ToString());
        }

        return [.. new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    public static string CompleteText(AccountLedgerStatus status)
    {
        if (status.CompleteUntilUtc is not { } until) return "keine Daten";
        var basis = status.Basis == CoverageBasis.Api ? "Stand des letzten API-Abrufs" : "letzte Buchung der hochgeladenen Dateien";
        var text = $"{Day(until)} ({basis})";
        foreach (var gap in status.Gaps)
            text += $"; Lücke vom {Day(gap.FromUtc)} bis {Day(gap.ToUtc)}";
        return text;
    }

    private static string SourcesText(AccountLedgerStatus status)
    {
        var parts = new List<string>();
        if (status.Files.Count > 0) parts.Add(status.Files.Count == 1 ? "1 Datei" : $"{status.Files.Count} Dateien");
        if (status.Api is { } api)
            parts.Add($"{api.Syncs} {(api.Syncs == 1 ? "gespeicherter API-Abruf" : "gespeicherte API-Abrufe")}, zuletzt am {DateTime(api.LastSyncAtUtc)}");
        return parts.Count == 0 ? "keine" : string.Join(", ", parts);
    }

    public static string TypeLabel(TransactionType type) => type switch
    {
        TransactionType.Buy => "Kauf",
        TransactionType.Sell => "Verkauf",
        TransactionType.Trade => "Tausch",
        TransactionType.Deposit => "Einzahlung",
        TransactionType.Withdrawal => "Auszahlung",
        TransactionType.TransferIn => "Übertrag eingehend",
        TransactionType.TransferOut => "Übertrag ausgehend",
        TransactionType.Staking => "Staking",
        TransactionType.Lending => "Lending",
        TransactionType.Airdrop => "Airdrop",
        TransactionType.Mining => "Mining",
        TransactionType.Bonus => "Bonus",
        TransactionType.Interest => "Zinsen",
        TransactionType.Dividend => "Dividende",
        TransactionType.Fee => "Gebühr",
        TransactionType.Spend => "Bezahlung",
        TransactionType.GiftIn => "Schenkung erhalten",
        TransactionType.GiftOut => "Schenkung gegeben",
        TransactionType.FuturesPnL => "Futures Gewinn/Verlust",
        TransactionType.FundingFee => "Funding",
        TransactionType.Liquidation => "Liquidation",
        TransactionType.Tax => "Steuer",
        _ => "Unbekannt",
    };

    private static string StatusLabel(TransactionStatus status) => status switch
    {
        TransactionStatus.NeedsReview => "zur Prüfung",
        TransactionStatus.Ignored => "nicht steuerrelevant",
        _ => "in Ordnung",
    };

    private static string Amounts(List<TransactionLeg> legs) =>
        string.Join(" + ", legs.Select(l => l.Amount.ToString("0.############################", German)));

    private static string Symbols(List<TransactionLeg> legs, IReadOnlyDictionary<Guid, string> symbols) =>
        string.Join(" + ", legs.Select(l => symbols.GetValueOrDefault(l.AssetId, "?")));

    private static string Day(DateTimeOffset utc) => BerlinTime.DateOf(utc).ToString("dd.MM.yyyy", German);

    private static string DateTime(DateTimeOffset utc) =>
        (utc.ToUniversalTime() + BerlinTime.OffsetAt(utc)).ToString("dd.MM.yyyy HH:mm", German) + " Uhr";

    private static string Escape(string value)
    {
        // Keine Formeln in Excel auslösen (CSV-Injection), z. B. bei Notizen aus der Quelldatei.
        if (value.Length > 0 && value[0] is '=' or '+' or '@' or '\t') value = "'" + value;
        return value.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    /// <summary>Dateiname ohne Sonderzeichen, z. B. „Trade-Republic“.</summary>
    public static string SafeName(string name)
    {
        var safe = string.Join('-', new string(name.Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return safe.Length == 0 ? "Konto" : safe;
    }
}
