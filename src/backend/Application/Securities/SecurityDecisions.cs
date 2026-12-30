using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Securities;

namespace KryptoSteuer.Application.Securities;

/// <summary>Was bei einer Kapitalmaßnahme wirklich geschah.</summary>
public enum SecurityAction
{
    /// <summary>Mehr Stücke desselben Papiers, Kaufpreis bleibt.</summary>
    Split,
    /// <summary>Neue Stücke mit eigenem Kaufpreis laut Abrechnung, oft 0 €.</summary>
    Allotment,
    /// <summary>Neue Stücke als steuerpflichtiger Ertrag, z. B. eine Dividende in Aktien.</summary>
    Income,
    /// <summary>Neue Stücke anstelle eines anderen Papiers.</summary>
    Exchange,
    /// <summary>Umzug aus einem anderen eigenen Depot.</summary>
    FromOwnAccount,
    /// <summary>Rückzahlung oder Barausgleich: gilt als Verkauf.</summary>
    Redemption,
    /// <summary>Wertlos ausgebucht: Verkauf zu 0 €.</summary>
    Worthless,
    /// <summary>Verschenkt oder an jemand anderen übertragen.</summary>
    GivenAway,
    /// <summary>Ändert nichts, etwa die zweite Zeile eines Vorgangs, oder die Buchung stimmt so.</summary>
    NoEffect,
}

public sealed record StatedPurchase(DateOnly On, decimal Quantity, decimal CostEur);

/// <summary>Inhalt einer Angabe; je nach Gegenstand sind andere Felder gefüllt.</summary>
public sealed record SecurityValue
{
    public SecurityKind? Kind { get; init; }
    public SecurityAction? Action { get; init; }
    public decimal? AmountEur { get; init; }
    public decimal? Quantity { get; init; }
    public Guid? OtherAssetId { get; init; }
    public Guid? OtherAccountId { get; init; }
    public decimal? Start { get; init; }
    public decimal? End { get; init; }
    public IReadOnlyList<StatedPurchase>? Purchases { get; init; }
}

/// <summary>Alle Angaben, nach Gegenstand auffindbar.</summary>
public sealed class SecurityDecisions(IEnumerable<SecurityDecision> list)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly Dictionary<string, SecurityValue> _values = list.ToDictionary(d => d.Subject, d => JsonSerializer.Deserialize<SecurityValue>(d.ValueJson, Json)!);

    public static string KindOf(SecurityPaper paper) => $"kind:{paper.Key}";
    public static string ActionOf(Guid transactionId) => $"action:{transactionId:N}";
    public static string PurchaseOf(Guid accountId, SecurityPaper paper) => $"purchase:{accountId:N}:{paper.Key}";
    public static string PriceOf(SecurityPaper paper, int year) => $"price:{paper.Key}:{year.ToString(CultureInfo.InvariantCulture)}";
    public static string AdvanceOf(Guid accountId, SecurityPaper paper, int year) => $"advance:{accountId:N}:{paper.Key}:{year.ToString(CultureInfo.InvariantCulture)}";

    public SecurityValue? this[string subject] => _values.GetValueOrDefault(subject);
}

/// <summary>Port: speichert Angaben zu Wertpapieren samt Audit-Eintrag.</summary>
public interface ISecurityDecisionStore
{
    Task<IReadOnlyList<SecurityDecision>> ListSecurityDecisionsAsync(CancellationToken cancellationToken);
    /// <summary>Ersetzt eine vorhandene Angabe zum selben Gegenstand.</summary>
    Task SaveAsync(SecurityDecision decision, AuditLogEntry audit, CancellationToken cancellationToken);
    Task<bool> RemoveSecurityDecisionAsync(string subject, AuditLogEntry audit, CancellationToken cancellationToken);
}
