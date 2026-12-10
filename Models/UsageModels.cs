namespace ai.Models;

public sealed class LocalUser
{
    public string Id { get; set; } = "local-user";
    public string Name { get; set; } = "Учебный аккаунт";
    public string PasswordHash { get; set; } = "";
    public bool IsAdmin { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int RequestCount { get; set; }
    public int RequestsToday { get; set; }
    public DateTime RequestDay { get; set; } = DateTime.UtcNow.Date;
    public DateTime? LastRequestAt { get; set; }
}

public sealed class UsageData
{
    public List<LocalUser> Users { get; set; } = [];
}
