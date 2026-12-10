namespace ai.Models;

public sealed class Conversation
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string? UserId { get; set; }
    public string Title { get; set; } = "Новый диалог";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? DocumentFileName { get; set; }
    public string? DocumentText { get; set; }
    public List<ChatMessage> Messages { get; set; } = [];
}

public sealed class ChatMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string ConversationId { get; set; } = "";
}

public sealed record CreateMessageRequest(string Content, string? Mode = null);
public sealed record RenameConversationRequest(string Title);
