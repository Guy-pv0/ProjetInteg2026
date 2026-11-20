using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public enum ActionCompte
{
    Bannissement,
    Debannissement,
    Suppression
}

public enum ResultatActionCompte
{
    Succes,
    NonAutorise,
    Introuvable,
    /// <summary>Un admin ne peut pas se bannir ou se supprimer lui-meme.</summary>
    SoiMeme,
    /// <summary>Deja banni (ou deja actif pour un debannissement).</summary>
    DejaFait
}

/// <summary>
/// Gestion des comptes par un admin : liste, bannissement (le compte ne peut
/// plus se connecter, aucun blocage d'IP) et suppression. Chaque action est
/// archivee et le titulaire du compte est avise par courriel.
/// </summary>
public class ServiceUtilisateurs
{
    public const int LongueurMaxRaison = 500;

    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly EtatConnexion _etat;
    private readonly ServiceArchive _archive;
    private readonly ServiceNotifications _notifications;
    private readonly AvisComptes _avis;

    public ServiceUtilisateurs(
        IDbContextFactory<AppDbContext> factory,
        EtatConnexion etat,
        ServiceArchive archive,
        ServiceNotifications notifications,
        AvisComptes avis)
    {
        _factory = factory;
        _etat = etat;
        _archive = archive;
        _notifications = notifications;
        _avis = avis;
    }

    /// <summary>Tous les comptes (vide si l'appelant n'est pas admin). Le mot de passe n'est jamais retourne.</summary>
    public async Task<List<Utilisateur>> ListerAsync()
    {
        if (!_etat.isAdmin) return [];

        await using var db = await _factory.CreateDbContextAsync();

        var comptes = await db.Utilisateurs
            .AsNoTracking()
            .OrderBy(u => u.Identifiant)
            .ToListAsync();

        foreach (var compte in comptes)
        {
            compte.MotDePasse = "";
            compte.JetonValidation = null;
        }

        return comptes;
    }

    /// <exception cref="ArgumentException">Raison vide ou trop longue.</exception>
    public async Task<ResultatActionCompte> BannirAsync(int id, string raison)
    {
        raison = Valider(raison, obligatoire: true)!;

        if (Refus(id) is { } refus) return refus;

        await using var db = await _factory.CreateDbContextAsync();
        var compte = await db.Utilisateurs.FirstOrDefaultAsync(u => u.Id == id);

        if (compte is null) return ResultatActionCompte.Introuvable;
        if (compte.EstBanni) return ResultatActionCompte.DejaFait;

        compte.EstBanni = true;
        compte.RaisonBannissement = raison;
        compte.DateBannissement = DateTime.Now;
        await db.SaveChangesAsync();

        await _archive.EnregistrerAsync(ServiceArchive.Modification, TypeEntite, id, new
        {
            Action = "Bannissement",
            compte.Identifiant,
            compte.Courriel,
            Raison = raison
        });

        _avis.Retirer(id);
        _notifications.NotifierCompte(compte, ActionCompte.Bannissement, raison);
        return ResultatActionCompte.Succes;
    }

    public async Task<ResultatActionCompte> DebannirAsync(int id)
    {
        if (Refus(id) is { } refus) return refus;

        await using var db = await _factory.CreateDbContextAsync();
        var compte = await db.Utilisateurs.FirstOrDefaultAsync(u => u.Id == id);

        if (compte is null) return ResultatActionCompte.Introuvable;
        if (!compte.EstBanni) return ResultatActionCompte.DejaFait;

        var ancienneRaison = compte.RaisonBannissement;
        compte.EstBanni = false;
        compte.RaisonBannissement = null;
        compte.DateBannissement = null;
        await db.SaveChangesAsync();

        await _archive.EnregistrerAsync(ServiceArchive.Modification, TypeEntite, id, new
        {
            Action = "Debannissement",
            compte.Identifiant,
            compte.Courriel,
            AncienneRaison = ancienneRaison
        });

        _notifications.NotifierCompte(compte, ActionCompte.Debannissement, null);
        return ResultatActionCompte.Succes;
    }

    /// <summary>
    /// Supprime le compte. Les inscriptions aux activites (table citoyen) ne
    /// sont pas touchees : elles ne dependent pas du compte.
    /// </summary>
    /// <exception cref="ArgumentException">Raison trop longue.</exception>
    public async Task<ResultatActionCompte> SupprimerAsync(int id, string? raison)
    {
        raison = Valider(raison, obligatoire: false);

        if (Refus(id) is { } refus) return refus;

        await using var db = await _factory.CreateDbContextAsync();
        var compte = await db.Utilisateurs.FirstOrDefaultAsync(u => u.Id == id);

        if (compte is null) return ResultatActionCompte.Introuvable;

        db.Utilisateurs.Remove(compte);
        await db.SaveChangesAsync();

        // Jamais le mot de passe (meme hache) dans l'archive.
        await _archive.EnregistrerAsync(ServiceArchive.Suppression, TypeEntite, id, new
        {
            compte.Identifiant,
            compte.Courriel,
            compte.Telephone,
            compte.Role,
            compte.EstValide,
            compte.EstBanni,
            Raison = raison
        });

        _avis.Retirer(id);
        _notifications.NotifierCompte(compte, ActionCompte.Suppression, raison);
        return ResultatActionCompte.Succes;
    }

    private const string TypeEntite = "Utilisateur";

    // On revalide au moment de l'action : le rendu de la page n'est pas une securite.
    private ResultatActionCompte? Refus(int id)
    {
        if (!_etat.isAdmin) return ResultatActionCompte.NonAutorise;
        if (_etat.Utilisateur!.Id == id) return ResultatActionCompte.SoiMeme;
        return null;
    }

    private static string? Valider(string? raison, bool obligatoire)
    {
        raison = string.IsNullOrWhiteSpace(raison) ? null : raison.Trim();

        if (obligatoire && raison is null)
            throw new ArgumentException("La raison est obligatoire.", nameof(raison));

        if (raison is { Length: > LongueurMaxRaison })
            throw new ArgumentException($"La raison depasse {LongueurMaxRaison} caracteres.", nameof(raison));

        return raison;
    }
}
