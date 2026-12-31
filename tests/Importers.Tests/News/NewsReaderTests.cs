using KryptoSteuer.Application.News;

namespace KryptoSteuer.Importers.Tests.News;

/// <summary>Alle Meldungen sind erfunden.</summary>
public sealed class NewsReaderTests
{
    [Theory]
    [InlineData("JUST IN: Federal Reserve cuts interest rates by 25bps.", NewsTopic.Rates, NewsTone.Good)]
    [InlineData("BREAKING: Fed raises interest rates by 50 basis points.", NewsTopic.Rates, NewsTone.Bad)]
    [InlineData("JUST IN: US CPI inflation falls to 2.1%, lower than expectations.", NewsTopic.Rates, NewsTone.Good)]
    [InlineData("JUST IN: Fed will not cut interest rates this year, official says.", NewsTopic.Rates, NewsTone.Open)]
    [InlineData("BREAKING: 🇺🇸 US military strikes harbour abroad.", NewsTopic.Conflict, NewsTone.Bad)]
    [InlineData("JUST IN: Ceasefire agreed after weeks of war.", NewsTopic.Conflict, NewsTone.Open)]
    [InlineData("JUST IN: Both countries sign peace deal.", NewsTopic.Conflict, NewsTone.Good)]
    [InlineData("JUST IN: President announces 25% tariffs on all imports.", NewsTopic.Conflict, NewsTone.Bad)]
    [InlineData("JUST IN: SEC approves first spot Solana ETF.", NewsTopic.Law, NewsTone.Good)]
    [InlineData("JUST IN: Country bans Bitcoin mining.", NewsTopic.Law, NewsTone.Bad)]
    [InlineData("JUST IN: Government bans phones in schools.", NewsTopic.Law, NewsTone.Open)]
    [InlineData("JUST IN: Crypto exchange hacked, $80 million stolen.", NewsTopic.Security, NewsTone.Bad)]
    [InlineData("JUST IN: Large bank hit by cyberattack.", NewsTopic.Security, NewsTone.Open)]
    [InlineData("JUST IN: BlackRock buys $500 million worth of Bitcoin.", NewsTopic.Funds, NewsTone.Good)]
    [InlineData("JUST IN: Spot Bitcoin ETFs record $900 million in outflows.", NewsTopic.Funds, NewsTone.Bad)]
    [InlineData("JUST IN: S&P 500 hits new all-time high.", NewsTopic.Economy, NewsTone.Good)]
    [InlineData("JUST IN: Bitcoin falls under $48,000.", NewsTopic.Price, NewsTone.Open)]
    [InlineData("BREAKING: Bitcoin falls under $48,000 after US military strikes.", NewsTopic.Conflict, NewsTone.Bad)]
    [InlineData("JUST IN: Robot wins marathon.", NewsTopic.Other, NewsTone.Open)]
    [InlineData("JUST IN: Will the Fed cut interest rates?", NewsTopic.Rates, NewsTone.Open)]
    public void Ordnet_Thema_und_uebliche_Lesart_ein(string text, NewsTopic topic, NewsTone tone)
    {
        var reading = NewsReader.Read(text);
        (reading.Topic, reading.Tone).Should().Be((topic, tone));
        reading.IsNews.Should().BeTrue();
    }

    [Theory]
    [InlineData("Bitcoin will explode next year. Position accordingly.")]
    [InlineData("Manifesting a bull run like this.")]
    [InlineData("JUST IN: Get 100 USDT when you sign up with our partner #ad")]
    public void Meinung_und_Werbung_sind_keine_Nachricht(string text) => NewsReader.Read(text).IsNews.Should().BeFalse();

    [Theory]
    [InlineData("Monetary policy decisions", true, NewsTopic.Rates)]
    [InlineData("Minutes of the Federal Open Market Committee, December", true, NewsTopic.Rates)]
    [InlineData("Minutes of the Board's discount rate meetings", true, NewsTopic.Rates)]
    [InlineData("LIVE NOW: Reporters answer your questions on Bitcoin", false, NewsTopic.Price)]
    public void Bei_Redaktionen_und_Behoerden_ist_jeder_Beitrag_eine_Nachricht_ausser_Werbung(string text, bool isNews, NewsTopic topic)
    {
        NewsReader.Read(text).IsNews.Should().BeFalse();
        var reading = NewsReader.Read(text, newsroom: true);
        reading.IsNews.Should().Be(isNews);
        if (isNews) reading.Topic.Should().Be(topic);
    }

    [Theory]
    [InlineData("JUST IN: $ETH and Bitcoin rise.", "BTC,ETH")]
    [InlineData("JUST IN: Ripple signs deal, XRP up.", "XRP")]
    [InlineData("JUST IN: Bitcoin Cash is up 10%.", "BCH")]
    [InlineData("JUST IN: Company reports stellar results near the top, link in bio.", "")]
    [InlineData("JUST IN: $NEAR and Stellar up 10%.", "XLM,NEAR")]
    public void Erkennt_Coins_ohne_gewoehnliche_Woerter_zu_verwechseln(string text, string coins) => string.Join(',', NewsReader.Read(text).Coins).Should().Be(coins);

    [Fact]
    public void Ueberschrift_kommt_ohne_Vorsatz_Quelle_und_Kanal()
    {
        NewsReader.Read("JUST IN: 🇮🇳 Bank pauses app.\n\n🔴Source: News Terminal\n\n@OtherChannel").Title.Should().Be("🇮🇳 Bank pauses app.");
        NewsReader.Read("BREAKING: 🚨 Bitcoin just dropped.\n\n$68 Billion gone.").Title.Should().Be("Bitcoin just dropped.");
        NewsReader.Read("JUST IN: Banks hit:\n\n• One\n• Two").Title.Should().Be("Banks hit: One, Two");
    }

    [Fact]
    public void Dieselbe_Meldung_aus_zwei_Kanaelen_gilt_als_eine()
    {
        const string first = "Bitcoin falls under $48,000 after President announces US military strike on island.";
        NewsReader.Same(first, "Bitcoin just dropped below $48,000 as President announced a US military strike on island.").Should().BeTrue();
        NewsReader.Same(first, "Bitcoin reclaims $50,000").Should().BeFalse();
        NewsReader.Same("Large bank hit by cyberattack", "Second telecom company hit by cyberattack").Should().BeFalse();
    }
}
