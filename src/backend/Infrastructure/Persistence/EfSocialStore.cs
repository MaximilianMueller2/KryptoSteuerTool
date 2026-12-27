using KryptoSteuer.Application.Social;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfSocialStore(AppDbContext db) : ISocialStore
{
    public Task<List<SocialAccount>> AccountsAsync(CancellationToken cancellationToken) => db.SocialAccounts.OrderBy(a => a.AddedAtUtc).ThenBy(a => a.Handle).ToListAsync(cancellationToken);

    public void Add(SocialAccount account) => db.SocialAccounts.Add(account);

    public void Remove(SocialAccount account) => db.SocialAccounts.Remove(account);

    public async Task<IReadOnlyList<SocialPost>> PostsAsync(DateTimeOffset from, int max, bool onlyX, CancellationToken cancellationToken) =>
        await db.SocialPosts.AsNoTracking().Where(p => p.AtUtc >= from && (!onlyX || db.SocialAccounts.Any(a => a.Id == p.AccountId && a.Platform == SocialPlatform.X))).OrderByDescending(p => p.AtUtc).ThenByDescending(p => p.Id).Take(max).ToListAsync(cancellationToken);

    public async Task SaveAsync(IReadOnlyList<SocialPost> read, DateOnly? paidOn, CancellationToken cancellationToken)
    {
        if (read.Count > 0)
        {
            var ids = read.Select(p => p.Id).ToList();
            var known = await db.SocialPosts.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync(cancellationToken);
            db.SocialPosts.AddRange(read.Where(p => !known.Contains(p.Id)));
            if (paidOn is { } day && await db.SocialDays.SingleOrDefaultAsync(d => d.Day == day, cancellationToken) is { } today) today.Posts += read.Count;
            else if (paidOn is { } first) db.SocialDays.Add(new() { Day = first, Posts = read.Count });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public Task DeleteOlderAsync(DateTimeOffset before, CancellationToken cancellationToken) => db.SocialPosts.Where(p => p.AtUtc < before).ExecuteDeleteAsync(cancellationToken);

    public Task<int> ReadSinceAsync(DateOnly from, CancellationToken cancellationToken) => db.SocialDays.Where(d => d.Day >= from).SumAsync(d => d.Posts, cancellationToken);

    public Task<int?> DailyPostsAsync(CancellationToken cancellationToken) => db.SocialSettings.Select(s => (int?)s.DailyPosts).SingleOrDefaultAsync(cancellationToken);

    public async Task SetDailyPostsAsync(int posts, CancellationToken cancellationToken)
    {
        if (await db.SocialSettings.SingleOrDefaultAsync(cancellationToken) is { } settings) settings.DailyPosts = posts;
        else db.SocialSettings.Add(new() { DailyPosts = posts });
        await db.SaveChangesAsync(cancellationToken);
    }
}
