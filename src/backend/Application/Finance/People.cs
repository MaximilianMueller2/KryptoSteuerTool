using System.Globalization;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// Empfänger, die sehr wahrscheinlich Menschen sind. Bei ihnen kann jede Zahlung etwas anderes sein: einmal Pizza, einmal Urlaub. Eine Antwort gilt deshalb nur für diese Zahlung, bei einer Reihe gleicher Beträge für die Reihe.
/// </summary>
public sealed class People
{
    /// <summary>So oft derselbe Betrag an denselben Menschen ist eine Reihe, etwa Miete oder ein Anteil am Handyvertrag.</summary>
    private const int LeastSeries = 3;
    private readonly HashSet<string> keys = [], series = [];

    public static readonly People None = new([]);

    public People(IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> known)
    {
        foreach (var shop in known.Where(k => k.Payment is { Card: false, Own: false } && k.Basis != CategoryBasis.MerchantCode).GroupBy(k => Merchants.ShopOf(k.Payment)))
        {
            if (shop.Key is not { Service: false } of || !LooksLikeOne(of.Name) || Categorizer.KnowsName(shop.First().Payment) || shop.Any(k => Merchants.IsBusiness(k.Payment) || Merchants.IsAssociation(k.Payment))) continue;
            keys.Add(of.Key);
            series.UnionWith(shop.Where(k => k.Payment.Amount < 0).GroupBy(k => k.Payment.Amount).Where(g => g.Count() >= LeastSeries).Select(g => SeriesKey(of.Key, g.Key)));
        }
    }

    public bool Has(Payment p) => !p.Card && !p.Own && Merchants.ShopOf(p) is { Service: false } shop && keys.Contains(shop.Key);

    public bool InSeries(Payment p) => p.Amount < 0 && Has(p) && series.Contains(SeriesKey(Merchants.ShopOf(p)!.Key, p.Amount));

    /// <summary>Kennung einer Regel für gleiche Beträge an denselben Menschen. „=“ kommt in keiner Kennung eines Ladens vor.</summary>
    public static string SeriesKey(string shop, decimal amount) => string.Create(CultureInfo.InvariantCulture, $"{shop}={Math.Abs(amount):0.00}");

    private static readonly HashSet<string> NotPeople = new(StringComparer.Ordinal)
    {
        "EV", "VEREIN", "VERBAND", "VERBUND", "STIFTUNG", "STADT", "GEMEINDE", "LANDKREIS", "AMT", "KASSE", "BANK", "SPARKASSE", "VOLKSBANK", "CLUB", "GBR", "EG", "PARTNER", "SHOP", "STORE", "SERVICE", "SERVICES", "HANDEL", "HANDELS", "VERTRIEB", "VERTRIEBS",
        "TECHNIK", "GRUPPE", "GROUP", "EUROPE", "DEUTSCHLAND", "GERMANY", "INTERNATIONAL", "ONLINE", "MEDIA", "DIGITAL", "SYSTEMS", "SOLUTIONS", "CENTER", "ZENTRUM", "HAUS", "LADEN", "MARKT", "VERLAG", "AGENTUR", "STUDIO", "KIRCHE", "PFARREI", "SCHULE",
    };

    /// <summary>Kein Nachname endet so; „Musterbank Kredit“ ist deshalb kein Mensch.</summary>
    private static readonly string[] NotEndings = ["BANK", "KASSE", "KREDIT", "VERSICHERUNG", "VERWALTUNG", "WERK", "WERKE", "GESELLSCHAFT", "GENOSSENSCHAFT", "HANDEL", "SERVICE", "TECHNIK", "VEREIN", "VERBAND", "ZENTRUM", "SCHULE", "PRAXIS", "KANZLEI"];

    private static bool LooksLikeOne(string name)
    {
        var words = Merchants.Plain(name).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length is >= 1 and <= 5 && !name.Contains('/') && words.All(w => w.All(char.IsLetter) && !NotPeople.Contains(w) && !NotEndings.Any(e => w.EndsWith(e, StringComparison.Ordinal)));
    }
}
