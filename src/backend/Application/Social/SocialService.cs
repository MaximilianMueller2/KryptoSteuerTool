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

/// <summary>
/// Beiträge ausgewählter Konten: X über die offizielle Schnittstelle mit dem eigenen Schlüssel des Nutzers, Telegram über die öffentliche Vorschau der Kanäle, Notenbanken über ihre eigenen Listen.
/// Reine Anzeige. An die KI gehen auf Wunsch nur Beiträge von X; Telegram untersagt, Inhalte für KI zu verwenden.
/// </summary>
public sealed partial class SocialService(ISocialStore store, IServiceKeyStore keys, ISocialSource source, IChannelSource channels, IFeedSource feeds, ISecretProtector protector, SocialGate gate, TimeProvider clock, ILogger<SocialService> logger)
{
    /// <summary>Vorschläge beim Einrichten von X; Telegram-Kanäle und amtliche Quellen legt die Migration an. FinancialJuice und The Kobeissi Letter nennen diese Konten auf ihren eigenen Seiten (gelesen am 30.12.2026).</summary>
    public static readonly IReadOnlyList<string> Suggested = ["WatcherGuru", "financialjuice", "KobeissiLetter", "KryptoWolfGER"];
    public static readonly IReadOnlyList<int> DailyChoices = [20, 50, 100, 200];

    /// <summary>Preis je gelesenem Beitrag in USD laut mehreren Übersichten, Stand Dezember 2026; verbindlich ist die Abrechnung von X.</summary>
    public const decimal PostUsd = 0.005m;

    internal const string KeyName = "x";

    private const int DefaultDaily = 50;
    private const int MaxAccounts = 10;
    /// <summary>Weniger Beiträge je Abfrage nimmt X nicht an.</summary>
    private const int MinPerRequest = 5;
    private const int Shown = 60, MaxPosts = 3000;
    private const int ForAi = 40;
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(30), ChannelPause = TimeSpan.FromMinutes(5), FeedPause = TimeSpan.FromMinutes(10);

    /// <summary>Bestätigte Kanäle von Redaktionen: Dort ist jeder Beitrag eine Meldung.</summary>
    private static readonly HashSet<string> Newsrooms = new(StringComparer.OrdinalIgnoreCase) { "bloomberg" };
    private static readonly TimeSpan Kept = TimeSpan.FromDays(30);

    private DateTimeOffset Now => clock.GetUtcNow();
    /// <summary>So weit reicht der erste Abruf zurück.</summary>
    private DateTimeOffset FirstDay => Now.AddDays(-3);
    private DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);

    [GeneratedRegex("^[A-Za-z0-9_]{1,15}$")]
    private static partial Regex HandlePattern { get; }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{3,31}$")]
    private static partial Regex ChannelPattern { get; }

    /// <summary>Name aus „@name“, „name“ oder der Adresse des Profils; <c>null</c>, wenn es keiner ist.</summary>
    public static string? Normalize(SocialPlatform platform, string? input)
    {
        var telegram = platform == SocialPlatform.Telegram;
        var text = (input ?? "").Trim();
        if (telegram && text.StartsWith("t.me/", StringComparison.OrdinalIgnoreCase)) text = "https://" + text;
        if (Uri.TryCreate(text, UriKind.Absolute, out var url) && (telegram ? url.Host is "t.me" or "telegram.me" : url.Host is "x.com" or "www.x.com" or "twitter.com" or "www.twitter.com"))
        {
            var parts = url.AbsolutePath.Trim('/').Split('/');
            // „t.me/s/name“ ist die Vorschau desselben Kanals.
            text = telegram && parts is ["s", var name, ..] ? name : parts[0];
        }

        text = text.TrimStart('@');
        return (telegram ? ChannelPattern : HandlePattern).IsMatch(text) ? text : null;
    }

    public async Task<SocialView> GetAsync(CancellationToken cancellationToken, string? error = null)
    {
        var accounts = await store.AccountsAsync(cancellationToken);
        var month = await store.ReadSinceAsync(Today.AddDays(-29), cancellationToken);
        return new((await keys.NamesAsync(cancellationToken)).Contains(KeyName), [.. accounts.Where(a => a.Platform != SocialPlatform.Feed).Select(a => new SocialAccountView(a.Platform, a.Handle, a.Name, a.CheckedAtUtc, a.Error, a.Verified))],
            [.. OfficialFeeds.All.Select(f => (Feed: f, Account: accounts.FirstOrDefault(a => a.Platform == SocialPlatform.Feed && a.Handle == f.Id))).Select(x => new FeedView(x.Feed.Id, x.Feed.Name, x.Feed.About, x.Feed.Site, x.Account is not null, x.Account?.Error))],
            Views(await store.PostsAsync(Now - Kept, Shown, onlyX: false, cancellationToken), accounts), await DailyAsync(cancellationToken), await store.ReadSinceAsync(Today, cancellationToken), month, month * PostUsd, PostUsd, error);
    }

    /// <summary>Beiträge von X der letzten drei Tage für die KI.</summary>
    public async Task<IReadOnlyList<PostView>> ForAiAsync(CancellationToken cancellationToken) =>
        Views(await store.PostsAsync(Now.AddDays(-3), ForAi, onlyX: true, cancellationToken), await store.AccountsAsync(cancellationToken));

    /// <summary>Prüft den Schlüssel, indem es die Konten nachschlägt, und speichert ihn verschlüsselt.</summary>
    public async Task SaveKeyAsync(string token, CancellationToken cancellationToken)
    {
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            var accounts = await OfAsync(SocialPlatform.X, cancellationToken);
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
    public async Task<string?> AddAsync(SocialPlatform platform, string? input, CancellationToken cancellationToken)
    {
        if (platform == SocialPlatform.Feed) return await AddFeedAsync(input, cancellationToken);
        var telegram = platform == SocialPlatform.Telegram;
        if (Normalize(platform, input) is not { } handle)
            return telegram ? "Ein Kanal auf Telegram heißt zum Beispiel @WatcherGuru oder t.me/WatcherGuru." : "Ein Name auf X besteht aus höchstens 15 Buchstaben, Ziffern und Unterstrichen.";
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            var accounts = await OfAsync(platform, cancellationToken);
            if (accounts.Any(a => a.Handle.Equals(handle, StringComparison.OrdinalIgnoreCase))) return $"@{handle} steht schon in der Liste.";
            if (accounts.Count >= MaxAccounts) return $"Mehr als {MaxAccounts} {(telegram ? "Kanäle" : "Konten")} ruft die App nicht ab. Entferne zuerst {(telegram ? "einen" : "eines")}.";
            var account = new SocialAccount { Platform = platform, Handle = handle, AddedAtUtc = Now };
            if (telegram)
            {
                if (await channels.ReadAsync(handle, null, FirstDay, cancellationToken) is not { } page) return $"@{handle} ist kein öffentlicher Kanal auf Telegram oder lässt sich ohne Konto nicht lesen.";
                store.Add(account);
                await KeepAsync(account, page, cancellationToken);
                return null;
            }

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

    private async Task<string?> AddFeedAsync(string? id, CancellationToken cancellationToken)
    {
        if (OfficialFeeds.Of(id) is not { } feed) return "Diese Quelle kennt die App nicht.";
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            if ((await OfAsync(SocialPlatform.Feed, cancellationToken)).Any(a => a.Handle == feed.Id)) return null;
            store.Add(new() { Platform = SocialPlatform.Feed, Handle = feed.Id, Name = feed.Name, AddedAtUtc = Now });
            await store.SaveAsync([], null, cancellationToken);
            return null;
        }
        finally
        {
            gate.Lock.Release();
        }
    }

    public async Task<bool> RemoveAsync(SocialPlatform platform, string handle, CancellationToken cancellationToken)
    {
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            if ((await OfAsync(platform, cancellationToken)).SingleOrDefault(a => a.Handle.Equals(handle, StringComparison.OrdinalIgnoreCase)) is not { } account) return false;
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

    /// <summary>Holt neue Beiträge: Kanäle auf Telegram höchstens alle 5 Minuten, Konten auf X alle 30 Minuten und nie mehr als die Tagesgrenze. Fällt eine Plattform aus, liefert die andere trotzdem.</summary>
    public async Task<SocialView> RefreshAsync(CancellationToken cancellationToken) => await GetAsync(cancellationToken, await LoadAsync(paid: true, cancellationToken));

    /// <summary>Nur Telegram und amtliche Quellen, weil X jeden gelesenen Beitrag abrechnet.</summary>
    /// <returns>Meldung, wenn der Abruf scheiterte.</returns>
    public Task<string?> RefreshChannelsAsync(CancellationToken cancellationToken) => LoadAsync(paid: false, cancellationToken);

    /// <summary>Gespeicherte Beiträge beider Plattformen ab <paramref name="from"/>, sonst alle noch vorhandenen; neueste zuerst.</summary>
    public async Task<IReadOnlyList<PostView>> PostsAsync(DateTimeOffset? from, CancellationToken cancellationToken) =>
        Views(await store.PostsAsync(from ?? Now - Kept, MaxPosts, onlyX: false, cancellationToken), await store.AccountsAsync(cancellationToken));

    private async Task<string?> LoadAsync(bool paid, CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        await gate.Lock.WaitAsync(cancellationToken);
        try
        {
            await store.DeleteOlderAsync(Now - Kept, cancellationToken);
            await Try(() => ChannelsAsync(cancellationToken));
            foreach (var feed in (await OfAsync(SocialPlatform.Feed, cancellationToken)).Where(a => a.CheckedAtUtc is not { } at || Now - at >= FeedPause)) await Try(() => FeedAsync(feed, cancellationToken));
            await Try(async () =>
            {
                if (paid && await TokenAsync(cancellationToken) is { } token) await FetchAsync(token, cancellationToken);
            });
        }
        finally
        {
            gate.Lock.Release();
        }

        return errors.Count == 0 ? null : string.Join(' ', errors);

        async Task Try(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (SocialException ex)
            {
                logger.LogWarning("Beiträge nicht abrufbar: {Grund}", ex.Message);
                errors.Add(ex.Message);
            }
        }
    }

    private async Task<List<SocialAccount>> OfAsync(SocialPlatform platform, CancellationToken cancellationToken) => [.. (await store.AccountsAsync(cancellationToken)).Where(a => a.Platform == platform)];

    private async Task ChannelsAsync(CancellationToken cancellationToken)
    {
        foreach (var channel in (await OfAsync(SocialPlatform.Telegram, cancellationToken)).Where(a => a.CheckedAtUtc is not { } at || Now - at >= ChannelPause))
            await KeepAsync(channel, await channels.ReadAsync(channel.Handle, channel.LastPostId, FirstDay, cancellationToken), cancellationToken);
    }

    private async Task FeedAsync(SocialAccount account, CancellationToken cancellationToken)
    {
        if (OfficialFeeds.Of(account.Handle) is not { } feed) return;
        try
        {
            var items = await feeds.ReadAsync(feed, cancellationToken);
            (account.Name, account.Error) = (feed.Name, null);
            await StoreAsync([.. items.Where(i => i.AtUtc >= FirstDay)]);
        }
        catch (SocialException ex)
        {
            account.Error = ex.Message;
            await StoreAsync([]);
            throw;
        }

        Task StoreAsync(IReadOnlyList<SocialItem> items)
        {
            account.CheckedAtUtc = Now;
            return store.SaveAsync([.. items.Select(i => new SocialPost { Id = i.Id, AccountId = account.Id, AtUtc = i.AtUtc, Text = i.Text, Url = i.Url })], null, cancellationToken);
        }
    }

    private async Task KeepAsync(SocialAccount channel, ChannelPage? page, CancellationToken cancellationToken)
    {
        channel.CheckedAtUtc = Now;
        channel.Error = page is null ? "Der Kanal ist gerade nicht öffentlich lesbar." : null;
        if (page is not null) (channel.Name, channel.Handle, channel.Verified, channel.LastPostId) = (page.Name, page.Handle, page.Verified, page.Items.Count > 0 ? page.Items[0].Id : channel.LastPostId);
        await store.SaveAsync([.. (page?.Items ?? []).Select(p => new SocialPost { Id = p.Id, AccountId = channel.Id, AtUtc = p.AtUtc, Text = p.Text })], null, cancellationToken);
    }

    private async Task FetchAsync(string token, CancellationToken cancellationToken)
    {
        var due = (await OfAsync(SocialPlatform.X, cancellationToken)).Where(a => a.CheckedAtUtc is not { } at || Now - at >= Pause).OrderBy(a => a.CheckedAtUtc).ToList();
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
            var items = await source.PostsAsync(token, account.UserId, account.LastPostId, FirstDay, max, cancellationToken);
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
        return [.. posts.Select(p => (Post: p, Account: byId[p.AccountId])).Select(x => new PostView(x.Account.Handle, x.Account.Name ?? x.Account.Handle, x.Post.AtUtc, x.Post.Text,
            x.Post.Url ?? (x.Account.Platform == SocialPlatform.Telegram ? $"https://t.me/{x.Post.Id}" : $"https://x.com/{x.Account.Handle}/status/{x.Post.Id}"), x.Account.Platform,
            x.Account.Platform == SocialPlatform.Feed || x.Account.Platform == SocialPlatform.Telegram && Newsrooms.Contains(x.Account.Handle)))];
    }
}
