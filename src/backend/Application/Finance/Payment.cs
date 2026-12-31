using System.Collections.Concurrent;
using KryptoSteuer.Application.Wealth;

namespace KryptoSteuer.Application.Finance;

/// <summary>Wofür Geld ausgegeben wurde. <see cref="Income"/>, <see cref="Moved"/>, <see cref="Saving"/> und <see cref="Borrowed"/> sind keine Ausgaben, <see cref="Unknown"/> zählt als Ausgabe ohne Zuordnung.</summary>
public enum PaymentCategory
{
    Housing, Groceries, EatingOut, Transport, Travel, Shopping, Digital, Leisure, Health, Insurance, Education, Government, Cash, Other, Unknown, Income, Moved,
    /// <summary>Vom Hauptkonto zur Seite gelegt oder angelegt; ein Eingang heißt zurückgeholt.</summary>
    Saving,
    Gifts, Loans, Pets,
    /// <summary>Von einem Menschen geliehenes Geld zurückgezahlt.</summary>
    Repayment,
    /// <summary>Von einem Menschen geliehen: weder Einkommen noch Erstattung.</summary>
    Borrowed,
}

/// <summary>Woran die App die Kategorie erkannt hat.</summary>
public enum CategoryBasis { None, ThisPayment, Merchant, MerchantCode, Name, Ai,
    /// <summary>Aus Zweck, Betrag und Häufigkeit eingeschätzt (<see cref="Guesses"/>, <see cref="Lending"/>); die Oberfläche nennt es vermutet.</summary>
    Likely,
}

/// <summary>Eine Zahlung des Alltags, aus der Kartenabrechnung eines Brokers oder dem Umsatz einer Bank. Entsteht immer frisch aus den Rohdaten.</summary>
/// <param name="Id">Bleibt bei jedem Abruf gleich.</param>
/// <param name="Amount">Euro; negativ heißt bezahlt.</param>
public sealed record Payment(string Id, Guid AccountId, DateOnly Day, decimal Amount)
{
    /// <summary>Händler oder Gegenüber, wie die Quelle es nennt.</summary>
    public string? Merchant { get; init; }
    public string? Purpose { get; init; }
    /// <summary>Branchencode der Karte (ISO 18245).</summary>
    public string? Code { get; init; }
    /// <summary>Kartenzahlung; ein Eingang ist dann immer eine Erstattung.</summary>
    public bool Card { get; init; }
    /// <summary>Überweisung zwischen eigenen Konten.</summary>
    public bool Own => Move is not null;
    /// <summary>Wie die eigene Überweisung erkannt ist und wohin sie ging; sonst <c>null</c>.</summary>
    public OwnMove? Move { get; init; }

    private NamesMemo names;

    /// <summary>Teilt die Namen mit den anderen Zahlungen derselben Rechnung.</summary>
    internal NameBook Book { init => names = new(null, value); }

    /// <summary>Name, Kennung und Laden. Fast jede Rechnung fragt mehrmals danach; gemerkt nur hier, also nie länger als die Zahlung selbst.</summary>
    internal PaymentNames Names
    {
        get
        {
            // Eine Kopie mit anderem Händler oder Zweck darf nicht die alten Namen behalten.
            if (names.Known is not { } known || !ReferenceEquals(known.Merchant, Merchant) || !ReferenceEquals(known.Purpose, Purpose)) names = new(known = names.Book?.Of(Merchant, Purpose) ?? Merchants.NamesOf(Merchant, Purpose), names.Book);
            return known;
        }
    }

    /// <summary>Gemerktes macht zwei gleiche Zahlungen nicht verschieden.</summary>
    private readonly struct NamesMemo(PaymentNames? known, NameBook? book) : IEquatable<NamesMemo>
    {
        public PaymentNames? Known { get; } = known;
        public NameBook? Book { get; } = book;
        public bool Equals(NamesMemo other) => true;
        public override bool Equals(object? obj) => obj is NamesMemo;
        public override int GetHashCode() => 0;
    }
}

/// <param name="Merchant">Woraus die Namen entstanden sind, zusammen mit <paramref name="Purpose"/>.</param>
/// <param name="Name">Siehe <see cref="Merchants.NameOf"/>; ebenso <see cref="Merchants.KeyOf(Payment)"/>, <see cref="Merchants.ShopOf"/> und <see cref="Merchants.ReadableOf"/>.</param>
internal sealed record PaymentNames(string? Merchant, string? Purpose, string? Name, string? Key, Shop? Shop, string? Readable)
{
    /// <summary>Unter dieser Kennung stünde der Laden in der Liste der Marken.</summary>
    public string? Brand { get; } = Shop is { Service: false } ? Merchants.KeyOf(Shop.Name) : null;
}

/// <summary>Wer tausendmal im selben Laden zahlt, bekommt den Namen einmal gedeutet. Gehört zu einer Rechnung und verschwindet mit ihr, denn die Namen sind entschlüsselt.</summary>
internal sealed class NameBook
{
    private readonly ConcurrentDictionary<string, PaymentNames> known = new(StringComparer.Ordinal);

    public PaymentNames Of(string? merchant, string? purpose) =>
        // Bei PayPal steht der Laden im Zweck, der Name allein sagt nichts.
        merchant is null || merchant.Contains("PayPal", StringComparison.OrdinalIgnoreCase) ? Merchants.NamesOf(merchant, purpose) : known.GetOrAdd(merchant, m => Merchants.NamesOf(m, null)) with { Merchant = merchant, Purpose = purpose };
}

public static class Payments
{
    /// <summary>Alle Zahlungen in Euro, neueste zuerst. Eigene Überweisungen erkennt dieselbe Regel wie im Geldfluss.</summary>
    public static IReadOnlyList<Payment> From(CashFlowInput input)
    {
        var own = CashFlow.OwnMoves(input);
        return [.. input.Cards.Select(c => new Payment(c.Key ?? $"{c.AccountId:N}:{c.AtUtc:O}:{c.Amount}", c.AccountId, TaxEngine.Time.BerlinTime.DateOf(c.AtUtc), c.Amount) { Merchant = c.Merchant, Code = c.Code, Card = true, Book = input.Names })
            .Concat(input.Moves.Where(m => input.Banks.Contains(m.Move.AccountId) && m.Move.Currency == "EUR")
                .Select(m => new Payment($"{m.Move.AccountId:N}:{m.Key}", m.Move.AccountId, m.Move.Day, m.Move.Amount) { Merchant = m.Details.Name, Purpose = m.Details.Purpose, Book = input.Names, Move = own.GetValueOrDefault((m.Move.AccountId, m.Key)) }))
            .OrderByDescending(p => p.Day).ThenBy(p => p.Id, StringComparer.Ordinal)];
    }
}
