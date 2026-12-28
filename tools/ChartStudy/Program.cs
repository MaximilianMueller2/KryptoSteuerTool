// Rückrechnung der Chartmuster neu erzeugen, aus dem Repo-Root:
//   dotnet run -c Release --project tools/ChartStudy
// Lädt rund 350.000 Kerzen von Binance und schreibt src/backend/Application/Charting/study.json.
//
// Dasselbe für Aktienmärkte, Rohstoffe und Aktien (Kerzen von OKX, study-*.json):
//   dotnet run -c Release --project tools/ChartStudy -- maerkte kuerzel.txt
//
// Kursspannen einzelner Aktien messen (StockOutlook.Records), aus den Tageskursen, die der Aktien-Check schon gespeichert hat:
//   psql … -Atc "select \"Json\" from \"EquityDocuments\" where \"Key\" like 'okx:%'" > kurse.jsonl
//   dotnet run -c Release --project tools/ChartStudy -- aktien kurse.jsonl
using System.Text.Json;
using KryptoSteuer.Api.Charting;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Equities;

if (args is ["aktien", var file])
{
    var stocks = File.ReadLines(file).Select(l => StockCloses.Unsplit(JsonSerializer.Deserialize<SeriesPoint[]>(l) ?? []).Closes).Where(c => c.Count >= 75).ToArray();
    Console.WriteLine($"{stocks.Length} Aktien");
    foreach (var (r, cases) in StockOutlook.Measure(stocks, [7, 14, 21, 30, 45, 60, 90]))
        Console.WriteLine($"{r.Days,3} Tage: {r.Outer:0} % im weiten, {r.Inner:0} % im engen Bereich, {r.Periods} getrennte Zeiträume, {cases} Fälle");
    return;
}

// Aktienmärkte, Rohstoffe und einzelne Aktien, jeweils mit eigener Datei. Die Kürzel der Aktien kommen aus einer Datei (eine Zeile je Kürzel); gerechnet wird nur mit solchen, die OKX als Aktie führt.
if (args is ["maerkte", var tickers])
{
    using var okx = new HttpClient { BaseAddress = new("https://www.okx.com"), Timeout = TimeSpan.FromSeconds(30) };
    var contracts = new OkxCandles(okx, TimeProvider.System);
    var values = AssetCatalog.All.Select(a => (Value: ChartValue.Of(a), a.Name)).Where(x => x.Value is not null).Select(x => (Value: x.Value!, x.Name)).Concat(File.ReadLines(tickers).Where(t => t.Length > 0).Select(t => (Value: new ChartValue(ChartKind.Equities, t, t), Name: t))).ToArray();
    var parts = new List<(ChartKind Kind, string Name, Timeframe Frame, IReadOnlyList<Candle> Candles)>[values.Length];
    var today = DateTimeOffset.UtcNow;
    // Die Quelle hält den erlaubten Abstand selbst ein. Die App fragt nur, was gerade offen ist.
    await Parallel.ForAsync(0, values.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, async (i, cancel) =>
    {
        var (value, name) = values[i];
        parts[i] = [];
        foreach (var hourly in new[] { true, false })
        {
            var raw = await contracts.GetAsync(value.Contract, hourly, DateTimeOffset.UnixEpoch, cancel);
            if (value.Class == AssetClass.Stocks) raw = StockCloses.Unsplit(raw);
            foreach (var frame in Timeframe.All.Where(t => AssetFrames.IsHourly(t) == hourly))
            {
                var candles = AssetFrames.Build(value.Class, frame, raw).Where(c => c.At + frame.Length <= today).ToArray();
                Console.WriteLine($"{name,-22}{frame.Id,3} {candles.Length,6} Kerzen{(candles.Length < ChartAnalysis.MinCandles ? " (zu wenige)" : "")}");
                if (candles.Length >= ChartAnalysis.MinCandles) parts[i].Add((value.Kind, name, frame, candles));
            }
        }
    });

    var found = parts.SelectMany(p => p);
    foreach (var group in found.GroupBy(f => f.Kind)) Save(group.Key, ChartStudy.Run([.. group.Select(g => (g.Name, g.Frame, g.Candles))]));
    return;
}

using var http = new HttpClient { BaseAddress = new("https://data-api.binance.vision"), Timeout = TimeSpan.FromSeconds(30) };
var source = new BinanceCandles(http, TimeProvider.System);
var now = DateTimeOffset.UtcNow;
var jobs = ChartService.Coins.Take(10).SelectMany(c => Timeframe.All.Select(t => (Coin: c.Symbol, Timeframe: t))).ToArray();
var data = new (string, Timeframe, IReadOnlyList<Candle>)[jobs.Length];
await Parallel.ForAsync(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, async (i, cancel) =>
{
    var (coin, frame) = jobs[i];
    var candles = await source.GetAsync(coin, frame, now - frame.Length * frame.Study, cancel);
    data[i] = (coin, frame, [.. candles.Where(c => c.At + frame.Length <= now)]);
});

Save(ChartKind.Coins, ChartStudy.Run(data));

static void Save(ChartKind kind, ChartStudy study)
{
    Console.WriteLine($"== {kind}: {study.Coins.Count} Werte");
    File.WriteAllText($"src/backend/Application/Charting/{ChartStudy.FileOf(kind)}", JsonSerializer.Serialize(study, ChartStudy.Format));
    foreach (var zone in study.Zones)
        Console.WriteLine($"{zone.Timeframe} {(zone.IsTop ? "Top  " : "Boden")} {zone.Zones,5} Zonen, gehalten {zone.Held:P0}, sonst {zone.UsualHeld:P0}; {zone.Caught} von {zone.Turns} großen Wendepunkten in einer Zone");
    foreach (var r in study.Rows.Where(r => r.Cases >= 30))
        Console.WriteLine($"{r.Timeframe} {r.Id,-24}{(r.Up ? "↑" : "↓")} {r.Cases,5} Fälle, Ziel {(double)r.Right / r.Cases,4:P0}, sonst {r.Usual,4:P0}, z {r.Score,5:0.0}, Ø {r.Average,6:0.00} R, nach Rücklauf {r.Retest,6:0.00} R ({r.RetestCases}), {r.Verdict}");
}
