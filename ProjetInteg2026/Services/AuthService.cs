using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public class AuthService
{
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly PasswordHasher<Utilisateur> _hasher = new();

    public AuthService(IDbContextFactory<AppDbContext> factory) => _factory = factory;

    public async Task<Utilisateur?> CreerAsync(string identifiant, string motDePasse, string role)
    {
        using var db = await _factory.CreateDbContextAsync();

        if (await db.Utilisateurs.AnyAsync(u => u.Identifiant == identifiant))
         return null;

        var user = new Utilisateur { Identifiant = identifiant, Role = role };
        user.MotDePasse = _hasher.HashPassword(user, motDePasse);
        db.Utilisateurs.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public async Task<Utilisateur?> ConnexionAsync(string identifiant, string motDePasse)
    {
        using var db = await _factory.CreateDbContextAsync();
        var user = await db.Utilisateurs
            .FirstOrDefaultAsync(u => u.Identifiant == identifiant);

        if (user?.MotDePasse is null) return null;

        PasswordVerificationResult result;
        try
        {
            result = _hasher.VerifyHashedPassword(user, user.MotDePasse, motDePasse);
        }
        catch (FormatException)
        {
            return null; // valeur en clair ou corrompue en BD
        }

        if (result == PasswordVerificationResult.Failed) return null;

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.MotDePasse = _hasher.HashPassword(user, motDePasse);
            await db.SaveChangesAsync();
        }

        return user;
    }
}