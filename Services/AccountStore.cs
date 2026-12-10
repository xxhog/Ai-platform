using System.Security.Claims;
using System.Text.Json;
using ai.Models;
using ai.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ai.Services;

public sealed class AccountStore(VektorDbContext db)
{
    private readonly PasswordHasher<LocalUser> _hasher = new();

    public async Task<LocalUser?> RegisterAsync(string name, string password, CancellationToken token)
    {
        if (await db.Users.AnyAsync(user => user.Name.ToLower() == name.ToLower(), token)) return null;
        var user = new LocalUser { Id = Guid.NewGuid().ToString("N"), Name = name, IsAdmin = !await db.Users.AnyAsync(existing => existing.PasswordHash != "", token) };
        user.PasswordHash = _hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync(token);
        return user;
    }

    public async Task<LocalUser?> SignInAsync(string name, string password, CancellationToken token)
    {
        var user = await db.Users.FirstOrDefaultAsync(candidate => candidate.Name.ToLower() == name.ToLower(), token);
        if (user is null) return null;
        return _hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed ? null : user;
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

}

public sealed record AccountRequest(string Name, string Password);
