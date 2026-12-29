using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Freies Geld, Reserve und Ziele; alle Daten sind erfunden.</summary>
public class BudgetTests
{
    private static readonly Guid Giro = Guid.NewGuid(), Savings = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 29);
    [Fact]
    public void Kredit_aus_dem_Vermoegen_kommt_im_Finanzplan_an()
    {
        var giro = new WealthPosition(WealthClass.Cash, "EUR", "EUR", Giro, null, 3_000m, 1m, 3_000m, null, null, WealthBasis.Exchange);
        // Schulden stehen je Position als positiver Betrag, so liefert sie WealthBuilder.
        var loan = new WealthPosition(WealthClass.Debt, "Ratenkredit", null, Giro, null, null, null, 5_000m, null, null, WealthBasis.Manual) { Loan = new(12m, 200m, new(2029, 1, 1), 900m) };
        var money = Holdings.From(new(default, -2_000m, [new(WealthClass.Cash, 3_000m, [giro], []), new(WealthClass.Debt, -5_000m, [loan], [])], [], []));
        money.Debts.Should().Equal(new OpenDebt("Ratenkredit", 5_000m, 12m, 200m));
        money.Accounts[Giro].Should().Be(new AccountMoney(3_000m, 3_000m));
    }

    private static readonly Holdings NoMoney = new(null, new Dictionary<Guid, AccountMoney>());
    private int _ids;

    private Payment Paid(string name, decimal amount, DateOnly day) => new($"p{_ids++}", Giro, day, amount) { Merchant = name };

    /// <summary>Gehalt, Miete und Einkäufe; der erste Monat ist angebrochen, der letzte läuft noch.</summary>
    private List<Payment> Household(int months, Func<int, decimal>? shopping = null) =>
    [
        .. Enumerable.Range(0, months).SelectMany(i =>
        {
            var month = new DateOnly(2026, 12, 1).AddMonths(-i);
            return new[] { Paid("Beispiel GmbH", 2_600m, month.AddDays(1)), Paid("Hausverwaltung", -850m, month.AddDays(2)), Paid("REWE", -(shopping?.Invoke(i) ?? 200m), month.AddDays(i % 2 == 0 ? 7 : 19)) };
        }),
    ];

    private static SpendingView View(IReadOnlyList<Payment> payments, DateOnly? until = null, DateOnly? bank = null, params string[] dismissed) =>
        Spending.Build(payments, CategoryRules.Empty, until ?? Today, bank ?? payments.Min(p => p.Day), 0, Today)! with { Dismissed = dismissed };

    private static BudgetView Budget(SpendingView view, FinancePlan? plan = null, Holdings? money = null) => Budgets.Build(view, plan ?? FinancePlan.Empty, money ?? NoMoney, Today)!;

    private static SavingsGoal Goal(string name, decimal target, DateOnly? by = null, decimal saved = 0m, Guid? account = null) => new(Guid.NewGuid(), name, target, by, saved, Today, account);

    [Fact]
    public void Frei_ist_was_nach_festen_Kosten_und_Alltag_bleibt()
    {
        var b = Budget(View(Household(8)));
        (b.Months, b.From, b.To).Should().Be((6, new DateOnly(2026, 6, 1), new DateOnly(2026, 11, 1)));
        (b.Income, b.IncomeStated, b.Fixed, b.Everyday, b.Rare, b.Free).Should().Be((2_600m, false, 850m, 200m, 0m, 1_550m));
        b.Costs.Should().Be(1_050m);
    }

    [Fact]
    public void Eine_grosse_Ausgabe_zaehlt_als_Seltenes_statt_den_Alltag_zu_verzerren()
    {
        var b = Budget(View(Household(8, i => i == 3 ? 800m : 200m)));
        (b.Everyday, b.Rare, b.Free).Should().Be((200m, 100m, 1_450m));
    }

    [Fact]
    public void Ohne_Bankkonto_gibt_es_nichts_zu_rechnen() =>
        Budgets.Build(View(Household(8)) with { BankSince = null }, new(3_000m, 3, []), NoMoney, Today).Should().BeNull();

    [Fact]
    public void Unter_drei_vollen_Monaten_bleibt_freies_Geld_offen_auch_mit_eigener_Angabe()
    {
        var b = Budget(View(Household(4)), new(3_000m, 3, []), new(5_000m, new Dictionary<Guid, AccountMoney>()));
        (b.Months, b.Income, b.IncomeStated).Should().Be((2, 3_000m, true));
        (b.Fixed, b.Everyday, b.Free, b.Costs).Should().Be((null, null, null, null));
        (b.Reserve!.Available, b.Reserve.Months, b.Reserve.Target).Should().Be((5_000m, null, null));
        // Eins kommt mit dem Jahreswechsel dazu: Dann sind es drei.
        b.ReadyFrom.Should().Be(new DateOnly(2027, 1, 1));
    }

    [Fact]
    public void Monate_vor_der_Bank_zaehlen_nicht()
    {
        var b = Budget(View(Household(8), bank: new(2026, 8, 3)));
        (b.Months, b.From).Should().Be((4, new DateOnly(2026, 8, 1)));
    }

    [Fact]
    public void Eigene_Angabe_geht_vor_und_die_gemessene_steht_daneben()
    {
        var b = Budget(View(Household(8)), new(2_800m, 3, []));
        (b.Income, b.IncomeStated, b.MeasuredIncome, b.Free).Should().Be((2_800m, true, 2_600m, 1_750m));
    }

    [Fact]
    public void Ohne_Einnahmen_auf_den_Konten_wird_kein_freies_Geld_genannt()
    {
        var b = Budget(View([.. Household(8).Where(p => p.Amount < 0)]));
        (b.Income, b.MeasuredIncome, b.Free, b.Costs).Should().Be((null, null, null, 1_050m));
    }

    [Fact]
    public void Jaehrliches_verteilt_sich_aufs_Jahr_und_Beendetes_zaehlt_nicht_mehr()
    {
        List<Payment> list = [.. Household(16), Paid("Kfz-Versicherung", -480m, new(2025, 11, 3)), Paid("Kfz-Versicherung", -480m, new(2026, 11, 3)),
            .. Enumerable.Range(0, 6).Select(i => Paid("Fitness", -30m, new DateOnly(2026, 3, 5).AddMonths(i)))];
        var b = Budget(View(list));
        (b.Fixed, b.Everyday, b.Rare).Should().Be((890m, 200m, 0m));
    }

    [Fact]
    public void Was_ausgeblendet_ist_gehoert_zum_Alltag()
    {
        var view = View(Household(8));
        var rent = view.Regular.Single(r => r.Amount == -850m);
        var b = Budget(view with { Dismissed = [$"regular:{rent.Id}"] });
        (b.Fixed, b.Everyday).Should().Be((0m, 1_050m));
    }

    [Fact]
    public void Regelmaessig_Angelegtes_ist_Teil_des_freien_Geldes()
    {
        var own = Household(8).Concat(Enumerable.Range(0, 7).Select(i => Paid("Scalable Capital", -300m, new DateOnly(2026, 6, 20).AddMonths(i)))).ToList();
        var b = Budget(View(own));
        (b.Free, b.Saving).Should().Be((1_550m, 300m));
    }

    [Fact]
    public void Reserve_in_Monaten_ohne_das_Geld_fuer_Ziele()
    {
        var money = new Holdings(5_200m, new Dictionary<Guid, AccountMoney> { [Savings] = new(2_000m, 2_000m) });
        var b = Budget(View(Household(8)), new(null, 4, [Goal("Urlaub", 1_500m, saved: 1_100m), Goal("Auto", 8_000m, account: Savings)]), money);
        var r = b.Reserve!;
        (r.Cash, r.ForGoals, r.Available, r.TargetMonths, r.Target, r.Missing).Should().Be((5_200m, 3_100m, 2_100m, 4, 4_200m, 2_100m));
        r.Months.Should().Be(2m);
    }

    [Fact]
    public void Ohne_bekanntes_Guthaben_keine_Reserve() => Budget(View(Household(8))).Reserve.Should().BeNull();

    [Fact]
    public void Ziel_mit_Termin_nennt_den_Betrag_je_Monat_und_ob_er_passt()
    {
        var b = Budget(View(Household(8)), new(null, 3, [Goal("Auto", 12_000m, new(2027, 6, 1)), Goal("Urlaub", 1_600m, new(2027, 4, 1), 1_000m)]));
        // Frei sind 1.550 €: Der frühere Termin geht vor, danach reicht es nicht mehr.
        b.Goals.Select(g => (g.Goal.Name, g.PerMonth, g.Fits)).Should().Equal(("Urlaub", 150m, true), ("Auto", 2_000m, false));
    }

    [Fact]
    public void Ziel_ohne_Termin_nennt_den_frueheren_Monat_in_dem_es_reicht()
    {
        var b = Budget(View(Household(8)), new(null, 3, [Goal("Rad", 3_100m), Goal("Kamera", 1_000m), Goal("Kurs", 550m, new(2027, 1, 31))]));
        // Im ersten Monat gehen 550 € an den Kurs, danach ist alles für Rad und Kamera da.
        b.Goals.Select(g => (g.Goal.Name, g.Reached)).Should().Equal(("Kurs", null), ("Rad", new DateOnly(2027, 3, 1)), ("Kamera", new DateOnly(2027, 3, 1)));
    }

    [Fact]
    public void Erreichtes_Unbekanntes_und_Verstrichenes()
    {
        var b = Budget(View(Household(8)), new(null, 3, [Goal("Fertig", 500m, saved: 600m), Goal("Konto weg", 900m, account: Savings), Goal("Zu spät", 700m, new(2026, 10, 1), 100m)]));
        var by = b.Goals.ToDictionary(g => g.Goal.Name);
        (by["Fertig"].Done, by["Fertig"].Missing, by["Fertig"].Reached).Should().Be((true, 0m, null));
        (by["Konto weg"].Saved, by["Konto weg"].Missing, by["Konto weg"].Done).Should().Be((null, null, false));
        (by["Zu spät"].Overdue, by["Zu spät"].PerMonth, by["Zu spät"].Fits).Should().Be((true, null, null));
    }

    [Fact]
    public void Ist_nichts_frei_bleibt_offen_wann_ein_Ziel_erreicht_ist()
    {
        var b = Budget(View(Household(8)), new(900m, 3, [Goal("Rad", 600m), Goal("Kurs", 600m, new(2027, 3, 1))]));
        b.Free.Should().Be(-150m);
        b.Goals.Select(g => (g.Goal.Name, g.PerMonth, g.Fits, g.Reached)).Should().Equal(("Kurs", 200m, false, null), ("Rad", null, null, null));
    }
}
