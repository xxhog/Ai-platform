using ai.Data;
using ai.Models;
using Microsoft.EntityFrameworkCore;

namespace ai.Services;

public sealed class ConversationStore(VektorDbContext db)
{
    public async Task<IReadOnlyList<Conversation>> ListAsync(CancellationToken cancellationToken = default, string? userId = null)
    {
        var query = db.Conversations.AsNoTracking();
        if (userId is not null) query = query.Where(item => item.UserId == userId);
        return await query.OrderByDescending(item => item.UpdatedAt).Select(item => new Conversation
        {
            Id = item.Id,
            UserId = item.UserId,
            Title = item.Title,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt,
            DocumentFileName = item.DocumentFileName,
            Messages = new List<ChatMessage>()
        }).ToListAsync(cancellationToken);
    }

    public async Task<Conversation> CreateAsync(CancellationToken cancellationToken = default, string? userId = null)
    {
        var conversation = new Conversation { UserId = userId };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);
        return conversation;
    }

    public Task<Conversation?> GetAsync(string id, CancellationToken cancellationToken = default, string? userId = null) =>
        db.Conversations.AsNoTracking().Include(item => item.Messages)
            .FirstOrDefaultAsync(item => item.Id == id && (userId == null || item.UserId == userId), cancellationToken);

    public async Task<Conversation?> AddMessageAsync(string id, string content, string role = "user", CancellationToken cancellationToken = default, string? userId = null)
    {
        var conversation = await db.Conversations.Include(item => item.Messages)
            .FirstOrDefaultAsync(item => item.Id == id && (userId == null || item.UserId == userId), cancellationToken);
        if (conversation is null) return null;
        var firstMessage = conversation.Messages.Count == 0;
        conversation.Messages.Add(new ChatMessage { Role = role, Content = content.Trim(), ConversationId = conversation.Id });
        if (firstMessage && role == "user")
            conversation.Title = content.Trim().Length > 42 ? content.Trim()[..42] + "…" : content.Trim();
        conversation.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return conversation;
    }

    public async Task<Conversation?> SetDocumentAsync(string id, string fileName, string text, CancellationToken cancellationToken = default, string? userId = null)
    {
        var conversation = await db.Conversations.FirstOrDefaultAsync(item => item.Id == id && (userId == null || item.UserId == userId), cancellationToken);
        if (conversation is null) return null;
        conversation.DocumentFileName = Path.GetFileName(fileName);
        conversation.DocumentText = text;
        conversation.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return conversation;
    }

    public async Task<bool> RenameAsync(string id, string title, CancellationToken cancellationToken = default, string? userId = null)
    {
        var conversation = await db.Conversations.FirstOrDefaultAsync(item => item.Id == id && (userId == null || item.UserId == userId), cancellationToken);
        if (conversation is null) return false;
        conversation.Title = title.Trim();
        conversation.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default, string? userId = null)
    {
        var conversation = await db.Conversations.FirstOrDefaultAsync(item => item.Id == id && (userId == null || item.UserId == userId), cancellationToken);
        if (conversation is null) return false;
        db.Conversations.Remove(conversation);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task ClaimLegacyConversationsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var legacy = await db.Conversations.Where(item => item.UserId == null || item.UserId == UsageStore.CurrentUserId).ToListAsync(cancellationToken);
        foreach (var conversation in legacy) conversation.UserId = userId;
        if (legacy.Count > 0) await db.SaveChangesAsync(cancellationToken);
    }
}
