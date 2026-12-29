using System.Text.Json;
using FluentAssertions;
using KryptoSteuer.Application.Bitcoin;
using Xunit;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

public class SeriesPointTests
{
    [Fact]
    public void Uebersteht_das_Speichern_als_JSON()
    {
        SeriesPoint[] points = [new(new(2026, 12, 29), 87_000.120m), new(new(2026, 12, 30), -1m)];
        JsonSerializer.Deserialize<SeriesPoint[]>(JsonSerializer.Serialize(points)).Should().Equal(points);
        JsonSerializer.Deserialize<SeriesPoint[]>("""[{"day":"2026-12-29","value":1.5}]""", JsonSerializerOptions.Web).Should().Equal(new SeriesPoint(new(2026, 12, 29), 1.5m));
    }
}
