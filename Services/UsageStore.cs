using ai.Data;
using ai.Models;
using Microsoft.EntityFrameworkCore;

namespace ai.Services;

public sealed class UsageStore(VektorDbContext db)
{
    public const string CurrentUserId = "local-user";

    public async Task EnsureUserAsync(string userId, string name, CancellationToken cancellationToken = default)
    {
        if (!await db.Users.AnyAsync(user => user.Id == userId, cancellationToken))
        {
            db.Users.Add(new LocalUser { Id = userId, Name = name, PasswordHash = "", IsAdmin = false });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task ClaimLegacyUserAsync(string userId, string name, CancellationToken cancellationToken = default)
    {
        var legacy = await db.Users.FirstOrDefaultAsync(user => user.Id == CurrentUserId, cancellationToken);
        if (legacy is null || legacy.Id == userId) return;
        var user = await db.Users.FirstOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null) return;
        user.RequestCount += legacy.RequestCount;
        if (legacy.RequestDay.Date == DateTime.UtcNow.Date) user.RequestsToday += legacy.RequestsToday;
        user.LastRequestAt = user.LastRequestAt > legacy.LastRequestAt ? user.LastRequestAt : legacy.LastRequestAt;
        db.Users.Remove(legacy);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<LocalUser> RecordRequestAsync(string userId, string name, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstAsync(item => item.Id == userId, cancellationToken);
        if (user.RequestDay.Date != DateTime.UtcNow.Date)
        {
            user.RequestDay = DateTime.UtcNow.Date;
            user.RequestsToday = 0;
        }
        user.RequestCount++;
        user.RequestsToday++;
        user.LastRequestAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return user;
    }

    public async Task<object> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var users = await db.Users.AsNoTracking().Where(user => user.PasswordHash != "").OrderByDescending(user => user.LastRequestAt).ToListAsync(cancellationToken);
        return new
        {
            users = users.Select(user => new
            {
                user.Id, user.Name, user.CreatedAt, user.RequestCount,
                requestsToday = user.RequestDay.Date == DateTime.UtcNow.Date ? user.RequestsToday : 0,
                user.LastRequestAt
            }),
            totalUsers = users.Count,
            totalRequests = users.Sum(user => user.RequestCount),
            todayRequests = users.Sum(user => user.RequestDay.Date == DateTime.UtcNow.Date ? user.RequestsToday : 0),
            totalConversations = await db.Conversations.CountAsync(cancellationToken)
        };
    }
}
