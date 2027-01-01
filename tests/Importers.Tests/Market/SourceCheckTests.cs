using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Market;

public sealed class SourceCheckTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Age = TimeSpan.FromHours(6);

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 15)]
    [InlineData(3, 60)]
    [InlineData(4, 360)]
    [InlineData(40, 360)]
    public void Nach_jedem_Fehlversuch_wird_die_Pause_laenger(int failures, int minutes) =>
        new SourceCheck(Now, null, "Nicht erreichbar", failures).NextAt(Age).Should().Be(Now.AddMinutes(minutes));

    [Fact]
    public void Nach_einer_Antwort_gilt_das_Alter_der_Quelle() => new SourceCheck(Now, Now, null, 0).NextAt(Age).Should().Be(Now + Age);

    [Theory]
    [InlineData(20, false)]
    [InlineData(29, false)]
    [InlineData(31, true)]
    public void Eine_kurze_Stoerung_ist_noch_keinen_Hinweis_wert(int hours, bool outdated) =>
        new SourceCheck(Now, Now.AddHours(-hours), "Nicht erreichbar", 2).IsOutdated(Now, Age).Should().Be(outdated);

    [Fact]
    public void Ohne_je_eine_Antwort_fehlen_Werte_sofort()
    {
        new SourceCheck(Now, null, "Nicht erreichbar", 1).IsOutdated(Now, Age).Should().BeTrue();
        new SourceCheck(Now, null, null, 0).IsOutdated(Now, Age).Should().BeFalse();
    }

    [Fact]
    public void Der_Grund_steht_in_einfachen_Worten()
    {
        SourceErrors.Of(new HttpRequestException("x", null, System.Net.HttpStatusCode.Forbidden)).Should().Be("Nicht erreichbar (Fehler 403)");
        SourceErrors.Of(new HttpRequestException("x")).Should().Be("Nicht erreichbar");
        SourceErrors.Of(new TaskCanceledException()).Should().Be("Antwortet zu langsam");
        SourceErrors.Of(new FormatException()).Should().Be("Antwort nicht lesbar");
    }
}
