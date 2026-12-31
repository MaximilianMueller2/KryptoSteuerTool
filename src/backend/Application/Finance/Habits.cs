using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Eigene Angabe zu etwas, das in keiner Zahlung einzeln steht, etwa Zigaretten an der Supermarktkasse.</summary>
public sealed record OwnHabit(Guid Id, string Name, decimal PerMonth);

/// <summary>Laufende Kosten, auf die man am ehesten verzichten könnte.</summary>
/// <param name="Key">Teil gespeicherter Kennungen; nie ändern.</param>
public sealed record HabitTopic(string Key, string Name);

/// <summary>Erkennt Gewohnheiten am Laden, nie am Einkauf: Was im Supermarkt im Wagen lag, weiß keine Bank. Feste Regeln.</summary>
public static class Habits
{
    private sealed record Rule(HabitTopic Topic, int[] Codes, string[] Names)
    {
        /// <summary>Mit Leerzeichen, damit nur ganze Wörter zählen.</summary>
        public string[] Words { get; } = [.. Names.Select(n => $" {n} ")];
    }

    /// <summary>Der erste Treffer gilt: „Tabak &amp; Lotto“ ist zuerst ein Tabakladen.</summary>
    private static readonly Rule[] Rules =
    [
        new(new("tobacco", "Zigaretten und Tabak"), [5993], ["TABAK", "TABAKWAREN", "TABAKLADEN", "TOBACCO", "ZIGARETTEN", "ZIGARREN", "E ZIGARETTE", "E ZIGARETTEN", "VAPE", "VAPES", "SHISHA", "WOLSDORFF"]),
        new(new("delivery", "Essen liefern lassen"), [], ["LIEFERANDO", "WOLT", "UBER EATS", "FLINK", "GORILLAS", "FOODORA"]),
        new(new("fastfood", "Fast Food und Café"), [5814], ["MCDONALDS", "MCDONALD S", "MC DONALDS", "BURGER KING", "SUBWAY", "KFC", "DOMINOS", "STARBUCKS"]),
        new(new("bars", "Bars und Spirituosen"), [5813, 5921], []),
        new(new("gambling", "Lotto und Glücksspiel"), [7800, 7801, 7802, 7995], ["LOTTO", "LOTTO24", "LOTTOLAND", "TIPP24", "EUROJACKPOT", "TIPICO", "BWIN", "BET365", "SPIELBANK", "SPIELOTHEK"]),
        new(new("games", "Spiele und In-App-Käufe"), [5816], ["PLAYSTATION", "STEAM", "NINTENDO", "XBOX", "EPIC GAMES", "ROBLOX", "SUPERCELL"]),
        new(new("taxi", "Taxi und Leihroller"), [4121], ["TAXI", "UBER", "BOLT", "FREE NOW", "TIER", "LIME"]),
        new(new("kiosk", "Kiosk"), [5994], ["KIOSK", "SPAETI", "TRINKHALLE"]),
    ];

    /// <summary>Ausgaben, die sich von Monat zu Monat steuern lassen. Reisen und Gesundheit fallen zu unregelmäßig an.</summary>
    public static readonly IReadOnlyList<C> Steerable = [C.Groceries, C.EatingOut, C.Transport, C.Shopping, C.Digital, C.Leisure];

    public static HabitTopic? Of(Payment p)
    {
        var code = int.TryParse(p.Code, out var c) ? c : 0;
        var name = $" {(Merchants.NameOf(p) is { } n ? Merchants.Plain(n) : "")} ";
        foreach (var rule in Rules)
            if (rule.Codes.Contains(code) || rule.Words.Any(w => name.Contains(w, StringComparison.Ordinal))) return rule.Topic;
        return null;
    }
}
