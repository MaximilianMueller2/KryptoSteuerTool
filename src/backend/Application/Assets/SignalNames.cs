using System.Globalization;

namespace KryptoSteuer.Application.Assets;

/// <summary>Namen der Signale und Indikatoren für Texte aus dem Backend; dieselben wie in der Oberfläche (<c>signal-texts.ts</c>, <c>factor-readings.ts</c>).</summary>
public static class SignalNames
{
    private static readonly Dictionary<string, string> Signals = new()
    {
        ["week-rsi-low"] = "Wochen-RSI unter {0}", ["week-rsi-high"] = "Wochen-RSI über {0}", ["mayer-low"] = "Mayer Multiple unter {0}", ["mayer-high"] = "Mayer Multiple über {0}",
        ["deep-drawdown"] = "Mehr als {0} % unter dem Jahreshoch", ["near-high"] = "Höchstens {0} % unter dem Jahreshoch", ["below-200w"] = "Unter dem 200-Week MA", ["above-200"] = "Über dem 200-Day MA",
        ["golden-cross"] = "Golden Cross (50-Day MA über 200-Day MA)", ["rsi-low"] = "RSI unter {0}", ["rsi-high"] = "RSI über {0}", ["macd-up"] = "MACD über der Signallinie", ["band-low"] = "Unter den Bollinger Bands",
        ["band-high"] = "Über den Bollinger Bands", ["momentum-up"] = "Plus in zwölf Monaten", ["relative-up"] = "Stärker als der ganze Markt", ["above-10m"] = "Über dem Schnitt von zehn Monaten",
        ["buffett-high"] = "Buffett Indicator höher als an {0} % der Zeit davor", ["cape-high"] = "CAPE höher als an {0} % der Zeit davor", ["premium-low"] = "Equity Risk Premium unter den tiefsten {0} % der Zeit davor",
        ["dividend-high"] = "Dividend Yield höher als an {0} % der Zeit davor", ["vix-high"] = "VIX über {0}", ["vix-low"] = "VIX unter {0}", ["spread-jump"] = "Credit Spread in sechs Monaten um mehr als {0} Punkte gestiegen",
        ["mood-fear"] = "Sentiment unter {0} (Angst)", ["mood-greed"] = "Sentiment über {0} (Gier)", ["curve-inverted"] = "Yield Curve unter null", ["yields-falling"] = "Zehnjahreszins niedriger als vor sechs Monaten",
        ["rates-falling"] = "Kurzfristiger Zins deutlich niedriger als vor einem Jahr", ["inflation-high"] = "Inflation über {0} %", ["sahm"] = "Sahm Rule ab {0}", ["real-low"] = "Real Price unter dem Zehnjahresschnitt",
        ["real-deep"] = "Real Price mehr als {0} % unter dem Zehnjahresschnitt", ["real-high"] = "Real Price mehr als {0} % über dem Zehnjahresschnitt", ["cot-low"] = "COT Index unter {0}", ["cot-high"] = "COT Index über {0}",
        ["real-yield-falling"] = "Real Yield niedriger als vor sechs Monaten", ["dollar-falling"] = "US-Dollar schwächer als vor sechs Monaten", ["inflation-rising"] = "Inflation höher als vor einem Jahr",
    };

    private static readonly Dictionary<string, string> Indicators = new()
    {
        [Factor.Buffett] = "Buffett Indicator", [Factor.Cape] = "CAPE", [Factor.Premium] = "Equity Risk Premium", [Factor.Dividend] = "Dividend Yield", [Factor.RealPrice] = "Real Price", [Factor.GoldSilver] = "Gold/Silver Ratio",
        [Factor.Mood] = "Sentiment", [Factor.Vix] = "VIX", [Factor.Spread] = "Credit Spread", [Factor.Positions] = "COT", [Factor.OptionVolatility] = "Implied Volatility", [Factor.Curve] = "Yield Curve",
        [Factor.Yield] = "10-Year Yield", [Factor.ShortRate] = "3-Month Bill", [Factor.RealYield] = "Real Yield", [Factor.Dollar] = "US Dollar Index", [Factor.Inflation] = "Inflation", [Factor.Sahm] = "Sahm Rule",
        [Factor.CopperGold] = "Copper/Gold Ratio",
    };

    public static string Of(SignalRecord r) => string.Format(CultureInfo.InvariantCulture, Signals[r.Id], Math.Abs(r.Level ?? 0).ToString("0.##", CultureInfo.GetCultureInfo("de-DE")));

    public static string Indicator(string id) => Indicators[id];
}
