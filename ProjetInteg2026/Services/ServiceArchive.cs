using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

/// <summary>Enregistre dans la table archive les actions des administrateurs.</summary>
public class ServiceArchive
{
    public const string Creation = "Création";
    public const string Modification = "Modification";
    public const string Suppression = "Suppression";

    // Garde les accents lisibles dans la colonne details (pas de é).
    private static readonly JsonSerializerOptions _json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly EtatConnexion _etat;

    public ServiceArchive(IDbContextFactory<AppDbContext> factory, EtatConnexion etat)
    {
        _factory = factory;
        _etat = etat;
    }

    public async Task EnregistrerAsync(string action, string typeEntite, int? idEntite, object? details)
    {
        // Contexte separe : l'archive ne doit pas dependre de l'etat du
        // contexte de la page (entites suivies, echec d'une sauvegarde, ...).
        using var db = await _factory.CreateDbContextAsync();

        db.Archives.Add(new Archive
        {
            DateAction = DateTime.Now,
            IdUtilisateur = _etat.Utilisateur?.Id,
            Identifiant = _etat.Utilisateur?.Identifiant,
            Action = action,
            TypeEntite = typeEntite,
            IdEntite = idEntite,
            Details = details is null ? null : JsonSerializer.Serialize(details, _json)
        });

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Valeurs avant/apres des champs modifies d'une entite suivie. A appeler
    /// AVANT SaveChanges : apres, EF considere les valeurs comme originales.
    /// </summary>
    public static Dictionary<string, object?> Changements(EntityEntry entree)
    {
        entree.DetectChanges();

        return entree.Properties
            .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
            .ToDictionary(
                p => p.Metadata.Name,
                p => (object?)new { avant = p.OriginalValue, apres = p.CurrentValue });
    }

    /// <summary>Copie des champs d'une activite, sans les collections.</summary>
    public static object Instantane(Activite a) => new
    {
        a.Id,
        a.Titre,
        a.Description,
        a.DateHeur,
        a.Lieu,
        a.CapaciteMax,
        a.ImageRef
    };
}
