using KryptoSteuer.Application.Wealth;

namespace KryptoSteuer.Application.Finance;

/// <summary>Wofür Geld ausgegeben wurde. <see cref="Income"/>, <see cref="Moved"/> und <see cref="Saving"/> sind keine Ausgaben, <see cref="Unknown"/> zählt als Ausgabe ohne Zuordnung.</summary>
public enum PaymentCategory
{
    Housing, Groceries, EatingOut, Transport, Travel, Shopping, Digital, Leisure, Health, Insurance, Education, Government, Cash, Other, Unknown, Income, Moved,
    /// <summary>Vom Hauptkonto zur Seite gelegt oder angelegt; ein Eingang heißt zurückgeholt.</summary>
    Saving,
    Gifts, Loans, Pets,
}

/// <summary>Woran die App die Kategorie erkannt hat.</summary>
public enum CategoryBasis { None, ThisPayment, Merchant, MerchantCode, Name, Ai }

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
    /// <summary>Eigene Überweisung vom Hauptkonto weg oder dorthin zurück.</summary>
    public bool Saves { get; init; }
}

public static class Payments
{
    /// <summary>Alle Zahlungen in Euro, neueste zuerst. Eigene Überweisungen erkennt dieselbe Regel wie im Geldfluss.</summary>
    public static IReadOnlyList<Payment> From(CashFlowInput input)
    {
        var own = CashFlow.OwnMoves(input);
        return [.. input.Cards.Select(c => new Payment(c.Key ?? $"{c.AccountId:N}:{c.AtUtc:O}:{c.Amount}", c.AccountId, TaxEngine.Time.BerlinTime.DateOf(c.AtUtc), c.Amount) { Merchant = c.Merchant, Code = c.Code, Card = true })
            .Concat(input.Moves.Where(m => input.Banks.Contains(m.Move.AccountId) && m.Move.Currency == "EUR")
                .Select(m => new Payment($"{m.Move.AccountId:N}:{m.Key}", m.Move.AccountId, m.Move.Day, m.Move.Amount) { Merchant = m.Details.Name, Purpose = m.Details.Purpose, Move = own.GetValueOrDefault((m.Move.AccountId, m.Key)) }))
            .OrderByDescending(p => p.Day).ThenBy(p => p.Id, StringComparer.Ordinal)];
    }
}
