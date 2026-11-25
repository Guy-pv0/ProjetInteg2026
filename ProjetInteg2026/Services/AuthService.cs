using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public enum ResultatCreation
{
    Succes,
    IdentifiantDejaUtilise,
    CourrielDejaUtilise,
    TelephoneInvalide
}

public enum ResultatValidation
{
    Succes,
    DejaValide,
    JetonExpire,
    JetonInconnu
}

public enum ResultatConnexion
{
    Succes,
    Invalide,
    Banni,
    CourrielNonValide
}

public class AuthService
{
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly PasswordHasher<Utilisateur> _hasher = new();
    private readonly OptionsCourriel _options;
    private readonly ITimeLimitedDataProtector _protecteurReinitialisation;

    public AuthService(
        IDbContextFactory<AppDbContext> factory,
        IOptions<OptionsCourriel> options,
        IDataProtectionProvider protection)
    {
        _factory = factory;
        _options = options.Value;
        _protecteurReinitialisation = protection
            .CreateProtector("ProjetInteg2026.ReinitialiserMotDePasse")
            .ToTimeLimitedDataProtector();
    }

    /// <summary>
    /// Cree un compte en attente de validation. Le jeton retourne doit etre
    /// envoye par courriel : tant qu'il n'est pas utilise, le compte ne peut
    /// pas se connecter.
    /// </summary>
    public async Task<(ResultatCreation Resultat, Utilisateur? Utilisateur, string? Jeton)> CreerAsync(
        string identifiant, string courriel, string motDePasse, string role, string? telephone = null)
    {
        if (role is not ("admin" or "citoyen" or "moderateur" or "gestionnaire"))
            throw new ArgumentException("Rôle de compte invalide.", nameof(role));

        telephone = telephone?.Trim();
        if (role == "citoyen" && !Regex.IsMatch(telephone ?? "", @"^\d{3}-\d{3}-\d{4}$"))
            return (ResultatCreation.TelephoneInvalide, null, null);

        using var db = await _factory.CreateDbContextAsync();

        identifiant = identifiant.Trim();
        courriel = courriel.Trim();

        if (await db.Utilisateurs.AnyAsync(u => u.Identifiant == identifiant))
            return (ResultatCreation.IdentifiantDejaUtilise, null, null);

        if (await db.Utilisateurs.AnyAsync(u => u.Courriel == courriel))
            return (ResultatCreation.CourrielDejaUtilise, null, null);

        var jeton = GenererJeton();

        var user = new Utilisateur
        {
            Identifiant = identifiant,
            Courriel = courriel,
            Telephone = role == "citoyen" ? telephone : null,
            Role = role,
            EstValide = false,
            JetonValidation = jeton,
            JetonExpiration = DateTime.UtcNow.AddHours(_options.HeuresValiditeJeton)
        };

        user.MotDePasse = _hasher.HashPassword(user, motDePasse);

        db.Utilisateurs.Add(user);
        await db.SaveChangesAsync();

        return (ResultatCreation.Succes, user, jeton);
    }

    /// <summary>
    /// Remplace le jeton d'un compte encore non valide, pour renvoyer le
    /// courriel quand le premier envoi a echoue ou que le lien est expire.
    /// </summary>
    public async Task<string?> RegenererJetonAsync(int idUtilisateur)
    {
        using var db = await _factory.CreateDbContextAsync();

        var user = await db.Utilisateurs.FirstOrDefaultAsync(u => u.Id == idUtilisateur);

        if (user is null || user.EstValide) return null;

        user.JetonValidation = GenererJeton();
        user.JetonExpiration = DateTime.UtcNow.AddHours(_options.HeuresValiditeJeton);

        await db.SaveChangesAsync();

        return user.JetonValidation;
    }

    /// <summary>
    /// Active le compte associe au jeton. Le jeton est efface : un lien ne
    /// sert qu'une fois.
    /// </summary>
    public async Task<(ResultatValidation Resultat, Utilisateur? Utilisateur)> ValiderCourrielAsync(string? jeton)
    {
        if (string.IsNullOrWhiteSpace(jeton))
            return (ResultatValidation.JetonInconnu, null);

        using var db = await _factory.CreateDbContextAsync();

        var user = await db.Utilisateurs.FirstOrDefaultAsync(u => u.JetonValidation == jeton);

        if (user is null)
        {
            // Un compte deja valide a vu son jeton efface : on distingue les
            // deux cas pour ne pas afficher une erreur a quelqu'un qui a
            // simplement clique deux fois sur le lien.
            return (ResultatValidation.JetonInconnu, null);
        }

        if (user.EstValide)
            return (ResultatValidation.DejaValide, user);

        if (user.JetonExpiration is null || user.JetonExpiration < DateTime.UtcNow)
            return (ResultatValidation.JetonExpire, user);

        user.EstValide = true;
        user.JetonValidation = null;
        user.JetonExpiration = null;

        await db.SaveChangesAsync();

        return (ResultatValidation.Succes, user);
    }

    public async Task<(ResultatConnexion Resultat, Utilisateur? Utilisateur)> ConnexionAsync(
        string identifiant, string motDePasse)
    {
        using var db = await _factory.CreateDbContextAsync();

        identifiant = identifiant.Trim();

        // On accepte l'identifiant ou le courriel comme nom de connexion.
        var user = await db.Utilisateurs
            .FirstOrDefaultAsync(u => u.Identifiant == identifiant || u.Courriel == identifiant);

        if (user?.MotDePasse is null) return (ResultatConnexion.Invalide, null);

        PasswordVerificationResult result;
        try
        {
            result = _hasher.VerifyHashedPassword(user, user.MotDePasse, motDePasse);
        }
        catch (FormatException)
        {
            return (ResultatConnexion.Invalide, null); // valeur en clair ou corrompue en BD
        }

        if (result == PasswordVerificationResult.Failed) return (ResultatConnexion.Invalide, null);

        // Le mot de passe est bon : on peut dire pourquoi l'acces est refuse.
        if (user.EstBanni) return (ResultatConnexion.Banni, user);

        if (!user.EstValide) return (ResultatConnexion.CourrielNonValide, user);

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.MotDePasse = _hasher.HashPassword(user, motDePasse);
            await db.SaveChangesAsync();
        }

        return (ResultatConnexion.Succes, user);
    }

    /// <summary>
    /// Jeton du lien « mot de passe oublie », ou null si aucun compte avec
    /// courriel ne correspond. Rien n'est stocke en base : le jeton est signe,
    /// expire tout seul et contient une empreinte du mot de passe actuel, ce
    /// qui le rend inutilisable des que le mot de passe change.
    /// </summary>
    public async Task<(Utilisateur? Utilisateur, string? Jeton)> DemanderReinitialisationAsync(string identifiantOuCourriel)
    {
        using var db = await _factory.CreateDbContextAsync();

        identifiantOuCourriel = identifiantOuCourriel.Trim();

        var user = await db.Utilisateurs
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Identifiant == identifiantOuCourriel || u.Courriel == identifiantOuCourriel);

        if (user is null || string.IsNullOrWhiteSpace(user.Courriel))
            return (null, null);

        var jeton = _protecteurReinitialisation.Protect(
            $"{user.Id}:{Empreinte(user.MotDePasse)}",
            TimeSpan.FromMinutes(_options.MinutesValiditeReinitialisation));

        return (user, jeton);
    }

    /// <summary>Compte vise par un lien de reinitialisation encore valide, ou null.</summary>
    public async Task<Utilisateur?> VerifierJetonReinitialisationAsync(string? jeton)
    {
        using var db = await _factory.CreateDbContextAsync();
        return await TrouverParJetonReinitialisationAsync(db, jeton);
    }

    /// <returns>false si le lien est invalide, expire ou deja utilise.</returns>
    public async Task<bool> ReinitialiserMotDePasseAsync(string? jeton, string nouveauMotDePasse)
    {
        using var db = await _factory.CreateDbContextAsync();

        var user = await TrouverParJetonReinitialisationAsync(db, jeton);

        if (user is null) return false;

        user.MotDePasse = _hasher.HashPassword(user, nouveauMotDePasse);

        // Le lien est arrive dans sa boite : l'adresse est donc confirmee.
        user.EstValide = true;
        user.JetonValidation = null;
        user.JetonExpiration = null;

        await db.SaveChangesAsync();

        return true;
    }

    private async Task<Utilisateur?> TrouverParJetonReinitialisationAsync(AppDbContext db, string? jeton)
    {
        if (string.IsNullOrWhiteSpace(jeton)) return null;

        string contenu;
        try
        {
            contenu = _protecteurReinitialisation.Unprotect(jeton, out _);
        }
        catch (CryptographicException)
        {
            return null; // falsifie ou expire
        }

        var parties = contenu.Split(':', 2);
        if (parties.Length != 2 || !int.TryParse(parties[0], out var id)) return null;

        var user = await db.Utilisateurs.FirstOrDefaultAsync(u => u.Id == id);

        // Empreinte differente : le mot de passe a change depuis l'envoi du lien.
        return user is not null && Empreinte(user.MotDePasse) == parties[1] ? user : null;
    }

    private static string Empreinte(string motDePasseHache) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(motDePasseHache)), 0, 16);

    // 256 bits d'aleatoire cryptographique. L'hexadecimal passe tel quel
    // dans une URL : aucun caractere a echapper dans le lien du courriel.
    private static string GenererJeton() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
}
