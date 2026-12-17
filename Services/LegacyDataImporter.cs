using System.Text.Json;
using ai.Data;
using ai.Models;
using Microsoft.EntityFrameworkCore;

namespace ai.Services;

public sealed class LegacyDataImporter(IWebHostEnvironment environment, VektorDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task ImportAsync(CancellationToken cancellationToken = default)
    {
        var dataPath = Path.Combine(environment.ContentRootPath, "data");
        var usersPath = Path.Combine(dataPath, "accounts.json");
        var usagePath = Path.Combine(dataPath, "usage.json");
        var conversationsPath = Path.Combine(dataPath, "conversations.json");

        if (File.Exists(usersPath))
        {
            var users = await ReadAsync<List<LocalUser>>(usersPath, cancellationToken) ?? [];
            foreach (var user in users)
                if (!await db.Users.AnyAsync(item => item.Id == user.Id, cancellationToken)) db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }
        if (File.Exists(usagePath))
        {
            var usage = await ReadAsync<UsageData>(usagePath, cancellationToken);
            foreach (var legacy in usage?.Users ?? [])
            {
                var existing = await db.Users.FirstOrDefaultAsync(item => item.Id == legacy.Id, cancellationToken);
                if (existing is null) db.Users.Add(legacy);
                else
                {
                    existing.RequestCount = Math.Max(existing.RequestCount, legacy.RequestCount);
                    existing.RequestsToday = Math.Max(existing.RequestsToday, legacy.RequestsToday);
                    existing.RequestDay = legacy.RequestDay;
                    existing.LastRequestAt = existing.LastRequestAt > legacy.LastRequestAt ? existing.LastRequestAt : legacy.LastRequestAt;
                }
            }
        }
        await db.SaveChangesAsync(cancellationToken);

        if (File.Exists(conversationsPath))
        {
            var conversations = await ReadAsync<List<Conversation>>(conversationsPath, cancellationToken) ?? [];
            var adminId = await db.Users.Where(user => user.IsAdmin && user.PasswordHash != "").Select(user => user.Id).FirstOrDefaultAsync(cancellationToken);
            foreach (var conversation in conversations)
            {
                if (await db.Conversations.AnyAsync(item => item.Id == conversation.Id, cancellationToken)) continue;
                if (conversation.UserId is null && adminId is not null) conversation.UserId = adminId;
                foreach (var message in conversation.Messages) message.ConversationId = conversation.Id;
                db.Conversations.Add(conversation);
            }
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task<T?> ReadAsync<T>(string path, CancellationToken token)
    {
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, token);
    }
}
