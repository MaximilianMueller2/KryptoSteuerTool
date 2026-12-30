using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Social;

/// <param name="Newsroom">Redaktion oder Behörde: Jeder Beitrag ist eine Meldung, auch ohne „JUST IN“ davor.</param>
public sealed record PostView(string Handle, string Name, DateTimeOffset AtUtc, string Text, string Url, SocialPlatform Platform = SocialPlatform.X, bool Newsroom = false);

/// <param name="Verified">Von Telegram bestätigt; <c>null</c>, wenn unbekannt oder nicht Telegram.</param>
public sealed record SocialAccountView(SocialPlatform Platform, string Handle, string? Name, DateTimeOffset? CheckedAtUtc, string? Error, bool? Verified);

/// <param name="On">Wird gelesen.</param>
public sealed record FeedView(string Handle, string Name, string About, string Site, bool On, string? Error);

/// <param name="HasKey">Schlüssel für X gespeichert; Telegram braucht keinen.</param>
/// <param name="DailyPosts">Höchstzahl gelesener Beiträge von X je Tag.</param>
/// <param name="CostUsd">Geschätzte Kosten der letzten 30 Tage.</param>
/// <param name="PostUsd">Angenommener Preis je Beitrag.</param>
public sealed record SocialView(
    bool HasKey, IReadOnlyList<SocialAccountView> Accounts, IReadOnlyList<FeedView> Feeds, IReadOnlyList<PostView> Posts, int DailyPosts, int ReadToday, int ReadMonth, decimal CostUsd, decimal PostUsd, string? Error);

public sealed record SocialUser(string Id, string Handle, string Name);
public sealed record SocialItem(string Id, DateTimeOffset AtUtc, string Text, string? Url = null);

/// <param name="Handle">Name in der Schreibweise von Telegram.</param>
/// <param name="Items">Beiträge mit Text, neueste zuerst; Kennung mit Kanal: <c>WatcherGuru/16976</c>.</param>
/// <param name="Verified">Telegram hat den Betreiber bestätigt.</param>
public sealed record ChannelPage(string Handle, string Name, IReadOnlyList<SocialItem> Items, bool Verified = false);

/// <summary>Verständliche Meldung für die Oberfläche, nie mit Schlüssel.</summary>
public sealed class SocialException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Port: offizielle Schnittstelle von X.</summary>
public interface ISocialSource
{
    /// <summary>Gefundene Konten; unbekannte oder gesperrte Namen fehlen.</summary>
    /// <exception cref="SocialException">Schlüssel abgelehnt, Guthaben leer oder X nicht erreichbar.</exception>
    Task<IReadOnlyList<SocialUser>> UsersAsync(string token, IReadOnlyList<string> handles, CancellationToken cancellationToken);

    /// <summary>Eigene Beiträge eines Kontos ohne Antworten und Weiterleitungen, neueste zuerst.</summary>
    /// <param name="sinceId">Nur neuere als dieser Beitrag; sonst gilt <paramref name="from"/>.</param>
    /// <exception cref="SocialException">Wie oben.</exception>
    Task<IReadOnlyList<SocialItem>> PostsAsync(string token, string userId, string? sinceId, DateTimeOffset from, int max, CancellationToken cancellationToken);
}

/// <summary>Port: öffentliche Vorschau von Telegram-Kanälen, ohne Konto und ohne Kosten.</summary>
public interface IChannelSource
{
    /// <summary>Beiträge ab <paramref name="from"/>, höchstens wenige Seiten zurück; <c>null</c>, wenn es den Kanal nicht gibt oder er keine öffentliche Vorschau hat.</summary>
    /// <param name="knownId">Ab diesem Beitrag ist alles schon gelesen.</param>
    /// <exception cref="SocialException">Telegram nicht erreichbar oder Seite nicht lesbar.</exception>
    Task<ChannelPage?> ReadAsync(string handle, string? knownId, DateTimeOffset from, CancellationToken cancellationToken);
}

/// <summary>Port: amtliche Mitteilungen als RSS, ohne Konto und ohne Kosten.</summary>
public interface IFeedSource
{
    /// <summary>Mitteilungen, die gerade in der Liste der Quelle stehen, neueste zuerst.</summary>
    /// <exception cref="SocialException">Quelle nicht erreichbar oder nicht lesbar.</exception>
    Task<IReadOnlyList<SocialItem>> ReadAsync(OfficialFeed feed, CancellationToken cancellationToken);
}

public interface ISocialStore
{
    /// <summary>Verfolgte Konten; Änderungen daran speichert <see cref="SaveAsync"/>.</summary>
    Task<List<SocialAccount>> AccountsAsync(CancellationToken cancellationToken);
    void Add(SocialAccount account);
    /// <summary>Entfernt das Konto samt seinen Beiträgen.</summary>
    void Remove(SocialAccount account);
    Task<IReadOnlyList<SocialPost>> PostsAsync(DateTimeOffset from, int max, bool onlyX, CancellationToken cancellationToken);
    /// <summary>Speichert Beiträge, die es noch nicht gibt, und schreibt Änderungen an Konten.</summary>
    /// <param name="paidOn">Tag, an dem X die gelesenen Beiträge abrechnet; <c>null</c> bei Telegram.</param>
    Task SaveAsync(IReadOnlyList<SocialPost> read, DateOnly? paidOn, CancellationToken cancellationToken);
    Task DeleteOlderAsync(DateTimeOffset before, CancellationToken cancellationToken);
    Task<int> ReadSinceAsync(DateOnly from, CancellationToken cancellationToken);
    Task<int?> DailyPostsAsync(CancellationToken cancellationToken);
    Task SetDailyPostsAsync(int posts, CancellationToken cancellationToken);
}
