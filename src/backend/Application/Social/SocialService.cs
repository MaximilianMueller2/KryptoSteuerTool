using System.Text.RegularExpressions;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Social;

/// <summary>Es läuft immer nur ein Abruf, denn doppelt gelesene Beiträge kosten doppelt.</summary>
public sealed class SocialGate
{
    internal SemaphoreSlim Lock { get; } = new(1, 1);
}

/// <summary>Beiträge ausgewählter Konten auf X, über die offizielle Schnittstelle mit dem eigenen Schlüssel des Nutzers. Reine Anzeige und Futter für die KI.</summary>
public sealed partial class SocialService(ISocialStore store, IServiceKeyStore keys, ISocialSource source, ISecretProtector protector, SocialGate gate, TimeProvider clock, ILogger<SocialService> logger)
{
    /// <summary>Vorschläge beim Einrichten.</summary>
    public static readonly IReadOnlyList<string> Suggested = ["WatcherGuru", "KryptoWolfGER"];
    public static readonly IReadOnlyList<int> DailyChoices = [20, 50, 100, 200];

    /// <summary>Preis je gelesenem Beitrag in USD laut mehreren Übersichten, Stand Dezember 2026; verbindlich ist die Abrechnung von X.</summary>
    public const decimal PostUsd = 0.005m;

    internal const string KeyName = "x";

    private const int DefaultDaily = 50;
    private const int MaxAccounts = 10;
    /// <summary>Weniger Beiträge je Abfrage nimmt X nicht an.</summary>
    private const int MinPerRequest = 5;
    private const int Shown = 60;
    private const int ForAi = 40;
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Kept = TimeSpan.FromDays(30);

    private DateTimeOffset Now => clock.GetUtcNow();
    private DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);

    [GeneratedRegex("^[A-Za-z0-9_]{1,15}$")]
    private static partial Regex HandlePattern { get; }

    /// <summary>Name aus „@name“, „name“ oder der Adresse des Profils; <c>null</c>, wenn es keiner ist.</summary>
    public static string? Normalize(string? input)
    {
        var text = (input ?? "").Trim();
        if (Uri.TryCreate(text, UriKind.Absolute, out var url) && url.Host is "x.com" or "www.x.com" or "twitter.com" or "www.twitter.com") text = new Uri(text).AbsolutePath.Trim('/').Split('/')[0];
        text = text.TrimStart('@');
        return HandlePattern.IsMatch(text) ? text : null;
    }

    public async Task<SocialView> GetAsync(CancellationToken cancellationToken, string? error = null)
    {
        var accounts = await store.AccountsAsync(cancellationToken);
        var month = await store.ReadSinceAsync(Today.AddDays(-29), cancellationToken);
        return new((await keys.NamesAsync(cancellationToken)).Contains(KeyName), [.. accounts.Select(a => new SocialAccountView(a.Handle, a.Name, a.CheckedAtUtc, a.Error))],
            Views(await store.PostsAsync(Now - Kept, Shown, cancellationToken), accounts), await DailyAsync(cancellationToken), await store.ReadSinceAsync(Today, cancellationToken), month, month * PostUsd, PostUsd, error);
    }

    /// <summary>Beiträge der letzten drei Tage für die KI.</summary>
    public async Task<IReadOnlyList<PostView>> ForAiAsync(CancellationToken cancellationToken) =>
        Views(await store.PostsAsync(Now.AddDays(-3), ForAi, cancellationToken), await store.AccountsAsync(cancellationToken));

    /// <summary>Prüft den Schlüssel, indem es die Konten nachschlägt, und speichert ihn verschlüsselt.</summary>
    public async Task SaveKeyAsync(string token, CancellationToken cancellationToken)
    {
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            var accounts = await store.AccountsAsync(cancellationToken);
            if (accounts.Count == 0)
            {
                accounts = [.. Suggested.Select(h => new SocialAccount { Handle = h, AddedAtUtc = Now })];
                await ResolveAsync(token, accounts, all: true, cancellationToken);
                foreach (var a in accounts) store.Add(a);
            }
            else await ResolveAsync(token, accounts, all: true, cancellationToken);

            await store.SaveAsync([], Today, cancellationToken);
            await keys.SaveAsync(KeyName, protector.Protect(token), Now, cancellationToken);
        }
        finally
        {
            gate.Lock.Release();
        }
    }

    public Task DeleteKeyAsync(CancellationToken cancellationToken) => keys.SaveAsync(KeyName, null, Now, cancellationToken);

    /// <returns>Meldung, wenn das Konto nicht hinzukommt; sonst <c>null</c>.</returns>
    public async Task<string?> AddAsync(string? input, CancellationToken cancellationToken)
    {
        if (Normalize(input) is not { } handle) return "Ein Name auf X besteht aus höchstens 15 Buchstaben, Ziffern und Unterstrichen.";
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            var accounts = await store.AccountsAsync(cancellationToken);
            if (accounts.Any(a => a.Handle.Equals(handle, StringComparison.OrdinalIgnoreCase))) return $"@{handle} steht schon in der Liste.";
            if (accounts.Count >= MaxAccounts) return $"Mehr als {MaxAccounts} Konten ruft die App nicht ab. Entferne zuerst eines.";
            var account = new SocialAccount { Handle = handle, AddedAtUtc = Now };
            if (await TokenAsync(cancellationToken) is { } token)
            {
                await ResolveAsync(token, [account], all: true, cancellationToken);
                if (account.UserId is null) return $"@{handle} gibt es auf X nicht oder nicht öffentlich.";
            }

            store.Add(account);
            await store.SaveAsync([], Today, cancellationToken);
            return null;
        }
        finally
        {
            gate.Lock.Release();
        }
    }

    public async Task<bool> RemoveAsync(string handle, CancellationToken cancellationToken)
    {
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            if ((await store.AccountsAsync(cancellationToken)).SingleOrDefault(a => a.Handle.Equals(handle, StringComparison.OrdinalIgnoreCase)) is not { } account) return false;
            store.Remove(account);
            await store.SaveAsync([], Today, cancellationToken);
            return true;
        }
        finally
        {
            gate.Lock.Release();
        }
    }

    public Task SetDailyPostsAsync(int posts, CancellationToken cancellationToken) => store.SetDailyPostsAsync(posts, cancellationToken);

    /// <summary>Holt neue Beiträge, je Konto höchstens alle 30 Minuten und nie mehr als die Tagesgrenze.</summary>
    public async Task<SocialView> RefreshAsync(CancellationToken cancellationToken)
    {
        string? error = null;
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            await store.DeleteOlderAsync(Now - Kept, cancellationToken);
            if (await TokenAsync(cancellationToken) is { } token) await FetchAsync(token, cancellationToken);
        }
        catch (SocialException ex)
        {
            logger.LogWarning("Beiträge von X nicht abrufbar: {Grund}", ex.Message);
            error = ex.Message;
        }
        finally
        {
            gate.Lock.Release();
        }

        return await GetAsync(cancellationToken, error);
    }

    private async Task FetchAsync(string token, CancellationToken cancellationToken)
    {
        var due = (await store.AccountsAsync(cancellationToken)).Where(a => a.CheckedAtUtc is not { } at || Now - at >= Pause).OrderBy(a => a.CheckedAtUtc).ToList();
        if (due.Count == 0) return;
        await ResolveAsync(token, due, all: false, cancellationToken);
        var left = await DailyAsync(cancellationToken) - await store.ReadSinceAsync(Today, cancellationToken);
        for (var i = 0; i < due.Count; i++)
        {
            var account = due[i];
            if (account.UserId is null)
            {
                account.CheckedAtUtc = Now;
                await store.SaveAsync([], Today, cancellationToken);
                continue;
            }

            if (left < MinPerRequest) break;
            var max = Math.Clamp(left / (due.Count - i), MinPerRequest, 50);
            var items = await source.PostsAsync(token, account.UserId, account.LastPostId, Now.AddDays(-3), max, cancellationToken);
            left -= items.Count;
            account.CheckedAtUtc = Now;
            if (items.Count > 0) account.LastPostId = items[0].Id;
            await store.SaveAsync([.. items.Select(p => new SocialPost { Id = p.Id, AccountId = account.Id, AtUtc = p.AtUtc, Text = p.Text })], Today, cancellationToken);
        }
    }

    private async Task ResolveAsync(string token, IReadOnlyList<SocialAccount> accounts, bool all, CancellationToken cancellationToken)
    {
        var open = accounts.Where(a => all || a.UserId is null).ToList();
        if (open.Count == 0) return;
        var users = await source.UsersAsync(token, [.. open.Select(a => a.Handle)], cancellationToken);
        foreach (var a in open)
        {
            var user = users.FirstOrDefault(u => u.Handle.Equals(a.Handle, StringComparison.OrdinalIgnoreCase));
            (a.UserId, a.Name, a.Handle) = (user?.Id, user?.Name, user?.Handle ?? a.Handle);
            a.Error = user is null ? "Gibt es auf X nicht oder nicht öffentlich." : null;
        }
    }

    private async Task<int> DailyAsync(CancellationToken cancellationToken) => await store.DailyPostsAsync(cancellationToken) ?? DefaultDaily;

    private async Task<string?> TokenAsync(CancellationToken cancellationToken)
    {
        if (await keys.EncryptedAsync(KeyName, cancellationToken) is not { } encrypted) return null;
        try
        {
            return protector.Unprotect(encrypted);
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            throw new SocialException("Der gespeicherte Schlüssel für X lässt sich nicht mehr entschlüsseln. Bitte trage ihn neu ein.", ex);
        }
    }

    private static IReadOnlyList<PostView> Views(IReadOnlyList<SocialPost> posts, IReadOnlyList<SocialAccount> accounts)
    {
        var byId = accounts.ToDictionary(a => a.Id);
        return [.. posts.Select(p => (Post: p, Account: byId[p.AccountId])).Select(x => new PostView(x.Account.Handle, x.Account.Name ?? x.Account.Handle, x.Post.AtUtc, x.Post.Text, $"https://x.com/{x.Account.Handle}/status/{x.Post.Id}"))];
    }
}
