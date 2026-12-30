using FluentAssertions;
using KryptoSteuer.Application.Ai;
using Xunit;

namespace KryptoSteuer.Importers.Tests.Ai;

/// <summary>Was die KI gerade erst belegt gefunden hat, sucht sie beim nächsten Wert nicht noch einmal.</summary>
public class AiFindingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private static AiFinding Found(string kind, string topic, int hours, string text = "Die Fed ließ den Zins am 16.12. unverändert.", string? url = "https://a.example/fed") => new(kind, "Probe", topic, text, url, Now.AddHours(-hours));

    [Fact]
    public void Gleiche_Themen_gehen_mit_auch_wenn_sie_je_Auftrag_anders_heissen()
    {
        var all = new[] { Found("crypto", "policy", 3), Found("risk", "trade", 5, "Zölle ab Februar.", "https://a.example/zoll"), Found("crypto", "etf", 3) };
        AiFindings.Pick(all, "stocks", Now).Select(f => f.Topic).Should().Equal("policy", "trade");
        AiFindings.Pick(all, "commodities", Now).Select(f => f.Topic).Should().Equal("policy", "trade");
        AiFindings.Pick(all, "equities", Now).Should().BeEmpty("eine Firma fragt nach sich selbst, nicht nach dem Markt");
    }

    [Fact]
    public void Altes_Unbelegtes_und_Beitraege_aus_sozialen_Netzen_gehen_nicht_mit()
    {
        AiFindings.Pick([Found("crypto", "policy", 49), Found("crypto", "data", 1, url: null), Found("crypto", "budget", 1, text: " "), Found("crypto", "geopolitics", 1, url: "https://x.com/a/status/1")], "stocks", Now).Should().BeEmpty();
    }

    [Fact]
    public void Je_Thema_zaehlen_nur_die_beiden_neuesten_und_jede_Quelle_nur_einmal()
    {
        var all = new[] { Found("stocks", "policy", 9, url: "https://a.example/1"), Found("crypto", "policy", 2, url: "https://a.example/2"), Found("risk", "rates", 1, url: "https://a.example/2"), Found("commodities", "dollar", 4, url: "https://a.example/3") };
        AiFindings.Pick(all, "stocks", Now).Select(f => f.Url).Should().Equal("https://a.example/2", "https://a.example/3");
    }

    [Fact]
    public void Der_Text_nennt_Stand_und_Herkunft_aber_nie_die_fruehere_Wirkung()
    {
        AiFindings.Append("Daten\n", []).Should().Be("Daten\n");
        var text = AiFindings.Append("Daten\n", [Found("crypto", "policy", 3)]);
        text.Should().StartWith("Daten\n").And.Contain("- B1 Probe, 30.12. 09:00: Die Fed ließ den Zins am 16.12. unverändert.").And.Contain("Wirkung").And.NotContain("https://", "die Kennung ist kürzer als die Adresse");
    }

    [Fact]
    public void Eine_Kennung_wird_wieder_zur_Adresse_und_gilt_dann_als_belegt()
    {
        var reply = new AiReply("""{"factors":[{"url":"B1"},{"url": "B7"},{"url":"https://b.example/"}],"text":"B1"}""", "m", new(1, 1, 1), null, [new("Neu", "https://b.example/")], []);
        var read = AiFindings.Resolve(reply, [Found("crypto", "policy", 3)]);
        read.Json.Should().Be("""{"factors":[{"url":"https://a.example/fed"},{"url": "B7"},{"url":"https://b.example/"}],"text":"B1"}""");
        read.Sources.Select(s => s.Url).Should().Equal("https://b.example/", "https://a.example/fed");
        AiFindings.Resolve(reply, []).Should().BeSameAs(reply);
    }
}
