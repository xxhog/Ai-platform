using System.Text.Json;
using ai.Models;

namespace ai.Services;

public sealed class UsageStore
{
    public const string CurrentUserId = "local-user";
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public UsageStore(IWebHostEnvironment environment)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "data");
        Directory.CreateDirectory(dataDirectory);
        _filePath = Path.Combine(dataDirectory, "usage.json");
    }

    public async Task EnsureUserAsync(string userId, string name, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var data = await ReadAsync(cancellationToken);
            GetOrCreateUser(data, userId, name);
            await WriteAsync(data, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task ClaimLegacyUserAsync(string userId, string name, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var data = await ReadAsync(cancellationToken);
            var legacy = data.Users.FirstOrDefault(item => item.Id == CurrentUserId);
            var user = GetOrCreateUser(data, userId, name);
            if (legacy is not null && legacy.Id != userId)
            {
                user.RequestCount += legacy.RequestCount;
                if (legacy.RequestDay.Date == DateTime.UtcNow.Date)
                    user.RequestsToday += legacy.RequestsToday;
                user.LastRequestAt = user.LastRequestAt > legacy.LastRequestAt ? user.LastRequestAt : legacy.LastRequestAt;
                data.Users.Remove(legacy);
            }
            await WriteAsync(data, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task<LocalUser> RecordRequestAsync(string userId, string name, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var data = await ReadAsync(cancellationToken);
            var user = GetOrCreateUser(data, userId, name);
            if (user.RequestDay.Date != DateTime.UtcNow.Date)
            {
                user.RequestDay = DateTime.UtcNow.Date;
                user.RequestsToday = 0;
            }
            user.RequestCount++;
            user.RequestsToday++;
            user.LastRequestAt = DateTime.UtcNow;
            await WriteAsync(data, cancellationToken);
            return user;
        }
        finally { _gate.Release(); }
    }

    public async Task<object> GetDashboardAsync(ConversationStore conversations, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var data = await ReadAsync(cancellationToken);
            await WriteAsync(data, cancellationToken);
            var conversationList = await conversations.ListAsync(cancellationToken);
            return new
            {
                users = data.Users.OrderByDescending(item => item.LastRequestAt).Select(item => new
                {
                    item.Id,
                    item.Name,
                    item.CreatedAt,
                    item.RequestCount,
                    requestsToday = item.RequestDay.Date == DateTime.UtcNow.Date ? item.RequestsToday : 0,
                    item.LastRequestAt
                }),
                totalUsers = data.Users.Count,
                totalRequests = data.Users.Sum(item => item.RequestCount),
                todayRequests = data.Users.Sum(item => item.RequestDay.Date == DateTime.UtcNow.Date ? item.RequestsToday : 0),
                totalConversations = conversationList.Count,
            };
        }
        finally { _gate.Release(); }
    }

    private async Task<UsageData> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath)) return new UsageData();
        await using var stream = File.OpenRead(_filePath);
        return await JsonSerializer.DeserializeAsync<UsageData>(stream, JsonOptions, cancellationToken) ?? new UsageData();
    }

    private async Task WriteAsync(UsageData data, CancellationToken cancellationToken)
    {
        var temporaryPath = _filePath + ".tmp";
        await using (var stream = File.Create(temporaryPath))
            await JsonSerializer.SerializeAsync(stream, data, JsonOptions, cancellationToken);
        File.Move(temporaryPath, _filePath, true);
    }

    private static LocalUser GetOrCreateUser(UsageData data, string userId, string name)
    {
        var user = data.Users.FirstOrDefault(item => item.Id == userId);
        if (user is not null) return user;
        user = new LocalUser { Id = userId, Name = name };
        data.Users.Add(user);
        return user;
    }
}
