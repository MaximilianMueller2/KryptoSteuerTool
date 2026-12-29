using System.Text.Json;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Risk;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Risk;

public class RiskReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static AiReply Reply(object report, params string[] urls) => new(JsonSerializer.Serialize(report, Web), "modell", new(1, 2, 3), 0.4m, [.. urls.Select(u => new AiSource("Titel", u))], []);

    private static object Scenario(string topic, int probability = 10, int crash = 20, string trend = "steady", string url = "") => new { topic, probability, crash, trend, text = "Stand", threat = "", sign = "Zeichen", url };

    private static object Report(int probability = 9, int topics = 15, string url = "") => new
    {
        summary = "Kurz.", probability, reason = "Darum.", against = "Dagegen.",
        scenarios = RiskPrompt.Topics.Take(topics).Select((t, i) => Scenario(t.Id, 5 + i, url: url)).ToArray(),
        dates = new[] { new { when = "28.01.2027", what = "Sitzung", url } },
    };

    [Fact]
    public void Liest_die_Antwort_und_stellt_die_groesste_Gefahr_nach_vorn()
    {
        var r = RiskPrompt.Read(Reply(Report(url: "https://a.example/1"), "https://a.example/1"));

        r.Scenarios.Should().HaveCount(15);
        r.Scenarios[0].Topic.Should().Be("nature", "sie bekam hier die höchste Zahl");
        r.Scenarios.Should().OnlyContain(s => s.Url == "https://a.example/1");
        r.Dates.Single().Url.Should().NotBeNull();
    }

    [Theory]
    [InlineData("https://erfunden.example/")]
    [InlineData("javascript:alert(1)")]
    public void Adressen_ohne_Suchtreffer_fallen_weg(string url) =>
        RiskPrompt.Read(Reply(Report(url: url), "https://a.example/1", "javascript:alert(1)")).Scenarios.Should().OnlyContain(s => s.Url == null);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(95, 60)]
    public void Extreme_Zahlen_werden_begrenzt(int given, int kept) => RiskPrompt.Read(Reply(Report(given))).Probability.Should().Be(kept);

    [Fact]
    public void Unvollstaendige_Antworten_werden_abgelehnt()
    {
        var few = () => RiskPrompt.Read(Reply(Report(topics: 5)));
        var wrong = () => RiskPrompt.Read(Reply(Report(120)));
        var broken = () => RiskPrompt.Read(new("kein JSON", "m", new(1, 1, 0), 0.1m, [], []));

        few.Should().Throw<AiException>().Which.CostUsd.Should().Be(0.4m);
        wrong.Should().Throw<AiException>();
        broken.Should().Throw<AiException>();
    }

    [Fact]
    public void Nachgesehene_Messwerte_brauchen_eine_Zahl_und_eine_bekannte_Kennung()
    {
        object Gauge(string id, string value, string stress = "calm", string url = "") => new { id, value, when = "23.12.2026", stress, text = "Ruhig.", url };
        var node = JsonSerializer.SerializeToNode(Report(), Web)!.AsObject();
        node["gauges"] = JsonSerializer.SerializeToNode(new[] { Gauge("baltic", "1.900"), Gauge("move", "78", url: "https://a.example/1"), Gauge("putcall", ""), Gauge("erfunden", "1"), Gauge("cet1", "13 %", "schlimm"), Gauge("move", "99") }, Web);

        var gauges = RiskPrompt.Read(Reply(node, "https://a.example/1")).Gauges!;

        gauges.Select(g => g.Id).Should().Equal("move", "baltic");
        gauges[0].Should().BeEquivalentTo(new { Value = "78", Url = "https://a.example/1" });
        gauges[1].Url.Should().BeNull();
        RiskPrompt.Read(Reply(Report())).Gauges.Should().BeEmpty();
    }

    [Fact]
    public void Auftrag_nennt_alle_Themen_und_das_Schema_passt_dazu()
    {
        foreach (var (id, _) in RiskPrompt.Topics.Concat(RiskPrompt.Gauges))
        {
            RiskPrompt.Instructions.Should().Contain($"\n{id}: ");
            RiskPrompt.Schema.Should().Contain($"\"{id}\"");
        }
    }

    [Fact]
    public void Die_Eingabe_nennt_Chance_Zeichen_und_Bilanz()
    {
        var app = CrashModel.Calculate(CrashModelTests.World(), new(2026, 12, 28))!;

        var text = RiskPrompt.Input(app, [], new(2026, 12, 28));

        text.Should().Contain("Stand 28.12.2026").And.Contain("0 von 4 Zeichen").And.Contain("Yield Curve: ruhig").And.Contain("gab es 7 Abstürze");
    }

    [Fact]
    public void Auffaellige_Anzeichen_mit_Erklaerung_unauffaellige_nur_mit_Zahlen()
    {
        var app = CrashModel.Calculate(CrashModelTests.World(), new(2026, 12, 28))!;
        RiskSign Sign(string name, bool active, SignRecord? record) => app.Signs[0] with { Name = name, Active = active, Reading = $"Satz zu {name}.", Record = record };
        var past = app.Signs.Select(s => s.Record).First(r => r is not null)! with { After = 0.11, Else = 0.043, Steady = true };

        var text = RiskPrompt.Input(app with { Context = [Sign("Laut", true, past), Sign("Leise", false, past with { Steady = false }), Sign("Neu", false, null)] }, [], new(2026, 12, 28));

        text.Should().Contain("- Auffällig: Laut 11/4,3*. Satz zu Laut.\n").And.Contain("- Unauffällig: Leise 11/4,3, Neu.\n").And.NotContain("Satz zu Leise");
    }

    [Fact]
    public void Eine_Pruefung_zaehlt_eine_Woche_voll_und_nach_vier_Wochen_nicht_mehr()
    {
        RiskBlend.Judge(Now.AddDays(-3), 600, 610, Now).Should().Be((ReviewState.Active, RiskBlend.MaxWeight));
        RiskBlend.Judge(Now.AddDays(-20), 600, 610, Now).Weight.Should().BeInRange(0.05, 0.2);
        RiskBlend.Judge(Now.AddDays(-28), 600, 610, Now).Should().Be((ReviewState.Old, 0d));
        RiskBlend.Judge(Now.AddDays(-1), 600, 530, Now).Should().Be((ReviewState.Moved, 0d));
        RiskBlend.Judge(Now.AddDays(-1), null, 530, Now).State.Should().Be(ReviewState.Active);
    }

    [Fact]
    public void Die_Mischung_liegt_zwischen_beiden_und_naeher_an_der_App()
    {
        RiskBlend.Mix(0.05, 0.2, RiskBlend.MaxWeight).Should().BeInRange(0.07, 0.09);
        RiskBlend.Mix(0.05, 0.2, 0).Should().Be(0.05);
        RiskBlend.Mix(0.05, 0.05, RiskBlend.MaxWeight).Should().BeApproximately(0.05, 1e-9);
    }

    [Fact]
    public void Erneuert_wird_nur_mit_Einstellung_und_hoechstens_einmal_am_Tag()
    {
        RiskSettings Settings(bool weekly, DateTimeOffset? tried = null) => new() { Weekly = weekly, Provider = "claude", TriedAtUtc = tried };

        RiskBlend.IsDue(Settings(false), null, Now).Should().BeFalse();
        RiskBlend.IsDue(Settings(true), null, Now).Should().BeTrue();
        RiskBlend.IsDue(Settings(true, Now.AddHours(-3)), null, Now).Should().BeFalse();
        RiskBlend.IsDue(Settings(true), (ReviewState.Active, Now.AddDays(-3)), Now).Should().BeFalse();
        RiskBlend.IsDue(Settings(true), (ReviewState.Active, Now.AddDays(-8)), Now).Should().BeTrue();
        RiskBlend.IsDue(Settings(true), (ReviewState.Moved, Now.AddDays(-2)), Now).Should().BeTrue();
    }

    [Fact]
    public void Prueft_spaeter_ob_ein_Absturz_kam()
    {
        var data = CrashModelTests.World();

        CrashModel.Crashed(data, new(1970, 12, 15), new(2026, 12, 28)).Should().BeTrue();
        CrashModel.Crashed(data, new(1968, 5, 15), new(2026, 12, 28)).Should().BeFalse();
        CrashModel.Crashed(data, new(2026, 10, 15), new(2026, 12, 28)).Should().BeNull();
    }
}
