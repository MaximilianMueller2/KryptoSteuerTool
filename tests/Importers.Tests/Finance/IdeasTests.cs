using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Vorschläge und was sie gebracht haben; alle Daten sind erfunden.</summary>
public class IdeasTests
{
    private static readonly Guid Giro = Guid.NewGuid(), Exchange = Guid.NewGuid(), Broker = Guid.NewGuid(), Btc = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 29);
    private int _ids;

    private Payment Paid(string name, decimal amount, DateOnly day, string? purpose = null) => new($"p{_ids++}", Giro, day, amount) { Merchant = name, Purpose = purpose };

    private List<Payment> Monthly(string name, decimal amount, DateOnly from, int count) => [.. Enumerable.Range(0, count).Select(i => Paid(name, amount, from.AddMonths(i)))];

    private static IdeaInput Input(IReadOnlyList<Payment>? payments = null) => new(Today)
    {
        Spending = payments is null ? null : Spending.Build(payments, CategoryRules.Empty, Today, payments.Min(p => p.Day), 0, Today),
        Accounts = new Dictionary<Guid, string> { [Giro] = "Giro", [Exchange] = "Börse", [Broker] = "Broker" }, KnownUntil = new Dictionary<Guid, DateOnly> { [Exchange] = Today, [Broker] = Today },
    };

    private static List<AccountCost> Costs(Guid account, CostKind kind, decimal perMonth, int months, DateOnly? until = null) => [.. Enumerable.Range(0, months).Select(i => new AccountCost(account, (until ?? Today).AddMonths(-i), kind, perMonth))];

    [Fact]
    public void Abo_nennt_die_Kosten_im_Jahr_und_Vertraege_nur_den_Vergleich()
    {
        var ideas = Ideas.Find(Input([.. Monthly("Netflix", -12.99m, new(2026, 6, 3), 7), .. Monthly("HUK Coburg Versicherung", -40m, new(2025, 11, 5), 14), .. Monthly("Telekom", -39.99m, new(2025, 11, 7), 14), .. Monthly("Hausverwaltung Miete", -850m, new(2025, 11, 1), 14)])).Open;
        ideas.Select(i => (i.Kind, i.Name, i.Amount, i.Gain)).Should().BeEquivalentTo([(IdeaKind.Subscription, "Netflix", 155.88m, (decimal?)155.88m), (IdeaKind.Compare, "HUK Coburg Versicherung", 480m, null), (IdeaKind.Compare, "Telekom", 479.88m, null)]);
        ideas[0].Kind.Should().Be(IdeaKind.Subscription);
    }

    [Fact]
    public void Junge_Vertraege_und_Kleinigkeiten_bleiben_still() =>
        Ideas.Find(Input([.. Monthly("HUK Coburg Versicherung", -40m, new(2026, 8, 5), 5), .. Monthly("Spotify", -0.99m, new(2026, 8, 5), 5)])).Open.Should().BeEmpty();

    [Fact]
    public void Gebuehren_der_Bank_aus_dem_Verwendungszweck()
    {
        var idea = Ideas.Find(Input([Paid("Musterbank", -9.90m, new(2026, 9, 30), "Entgeltabrechnung Kontofuehrung"), Paid("Musterbank", -14.10m, new(2026, 11, 30), "Sollzinsen Dispo"), Paid("Musterbank", -50m, new(2025, 3, 30), "Kontofuehrung"), Paid("REWE", -20m, new(2026, 11, 3))])).Open.Should().ContainSingle().Subject;
        (idea.Id, idea.Kind, idea.Amount, idea.Gain).Should().Be(("idea:bank-fees", IdeaKind.BankFees, 24m, 24m));
    }

    [Fact]
    public void Gebuehren_und_Funding_je_Konto_der_letzten_zwoelf_Monate()
    {
        var ideas = Ideas.Find(Input() with { Costs = [.. Costs(Exchange, CostKind.Fee, 10m, 20), .. Costs(Exchange, CostKind.Funding, 5m, 12), new(Exchange, Today, CostKind.Funding, -12m), .. Costs(Broker, CostKind.Fee, 1m, 12)] }).Open;
        ideas.Select(i => (i.Kind, i.Name, i.Amount, i.Gain)).Should().Equal((IdeaKind.TradingFees, "Börse", 120m, null), (IdeaKind.Funding, "Börse", 48m, null));
        (ideas[0].AccountId, ideas[0].Count, ideas[1].Count).Should().Be((Exchange, 12, null));
    }

    [Fact]
    public void Einbehaltene_Steuern_erinnern_an_den_Freistellungsauftrag_und_sind_gedeckelt()
    {
        var idea = Ideas.Find(Input() with { Costs = [new(Broker, new(2026, 5, 2), CostKind.Tax, 300m), new(Broker, new(2026, 6, 2), CostKind.Tax, -20m), new(Broker, new(2025, 6, 2), CostKind.Tax, 90m)] }).Open.Should().ContainSingle().Subject;
        (idea.Id, idea.Name, idea.Amount, idea.Gain).Should().Be(("idea:tax:2026", "Broker", 280m, 263.75m));
        // Bis Ende Juli geht es noch um die Erklärung für das Vorjahr.
        Ideas.Find(Input() with { Today = new(2026, 3, 1), Costs = [new(Broker, new(2025, 6, 2), CostKind.Tax, 90m)] }).Open.Should().ContainSingle().Which.Id.Should().Be("idea:tax:2025");
    }

    private static OpenLot Lot(decimal cost, decimal? value, int freeInDays = 100) => new(Exchange, Btc, Today.AddDays(freeInDays), cost, value);

    [Fact]
    public void Verluste_mindern_einen_Gewinn_ueber_der_Freigrenze_soweit_FIFO_es_zulaesst()
    {
        var input = Input() with { PrivateGain = 1_500m, PrivateLimit = 1_000m, Lots = [Lot(500m, 300m), Lot(400m, 500m), Lot(900m, 500m), Lot(100m, 200m)] };
        // Verkauft wird immer das Älteste zuerst: −200, dann −100, dann −500.
        var idea = Ideas.Find(input).Open.Should().ContainSingle().Subject;
        (idea.Id, idea.Kind, idea.Amount, idea.Part, idea.Gain).Should().Be(("idea:loss:2026", IdeaKind.LossSale, 1_500m, 500m, null));
        // Nach der Haltefrist zählt ein Verlust nicht mehr.
        Ideas.Find(input with { Lots = [Lot(500m, 100m, -1)] }).Open.Should().BeEmpty();
        Ideas.Find(input with { Lots = [Lot(500m, null), Lot(500m, 100m)] }).Open.Should().BeEmpty();
        Ideas.Find(input with { OpenPoints = true }).Open.Should().ContainSingle().Which.Uncertain.Should().BeTrue();
    }

    [Fact]
    public void Freigrenze_ausnutzen_nur_im_letzten_Quartal()
    {
        var input = Input() with { PrivateGain = 200m, PrivateLimit = 1_000m, Lots = [Lot(500m, 900m)] };
        var idea = Ideas.Find(input).Open.Should().ContainSingle().Subject;
        (idea.Kind, idea.Amount, idea.Part).Should().Be((IdeaKind.FreeLimit, 799.99m, 400m));
        Ideas.Find(input with { Today = new(2026, 9, 1) }).Open.Should().BeEmpty();
        // Die Frist geht vor dem größeren Betrag.
        Ideas.Find(input with { Costs = [new(Broker, new(2026, 5, 2), CostKind.Tax, 200m)] }).Open.Select(i => i.Kind).Should().Equal(IdeaKind.FreeLimit, IdeaKind.TaxAllowance);
    }

    [Fact]
    public void Ausgeblendetes_und_Angenommenes_steht_getrennt()
    {
        var input = Input([.. Monthly("Netflix", -12.99m, new(2026, 6, 3), 7), .. Monthly("Spotify", -10.99m, new(2026, 6, 4), 7)]);
        var all = Ideas.Find(input).Open;
        var view = Ideas.Find(input with { Dismissed = [all[0].Id], Accepted = new Dictionary<string, AcceptedIdea> { [all[1].Id] = Ideas.Accept(all[1], Today) } });
        (view.Open.Count, view.Hidden.Single().Name, view.Accepted.Single().Name).Should().Be((0, "Netflix", "Spotify"));
    }

    [Fact]
    public void Gekuendigtes_zaehlt_mit_jeder_ausgebliebenen_Zahlung()
    {
        var accepted = new AcceptedIdea(IdeaKind.Subscription, "Netflix", new(2026, 8, 20), 144m);
        AcceptedState State(List<Payment> payments) => Ideas.Find(Input([.. payments, Paid("REWE", -20m, new(2026, 12, 3))]) with { Accepted = new Dictionary<string, AcceptedIdea> { [$"idea:contract:NETFLIX"] = accepted } }).Accepted.Single();
        // Letzte Zahlung im August: September bis Dezember blieben aus.
        var ended = State(Monthly("Netflix", -12m, new(2026, 3, 3), 6));
        (ended.Outcome, ended.Saved).Should().Be((IdeaOutcome.Saved, 48m));
        var same = State(Monthly("Netflix", -12m, new(2026, 3, 3), 10));
        (same.Outcome, same.Saved).Should().Be((IdeaOutcome.Unchanged, 0m));
        var cheaper = State([.. Monthly("Netflix", -12m, new(2026, 3, 3), 7), .. Monthly("Netflix", -8m, new(2026, 10, 3), 3)]);
        (cheaper.Outcome, cheaper.Saved).Should().Be((IdeaOutcome.Saved, 12m));
        State([]).Outcome.Should().Be(IdeaOutcome.Unknown);
    }

    [Fact]
    public void Gebuehren_werden_erst_nach_drei_Monaten_verglichen()
    {
        AcceptedState State(DateOnly on, decimal perMonth) => Ideas.Find(Input() with
        {
            Costs = Costs(Exchange, CostKind.Fee, perMonth, 6), Accepted = new Dictionary<string, AcceptedIdea> { [$"idea:fees:{Exchange:N}"] = new(IdeaKind.TradingFees, "Börse", on, 730m) },
        }).Accepted.Single();
        State(Today.AddDays(-60), 1m).Outcome.Should().Be(IdeaOutcome.TooEarly);
        // 100 Tage zu 2 € wären 200 €; angefallen sind vier mal 20 €.
        var state = State(Today.AddDays(-100), 20m);
        (state.Outcome, state.Saved).Should().Be((IdeaOutcome.Saved, 120m));
        State(Today.AddDays(-100), 90m).Outcome.Should().Be(IdeaOutcome.Unchanged);
    }

    [Fact]
    public void Kosten_je_Konto_kommen_aus_den_Buchungen()
    {
        var (eur, usdt) = (new Asset { Symbol = "EUR", Name = "Euro", Class = AssetClass.Fiat }, new Asset { Symbol = "USDT", Name = "Tether", Class = AssetClass.Stablecoin });
        Transaction Booked(TransactionType type, params TransactionLeg[] legs) => new() { Type = type, AccountId = Exchange, Source = "test", TimestampUtc = new(2026, 5, 2, 10, 0, 0, TimeSpan.Zero), Legs = [.. legs] };
        TransactionLeg Leg(Asset asset, decimal amount, LegDirection direction = LegDirection.Out, bool fee = false) => new() { AssetId = asset.Id, Amount = amount, Direction = direction, IsFee = fee };
        var input = new CashFlowInput([Booked(TransactionType.Buy, Leg(eur, 100m), Leg(usdt, 110m, LegDirection.In), Leg(eur, 1m, fee: true)), Booked(TransactionType.FundingFee, Leg(usdt, 10m)), Booked(TransactionType.FundingFee, Leg(usdt, 4m, LegDirection.In)),
            Booked(TransactionType.Tax, Leg(eur, 7m)), Booked(TransactionType.Dividend, Leg(eur, 7m, LegDirection.In))], new Dictionary<Guid, Asset> { [eur.Id] = eur, [usdt.Id] = usdt }, Today);
        CashFlow.Costs(input, (_, _) => 0.9m).Select(c => (c.Kind, c.Eur)).Should().Equal((CostKind.Fee, 1m), (CostKind.Funding, 9m), (CostKind.Funding, -3.6m), (CostKind.Tax, 7m));
        CashFlow.CostNeeds(input.Transactions, input.Assets, new(2026, 1, 1)).Keys.Should().Equal("USDT");
        CashFlow.CostNeeds(input.Transactions, input.Assets, new(2026, 6, 1)).Should().BeEmpty();
    }
}
