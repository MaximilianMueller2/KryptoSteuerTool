using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Wealth;

/// <summary>Geldfluss je Monat; alle Daten sind erfunden.</summary>
public class CashFlowTests
{
    private const string OwnIban = "DE02120300000000202051", ForeignIban = "DE89370400440532013000";
    private static readonly Guid Giro = Guid.NewGuid(), Savings = Guid.NewGuid(), Broker = Guid.NewGuid(), Exchange = Guid.NewGuid();
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Asset Usd = new() { Symbol = "USD", Class = AssetClass.Fiat };
    private static readonly Asset Sol = new() { Symbol = "SOL", Class = AssetClass.Crypto };
    private static readonly Dictionary<Guid, Asset> Assets = new[] { Eur, Usd, Sol }.ToDictionary(a => a.Id);
    private static readonly DateOnly Today = new(2026, 12, 29);
    private int _keys;

    private static DateTimeOffset At(string day) => new(DateOnly.Parse(day), new TimeOnly(12, 0), TimeSpan.Zero);

    private static Transaction Booking(TransactionType type, decimal amount, string day, Asset? asset = null, Guid? account = null, decimal fee = 0m)
    {
        var outgoing = type is TransactionType.Withdrawal or TransactionType.Fee or TransactionType.Tax or TransactionType.Spend;
        var t = new Transaction
        {
            Type = type, TimestampUtc = At(day), AccountId = account ?? Broker, Source = "test",
            Legs = [new() { AssetId = (asset ?? Eur).Id, Amount = Math.Abs(amount), Direction = outgoing == amount > 0 ? LegDirection.Out : LegDirection.In }],
        };
        if (fee > 0) t.Legs.Add(new() { AssetId = Eur.Id, Amount = fee, Direction = LegDirection.Out, IsFee = true });
        return t;
    }

    private BankMoveEntry Move(decimal amount, string day, string? iban = null, Guid? account = null, string currency = "EUR", string? own = OwnIban) =>
        new($"k{_keys++}", new(account ?? Giro, DateOnly.Parse(day), amount, currency), new("Gegenüber", null, iban, own, null));

    private static CashFlowView? Flow(IReadOnlyList<Transaction>? bookings = null, IReadOnlyList<BankMoveEntry>? moves = null, IReadOnlyList<CardPayment>? cards = null, string? iban = null,
        Func<string, DateOnly, decimal?>? price = null) =>
        CashFlow.Build(new CashFlowInput(bookings ?? [], Assets, Today) { Banks = new HashSet<Guid> { Giro, Savings }, Moves = moves ?? [], Cards = cards ?? [], OwnIbans = iban is null ? new Dictionary<string, Guid>() : new() { [iban] = Broker } }, price ?? ((_, _) => null));

    [Fact]
    public void Ohne_Buchungen_gibt_es_nichts() => Flow().Should().BeNull();

    [Fact]
    public void Ertraege_Kosten_und_Einzahlungen_je_Monat_ohne_Luecken()
    {
        var flow = Flow([
            Booking(TransactionType.Deposit, 500m, "2026-10-02"), Booking(TransactionType.Withdrawal, 80m, "2026-12-05"),
            Booking(TransactionType.Dividend, 12m, "2026-10-15"), Booking(TransactionType.Tax, 3m, "2026-10-15"), Booking(TransactionType.Tax, -1m, "2026-12-20"),
            Booking(TransactionType.Interest, 2.5m, "2026-12-01"), Booking(TransactionType.Bonus, 4m, "2026-12-01"), Booking(TransactionType.Fee, 5m, "2026-12-03"),
            Booking(TransactionType.Deposit, 20m, "2026-12-04", fee: 1m),
        ])!;

        flow.Months.Should().Equal(
            new CashFlowMonth(new(2026, 10, 1)) { PaidIn = 500m, Dividends = 12m, Taxes = 3m },
            new CashFlowMonth(new(2026, 11, 1)),
            new CashFlowMonth(new(2026, 12, 1)) { PaidIn = 20m, PaidOut = 80m, Interest = 2.5m, Rewards = 4m, Fees = 6m, Taxes = -1m });
        flow.BankSince.Should().BeNull();
        flow.HasCards.Should().BeFalse();
    }

    [Fact]
    public void Ertraege_in_Coins_zaehlen_zum_Kurs_ihres_Tages_und_nie_als_null()
    {
        var flow = Flow([Booking(TransactionType.Staking, 2m, "2026-12-01", Sol), Booking(TransactionType.Staking, 1m, "2026-12-29", Sol), Booking(TransactionType.Staking, 1m, "2026-11-01", Sol), Booking(TransactionType.Interest, 9m, "2026-12-01", Usd)],
            price: (_, day) => day == new DateOnly(2026, 12, 1) ? 100m : day == Today.AddDays(-1) ? 110m : null)!;
        flow.Months.Should().Equal(new CashFlowMonth(new(2026, 11, 1)), new CashFlowMonth(new(2026, 12, 1)) { Rewards = 310m });
        flow.WithoutValue.Should().Be(2, "ein Staking ohne Kurs und Zinsen in Dollar");
    }

    [Fact]
    public void Einnahmen_und_Ausgaben_kommen_von_der_Bank_und_der_Karte()
    {
        var flow = Flow(moves: [Move(2_000m, "2026-12-01", ForeignIban), Move(-700m, "2026-12-02", ForeignIban), Move(-30m, "2026-12-03"), Move(-9m, "2026-12-03", currency: "USD")],
            cards: [new(Broker, At("2026-11-30"), -12.5m), new(Broker, At("2026-12-10"), -20m), new(Broker, At("2026-12-11"), 5m)])!;
        flow.Months.Should().Equal(new CashFlowMonth(new(2026, 11, 1)) { Spending = 12.5m }, new CashFlowMonth(new(2026, 12, 1)) { Income = 2_000m, Spending = 745m });
        flow.BankSince.Should().Be(new DateOnly(2026, 12, 1));
        flow.HasCards.Should().BeTrue();
        flow.WithoutValue.Should().Be(1);
    }

    [Fact]
    public void Ueberweisungen_auf_ein_eigenes_Konto_zaehlen_nicht()
    {
        // Tagesgeld verbunden (IBAN aus der Freigabe) oder nur als Konto mit Kennung angelegt.
        Flow(moves: [Move(-300m, "2026-12-01", "de02 1203 0000 0000 2020 51", own: ForeignIban), Move(300m, "2026-12-02", ForeignIban, Savings)])!.Months.Should().Equal(new CashFlowMonth(new(2026, 12, 1)));
        Flow(moves: [Move(-300m, "2026-12-01", ForeignIban)], iban: "DE89 3704 0044 0532 0130 00")!.Months.Should().Equal(new CashFlowMonth(new(2026, 12, 1)));
    }

    [Fact]
    public void Einzahlung_beim_Broker_ist_keine_Ausgabe_der_Bank()
    {
        var flow = Flow([Booking(TransactionType.Deposit, 500m, "2026-12-03"), Booking(TransactionType.Withdrawal, 80m, "2026-12-10")],
            [Move(-500m, "2026-12-01", ForeignIban), Move(-500m, "2026-12-20", ForeignIban), Move(80m, "2026-12-11")])!;
        flow.Months.Should().Equal(new CashFlowMonth(new(2026, 12, 1)) { Spending = 500m, PaidIn = 500m, PaidOut = 80m });
    }

    [Fact]
    public void Umbuchung_zwischen_zwei_Brokern_ist_weder_Ein_noch_Auszahlung()
    {
        Flow([Booking(TransactionType.Withdrawal, 250m, "2026-12-03"), Booking(TransactionType.Deposit, 250m, "2026-12-05", account: Exchange)])!.Months.Should().Equal(new CashFlowMonth(new(2026, 12, 1)));
        Flow([Booking(TransactionType.Withdrawal, 250m, "2026-12-03"), Booking(TransactionType.Deposit, 250m, "2026-12-12", account: Exchange), Booking(TransactionType.Deposit, 250m, "2026-12-04")])!
            .Months.Should().Equal(new CashFlowMonth(new(2026, 12, 1)) { PaidIn = 500m, PaidOut = 250m });
    }

    [Fact]
    public void Gleicher_Betrag_an_fremde_Konten_ist_keine_eigene_Ueberweisung() =>
        Flow(moves: [Move(-50m, "2026-12-01", ForeignIban), Move(50m, "2026-12-02", "DE75512108001245126199", Savings)])!.Months.Should().Equal(new CashFlowMonth(new(2026, 12, 1)) { Income = 50m, Spending = 50m });

    private static OwnMove? Found(BankMoveEntry move, IReadOnlyList<BankMoveEntry>? others = null, params Transaction[] bookings) => CashFlow.OwnMoves(new CashFlowInput(bookings, Assets, Today)
        { Banks = new HashSet<Guid> { Giro, Savings }, Moves = [move, .. others ?? []] }).GetValueOrDefault((move.Move.AccountId, move.Key));

    private BankMoveEntry Named(decimal amount, string day, string? name, string? purpose = null, string? kind = null) => new($"k{_keys++}", new(Giro, DateOnly.Parse(day), amount, "EUR"), new(name, purpose, null, null, kind));

    [Theory]
    [InlineData("2026-12-01", "2026-12-01", OwnMoveBasis.SameDay, false)]
    [InlineData("2026-12-01", "2026-12-04", OwnMoveBasis.Later, true)]
    // Donnerstag bis Dienstag sind drei Banktage; der Broker schreibt am Samstag gut, die Bank bucht am Montag.
    [InlineData("2026-12-03", "2026-12-08", OwnMoveBasis.Later, true)]
    [InlineData("2026-12-07", "2026-12-05", OwnMoveBasis.Later, true)]
    public void Gleicher_Betrag_auf_einem_anderen_Konto_binnen_drei_Banktagen(string sent, string arrived, OwnMoveBasis basis, bool likely) =>
        Found(Named(-500m, sent, null), null, Booking(TransactionType.Deposit, 500m, arrived)).Should().Be(new OwnMove(Broker, DateOnly.Parse(arrived), basis, likely));

    [Fact]
    public void Nach_mehr_als_drei_Banktagen_ist_es_Zufall() => Found(Named(-500m, "2026-12-01", null), null, Booking(TransactionType.Deposit, 500m, "2026-12-07")).Should().BeNull();

    [Theory]
    [InlineData("Kaufland Beispielstadt//Beispielstadt/DE", null, null)]
    [InlineData("Laden", "2026-12-01T13:23 Debitk.22 2030-12", null)]
    [InlineData("Laden", null, "Kartenzahlung")]
    [InlineData("Vermieter", "Miete Dezember", null)]
    public void Einkauf_und_Miete_sind_nie_eine_eigene_Ueberweisung(string name, string? purpose, string? kind) =>
        Found(Named(-50m, "2026-12-01", name, purpose, kind), null, Booking(TransactionType.Deposit, 50m, "2026-12-01")).Should().BeNull();

    [Fact]
    public void Hinweis_im_Zweck_geht_dem_kuerzeren_Abstand_vor_und_jede_Buchung_zaehlt_einmal()
    {
        BankMoveEntry friend = Named(-50m, "2026-12-02", "Anna"), saving = Named(-50m, "2026-12-01", "Ich", "Sparen");
        var deposit = Booking(TransactionType.Deposit, 50m, "2026-12-02");
        Found(saving, [friend], deposit).Should().Be(new OwnMove(Broker, new(2026, 12, 2), OwnMoveBasis.Later, false));
        Found(friend, [saving], deposit).Should().BeNull();
    }

    [Fact]
    public void Bekanntes_Gegenkonto_belegt_seine_Gegenbuchung()
    {
        // Die Überweisung mit IBAN gehört zur Einzahlung; der gleiche Betrag an Anna bleibt eine Ausgabe.
        BankMoveEntry toSavings = Move(-50m, "2026-12-01", ForeignIban), friend = Named(-50m, "2026-12-02", "Anna"), arrived = Move(50m, "2026-12-02", OwnIban, Savings, own: ForeignIban);
        Found(toSavings, [friend, arrived]).Should().Be(new OwnMove(Savings, new(2026, 12, 2), OwnMoveBasis.Iban, false));
        Found(friend, [toSavings, arrived]).Should().BeNull();
        Found(Move(-50m, "2026-12-01", ForeignIban), [Move(1m, "2026-12-01", account: Savings, own: ForeignIban)]).Should().Be(new OwnMove(Savings, null, OwnMoveBasis.Iban, false));
    }

    [Fact]
    public void Umsaetze_eines_Brokers_zaehlen_nicht_doppelt() => Flow([Booking(TransactionType.Interest, 1m, "2026-12-01")], [Move(1m, "2026-12-01", account: Broker)])!
        .Months.Should().Equal(new CashFlowMonth(new(2026, 12, 1)) { Interest = 1m });

    [Fact]
    public void Verworfene_Buchungen_und_Handel_bleiben_aussen_vor()
    {
        var ignored = Booking(TransactionType.Interest, 7m, "2026-12-01");
        ignored.Status = TransactionStatus.Ignored;
        Flow([ignored, Booking(TransactionType.FuturesPnL, 900m, "2026-12-02"), Booking(TransactionType.Deposit, 5m, "2026-12-02", Sol)]).Should().BeNull();
    }
}
