using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Social;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.News;

/// <summary>Veränderung seit der Meldung in Prozent.</summary>
public sealed record NewsMove(string Symbol, double Percent);

/// <summary>Spätere Meldung eines anderen Kanals zum selben Vorgang.</summary>
public sealed record NewsFollowUp(string Title, string Name, string Url, DateTimeOffset AtUtc);

/// <param name="Also">Weitere Kanäle mit derselben Meldung.</param>
/// <param name="More">Was andere Kanäle danach zum selben Vorgang meldeten, älteste zuerst.</param>
/// <param name="Move">Kurs des ersten genannten Coins, sonst Bitcoin; <c>null</c> ohne Kurse.</param>
/// <param name="Text">Voller Beitrag, wie er im Kanal steht.</param>
public sealed record NewsItem(
    string Title, string Text, string Name, string Handle, SocialPlatform Platform, string Url, DateTimeOffset AtUtc, IReadOnlyList<string> Also, bool IsNews, NewsTopic Topic, NewsTone Tone, IReadOnlyList<string> Coins, NewsMove? Move)
{
    public IReadOnlyList<NewsFollowUp> More { get; init; } = [];
}

/// <summary>Meldungen der letzten 48 Stunden nach üblicher Lesart, ohne Meinungen und Werbung.</summary>
public sealed record NewsBalance(int Good, int Bad, int Open);

/// <summary>Bilanz der Einordnung: An so vielen Tagen überwog eine Richtung, und so oft bewegte sich Bitcoin am Tag danach dorthin.</summary>
/// <param name="Needed">Ab so vielen Tagen darf die Nachrichtenlage in die Prognose eingehen.</param>
public sealed record NewsRecord(DateOnly? Since, int Days, int Cases, int Hits, int Needed);

public static class NewsBuilder
{
    public const int BalanceHours = 48;

    /// <summary>Beiträge werden nach 30 Tagen gelöscht; der angebrochene letzte Tag soll seine Zahl nicht mehr ändern.</summary>
    private const int CountedDays = 28;

    /// <summary>In dieser Zeit gilt eine ähnliche Meldung als dieselbe oder als Teil desselben Vorgangs.</summary>
    private static readonly TimeSpan SameWithin = TimeSpan.FromHours(12);

    /// <param name="posts">Neueste zuerst.</param>
    /// <returns>Neueste zuerst; melden mehrere Kanäle dasselbe, steht nur die früheste Nachricht da.</returns>
    public static IReadOnlyList<NewsItem> Items(IReadOnlyList<PostView> posts, IReadOnlyDictionary<string, IReadOnlyList<Candle>> prices, DateTimeOffset now)
    {
        var items = new List<NewsItem>();
        foreach (var (post, reading) in posts.OrderBy(p => p.AtUtc).Select(p => (p, NewsReader.Read(p.Text, p.Newsroom))))
        {
            // Nennt die spätere einen Coin, der vorher fehlte, sagt sie etwas Neues.
            var known = items.FindLastIndex(i => post.AtUtc - i.AtUtc <= SameWithin && (i.Handle == post.Handle ? NewsReader.Repeats(i.Title, reading.Title) : NewsReader.Same(i.Title, reading.Title) && !reading.Coins.Except(i.Coins).Any()));
            if (known >= 0 && (items[known].IsNews || !reading.IsNews))
            {
                if (items[known].Handle != post.Handle && !items[known].Also.Contains(post.Name)) items[known] = items[known] with { Also = [.. items[known].Also, post.Name] };
                continue;
            }

            items.Add(new(reading.Title, post.Text, post.Name, post.Handle, post.Platform, post.Url, post.AtUtc, [], reading.IsNews, reading.Topic, reading.Tone, reading.Coins, Move(reading.Coins, post.AtUtc, prices, now)));
        }

        items.Reverse();
        return items;
    }

    /// <summary>Für die Anzeige: Berichten mehrere Kanäle über denselben Vorgang, steht nur die schnellste Meldung da, spätere hängen daran. Gezählt wird weiter jede einzeln.</summary>
    /// <param name="items">Neueste zuerst, aus <see cref="Items"/>.</param>
    public static IReadOnlyList<NewsItem> Stories(IReadOnlyList<NewsItem> items)
    {
        var stories = new List<NewsItem>();
        foreach (var item in items.Reverse())
        {
            var known = item.IsNews ? stories.FindLastIndex(s => s.IsNews && s.Handle != item.Handle && item.AtUtc - s.AtUtc <= SameWithin && NewsReader.SameStory(s.Title, item.Title)) : -1;
            if (known < 0) stories.Add(item);
            else stories[known] = stories[known] with { More = [.. stories[known].More, new(item.Title, item.Name, item.Url, item.AtUtc)], Coins = [.. stories[known].Coins.Union(item.Coins)] };
        }

        stories.Reverse();
        return stories;
    }

    public static NewsBalance Balance(IReadOnlyList<NewsItem> items, DateTimeOffset now)
    {
        var recent = items.Where(i => i is { IsNews: true, Topic: not NewsTopic.Other } && now - i.AtUtc <= TimeSpan.FromHours(BalanceHours)).ToArray();
        int Count(NewsTone tone) => recent.Count(i => i.Tone == tone);
        return new(Count(NewsTone.Good), Count(NewsTone.Bad), Count(NewsTone.Open));
    }

    /// <summary>Je abgeschlossenem Tag, wie stark gute oder schlechte Meldungen überwogen: −1 bis 1, bei wenigen Meldungen gedämpft. Gespeichert werden nur diese Zahlen, keine Texte.</summary>
    public static IReadOnlyList<SeriesPoint> Days(IReadOnlyList<NewsItem> items, DateOnly today) =>
    [
        .. items.Where(i => i is { IsNews: true, Topic: not NewsTopic.Other }).GroupBy(i => DateOnly.FromDateTime(i.AtUtc.UtcDateTime)).Where(g => g.Key < today && g.Key > today.AddDays(-CountedDays)).OrderBy(g => g.Key)
            .Select(g => (g.Key, Good: g.Count(i => i.Tone == NewsTone.Good), Bad: g.Count(i => i.Tone == NewsTone.Bad))).Select(d => new SeriesPoint(d.Key, Math.Round((d.Good - d.Bad) / (decimal)(d.Good + d.Bad + 2), 4))),
    ];

    /// <param name="closes">Tageskurse von Bitcoin; der letzte Tag läuft noch und zählt nicht.</param>
    public static NewsRecord Record(IReadOnlyList<SeriesPoint> days, DateOnly start, IReadOnlyList<double> closes)
    {
        var (cases, hits) = (0, 0);
        foreach (var d in days.Where(d => d.Value != 0))
        {
            var i = d.Day.DayNumber - start.DayNumber;
            if (i < 0 || i + 2 >= closes.Count) continue;
            cases++;
            if (closes[i + 1] > closes[i] == d.Value > 0) hits++;
        }

        return new(days.Count > 0 ? days[0].Day : null, days.Count, cases, hits, OutlookDrivers.NewsDays);
    }

    private static NewsMove? Move(IReadOnlyList<string> coins, DateTimeOffset at, IReadOnlyDictionary<string, IReadOnlyList<Candle>> prices, DateTimeOffset now)
    {
        var symbol = coins.Count > 0 ? coins[0] : "BTC";
        if (!prices.TryGetValue(symbol, out var candles) || candles.Count == 0 || candles[0].At > at || now - candles[^1].At > TimeSpan.FromHours(3)) return null;
        var c = candles.Last(x => x.At <= at);
        // Innerhalb der Stunde wird zwischen Anfang und Ende der Kerze verbunden; die letzte läuft noch.
        var length = c.At == candles[^1].At ? now - c.At : TimeSpan.FromHours(1);
        var then = c.Open + (c.Close - c.Open) * Math.Clamp((at - c.At) / length, 0, 1);
        return new(symbol, (candles[^1].Close / then - 1) * 100);
    }
}
