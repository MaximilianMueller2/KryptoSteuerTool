using KryptoSteuer.Application.Imports;

namespace KryptoSteuer.Importers.Tests;

public class PayloadTimeTests
{
    [Theory]
    [InlineData("{\"id\":\"1767225600000\",\"cTime\":\"1767225600000\"}")]
    [InlineData("{\"entries\":[{\"refid\":\"x\",\"time\":1767225600.0}]}")]
    [InlineData("{\"entries\":[{\"created_at\":\"2026-01-01T00:00:00Z\"}]}")]
    public void Findet_den_Zeitpunkt_in_den_Formen_der_Boersen(string payload) =>
        PayloadTime.Find(payload).Should().Be(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("{\"id\":\"1767225600000\"}")]
    [InlineData("{\"time\":\"5\"}")]
    [InlineData("kein JSON")]
    public void Raet_keinen_Zeitpunkt(string payload) => PayloadTime.Find(payload).Should().BeNull();
}
