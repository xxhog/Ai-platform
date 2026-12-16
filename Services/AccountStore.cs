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
        var user = new LocalUser { Id = Guid.NewGuid().ToString("N"), Name = name, IsAdmin = false };
        user.PasswordHash = _hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync(token);
        return user;
    }

    public async Task<LocalUser?> EnsureBootstrapAdminAsync(string? name, string? password, CancellationToken token = default)
    {
        var existingAdmin = await db.Users.FirstOrDefaultAsync(user => user.IsAdmin && user.PasswordHash != "", token);
        if (existingAdmin is not null) return existingAdmin;

        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(password)) return null;
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Для первого администратора задайте и имя, и пароль в локальных настройках.");

        name = name.Trim();
        if (name.Length is < 3 or > 32 || !name.All(character => char.IsLetterOrDigit(character) || character is '_' or '-'))
            throw new InvalidOperationException("Имя администратора должно содержать 3–32 буквы, цифры, дефис или подчёркивание.");
        if (password.Length is < 8 or > 128)
            throw new InvalidOperationException("Пароль администратора должен содержать от 8 до 128 символов.");
        if (await db.Users.AnyAsync(user => user.Name.ToLower() == name.ToLower(), token))
            throw new InvalidOperationException("Имя первого администратора уже занято. Выберите другое имя в локальных настройках.");

        var admin = new LocalUser { Id = Guid.NewGuid().ToString("N"), Name = name, IsAdmin = true };
        admin.PasswordHash = _hasher.HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync(token);
        return admin;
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
