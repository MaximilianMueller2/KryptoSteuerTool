using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Market;

public class MonthlyReturnsTests
{
    private static SeriesPoint P(int year, int month, int day, decimal value) => new(new(year, month, day), value);

    [Fact]
    public void Rechnet_von_Monatsende_zu_Monatsende_auch_ueber_den_Jahreswechsel()
    {
        var months = MonthlyReturns.Calculate([P(2025, 11, 3, 50), P(2025, 11, 28, 100), P(2025, 12, 1, 70), P(2025, 12, 31, 110), P(2026, 1, 15, 99)], new(2026, 1, 20));

        months.Should().Equal(new MonthReturn(2025, 12, 0.1, false), new MonthReturn(2026, 1, -0.1, true));
    }

    [Fact]
    public void Ein_fehlender_Monat_ergibt_keine_falsche_Rendite()
    {
        MonthlyReturns.Calculate([P(2025, 1, 31, 100), P(2025, 3, 31, 200), P(2025, 4, 30, 100)], new(2026, 1, 1)).Should().Equal(new MonthReturn(2025, 4, -0.5, false));
        MonthlyReturns.Calculate([], new(2026, 1, 1)).Should().BeEmpty();
    }
}
