using System.Security.Claims;
using System.Text.Json;
using ai.Models;
using Microsoft.AspNetCore.Identity;

namespace ai.Services;

public sealed class AccountStore(IWebHostEnvironment environment)
{
    private readonly string _filePath = Path.Combine(environment.ContentRootPath, "data", "accounts.json");
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly PasswordHasher<LocalUser> _hasher = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public async Task<LocalUser?> RegisterAsync(string name, string password, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            var users = await ReadAsync(token);
            if (users.Any(user => user.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return null;
            var user = new LocalUser { Id = Guid.NewGuid().ToString("N"), Name = name, IsAdmin = users.Count == 0 };
            user.PasswordHash = _hasher.HashPassword(user, password);
            users.Add(user);
            await WriteAsync(users, token);
            return user;
        }
        finally { _gate.Release(); }
    }

    public async Task<LocalUser?> SignInAsync(string name, string password, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            var user = (await ReadAsync(token)).FirstOrDefault(candidate => candidate.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (user?.PasswordHash is null) return null;
            return _hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed ? null : user;
        }
        finally { _gate.Release(); }
    }

    public static ClaimsPrincipal CreatePrincipal(LocalUser user)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.IsAdmin ? "Admin" : "User")
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "VektorCookie"));
    }

    private async Task<List<LocalUser>> ReadAsync(CancellationToken token)
    {
        if (!File.Exists(_filePath)) return [];
        await using var stream = File.OpenRead(_filePath);
        return await JsonSerializer.DeserializeAsync<List<LocalUser>>(stream, JsonOptions, token) ?? [];
    }

    private async Task WriteAsync(List<LocalUser> users, CancellationToken token)
    {
        var tempPath = _filePath + ".tmp";
        await using (var stream = File.Create(tempPath)) await JsonSerializer.SerializeAsync(stream, users, JsonOptions, token);
        File.Move(tempPath, _filePath, true);
    }
}

public sealed record AccountRequest(string Name, string Password);
