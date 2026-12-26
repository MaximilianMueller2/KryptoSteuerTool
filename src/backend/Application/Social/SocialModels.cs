using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Social;

public sealed record PostView(string Handle, string Name, DateTimeOffset AtUtc, string Text, string Url);
public sealed record SocialAccountView(string Handle, string? Name, DateTimeOffset? CheckedAtUtc, string? Error);

/// <param name="DailyPosts">Höchstzahl gelesener Beiträge je Tag.</param>
/// <param name="CostUsd">Geschätzte Kosten der letzten 30 Tage.</param>
/// <param name="PostUsd">Angenommener Preis je Beitrag.</param>
public sealed record SocialView(
    bool HasKey, IReadOnlyList<SocialAccountView> Accounts, IReadOnlyList<PostView> Posts, int DailyPosts, int ReadToday, int ReadMonth, decimal CostUsd, decimal PostUsd, string? Error);

public sealed record SocialUser(string Id, string Handle, string Name);
public sealed record SocialItem(string Id, DateTimeOffset AtUtc, string Text);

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

public interface ISocialStore
{
    /// <summary>Verfolgte Konten; Änderungen daran speichert <see cref="SaveAsync"/>.</summary>
    Task<List<SocialAccount>> AccountsAsync(CancellationToken cancellationToken);
    void Add(SocialAccount account);
    /// <summary>Entfernt das Konto samt seinen Beiträgen.</summary>
    void Remove(SocialAccount account);
    Task<IReadOnlyList<SocialPost>> PostsAsync(DateTimeOffset from, int max, CancellationToken cancellationToken);
    /// <summary>Speichert Beiträge, die es noch nicht gibt, zählt alle gelesenen und schreibt Änderungen an Konten.</summary>
    Task SaveAsync(IReadOnlyList<SocialPost> read, DateOnly day, CancellationToken cancellationToken);
    Task DeleteOlderAsync(DateTimeOffset before, CancellationToken cancellationToken);
    Task<int> ReadSinceAsync(DateOnly from, CancellationToken cancellationToken);
    Task<int?> DailyPostsAsync(CancellationToken cancellationToken);
    Task SetDailyPostsAsync(int posts, CancellationToken cancellationToken);
}
