using FluentAssertions;

namespace KryptoSteuer.Api.IntegrationTests;

public class IdleTidyTests
{
    private const long Mb = 1024 * 1024;

    [Theory]
    [InlineData(5, 400, 200, true, "es ist ruhig und viel liegt ungenutzt herum")]
    [InlineData(500, 400, 200, false, "gerade arbeitet jemand")]
    [InlineData(5, 250, 200, false, "es brächte zu wenig")]
    [InlineData(5, 400, 395, false, "eben aufgeräumt: Der Rest wird gebraucht")]
    public void Aufgeraeumt_wird_nur_in_Ruhe_und_nur_wenn_es_sich_lohnt(long lastMinute, long held, long after, bool due, string because) => IdleTidy.IsDue(lastMinute * Mb, held * Mb, after * Mb).Should().Be(due, because);
}
