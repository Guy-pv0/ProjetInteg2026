using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

/// <summary>
/// Propositions d'activites : soumission par le public, puis traitement
/// (modification, acceptation, refus) par un moderateur ou un admin.
/// </summary>
public class ServicePropositions
{
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly EtatConnexion _etat;
    private readonly ServiceArchive _archive;
    private readonly ServiceNotifications _notifications;

    public ServicePropositions(
        IDbContextFactory<AppDbContext> factory,
        EtatConnexion etat,
        ServiceArchive archive,
        ServiceNotifications notifications)
    {
        _factory = factory;
        _etat = etat;
        _archive = archive;
        _notifications = notifications;
    }

    public async Task SoumettreAsync(PropositionActivite proposition)
    {
        if (!string.IsNullOrWhiteSpace(proposition.ImageRef) &&
            !ImageReference.IsValid(proposition.ImageRef))
            throw new ArgumentException("La référence de photo doit être une adresse HTTPS valide ou une photo téléversée.", nameof(proposition));

        using var db = await _factory.CreateDbContextAsync();

        // On ne fait pas confiance a ce que le formulaire aurait pu remplir.
        proposition.Id = 0;
        proposition.Titre = proposition.Titre?.Trim();
        proposition.Description = proposition.Description?.Trim();
        proposition.Lieu = proposition.Lieu?.Trim();
        proposition.NomProposeur = proposition.NomProposeur?.Trim();
        proposition.PrenomProposeur = proposition.PrenomProposeur?.Trim();
        proposition.CourrielProposeur = proposition.CourrielProposeur?.Trim();
        proposition.TelephoneProposeur = string.IsNullOrWhiteSpace(proposition.TelephoneProposeur)
            ? null
            : proposition.TelephoneProposeur.Trim();
        proposition.IdUtilisateur = _etat.Utilisateur?.Id;
        proposition.Statut = PropositionActivite.EnAttente;
        proposition.DateSoumission = DateTime.Now;
        proposition.DateTraitement = null;
        proposition.IdActiviteCreee = null;

        db.PropositionsActivite.Add(proposition);
        await db.SaveChangesAsync();
    }

    public async Task<List<PropositionActivite>> ListerEnAttenteAsync()
    {
        if (!_etat.isModerateur) return new();

        using var db = await _factory.CreateDbContextAsync();

        return await db.PropositionsActivite
            .AsNoTracking()
            .Where(p => p.Statut == PropositionActivite.EnAttente)
            .OrderBy(p => p.DateSoumission)
            .ToListAsync();
    }

    public async Task<PropositionActivite?> ObtenirAsync(int id)
    {
        if (!_etat.isModerateur) return null;

        using var db = await _factory.CreateDbContextAsync();

        return await db.PropositionsActivite
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    /// <summary>Enregistre les corrections d'un admin sur une proposition encore en attente.</summary>
    public async Task<bool> ModifierAsync(PropositionActivite modifiee)
    {
        if (!_etat.isModerateur) return false;
        if (!string.IsNullOrWhiteSpace(modifiee.ImageRef) &&
            !ImageReference.IsValid(modifiee.ImageRef))
            throw new ArgumentException("La référence de photo doit être une adresse HTTPS valide ou une photo téléversée.", nameof(modifiee));

        using var db = await _factory.CreateDbContextAsync();

        var enBase = await db.PropositionsActivite
            .FirstOrDefaultAsync(p => p.Id == modifiee.Id && p.Statut == PropositionActivite.EnAttente);

        if (enBase is null) return false;

        CopierChamps(modifiee, enBase);

        var changements = ServiceArchive.Changements(db.Entry(enBase));
        await db.SaveChangesAsync();

        if (changements.Count > 0)
            await _archive.EnregistrerAsync(ServiceArchive.Modification, "Proposition", enBase.Id, changements);

        return true;
    }

    /// <summary>
    /// Cree l'activite a partir de la proposition (avec les corrections de
    /// l'admin si fournies). Retourne l'id de l'activite, ou null si la
    /// proposition n'existe plus ou a deja ete traitee.
    /// </summary>
    public async Task<int?> AccepterAsync(
        int id,
        PropositionActivite? modifiee = null,
        string? titreAnglais = null,
        string? descriptionAnglaise = null)
    {
        if (!_etat.isModerateur) return null;
        if (modifiee is not null &&
            !string.IsNullOrWhiteSpace(modifiee.ImageRef) &&
            !ImageReference.IsValid(modifiee.ImageRef))
            throw new ArgumentException("La référence de photo doit être une adresse HTTPS valide ou une photo téléversée.", nameof(modifiee));

        using var db = await _factory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        var proposition = await db.PropositionsActivite
            .FirstOrDefaultAsync(p => p.Id == id && p.Statut == PropositionActivite.EnAttente);

        if (proposition is null) return null;

        if (modifiee is not null)
            CopierChamps(modifiee, proposition);

        // Mise a jour conditionnelle : si deux admins acceptent en meme temps,
        // un seul passe, l'autre ne cree pas de doublon.
        int lignes = await db.PropositionsActivite
            .Where(p => p.Id == id && p.Statut == PropositionActivite.EnAttente)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Statut, PropositionActivite.Acceptee)
                .SetProperty(p => p.DateTraitement, DateTime.Now));

        if (lignes == 0) return null;

        var activite = new Activite
        {
            Titre = proposition.Titre,
            Description = proposition.Description,
            DateHeur = proposition.DateHeur,
            Lieu = proposition.Lieu,
            CapaciteMax = proposition.CapaciteMax,
            // Meme banque d'images que Database/images_aleatoires.txt.
            ImageRef = proposition.ImageRef ?? $"https://picsum.photos/seed/proposition-{proposition.Id}/800/600"
        };

        db.Activites.Add(activite);
        await db.SaveChangesAsync();

        var traductions = new List<ActiviteTraduction>();
        if (!string.IsNullOrWhiteSpace(titreAnglais) || !string.IsNullOrWhiteSpace(descriptionAnglaise))
        {
            var traduction = new ActiviteTraduction
            {
                IdActivite = activite.Id,
                Culture = "en-CA",
                Titre = titreAnglais?.Trim() ?? string.Empty,
                Description = descriptionAnglaise?.Trim() ?? string.Empty
            };
            traductions.Add(traduction);
            db.ActiviteTraductions.Add(traduction);
        }

        // L'entite suivie a encore l'ancien statut (ExecuteUpdate passe par
        // dessus le suivi) : on l'aligne pour ne pas l'ecraser en sauvegardant.
        proposition.Statut = PropositionActivite.Acceptee;
        proposition.DateTraitement = DateTime.Now;
        proposition.IdActiviteCreee = activite.Id;

        var instantane = ServiceArchive.InstantaneComplet(
            activite, traductions, Array.Empty<ValeurChampSupplementaire>());
        _archive.Ajouter(db, ServiceArchive.Creation, ServiceArchive.TypeActivite, activite.Id, new
        {
            IdProposition = proposition.Id,
            proposition.NomProposeur,
            proposition.PrenomProposeur,
            proposition.CourrielProposeur,
            proposition.TelephoneProposeur,
            Activite = instantane
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return activite.Id;
    }

    public const int LongueurMaxRaisonRefus = 1000;

    /// <summary>
    /// Refuse une proposition en attente et envoie la raison au proposeur par
    /// courriel. La proposition reste en base pour l'historique ; la raison
    /// est conservee dans l'archive.
    /// </summary>
    /// <exception cref="ArgumentException">Raison vide ou trop longue.</exception>
    public async Task<bool> RefuserAsync(int id, string raison)
    {
        raison = raison?.Trim() ?? "";

        if (raison.Length == 0)
            throw new ArgumentException("La raison du refus est obligatoire.", nameof(raison));

        if (raison.Length > LongueurMaxRaisonRefus)
            throw new ArgumentException($"La raison du refus depasse {LongueurMaxRaisonRefus} caracteres.", nameof(raison));

        if (!_etat.isModerateur) return false;

        using var db = await _factory.CreateDbContextAsync();

        int lignes = await db.PropositionsActivite
            .Where(p => p.Id == id && p.Statut == PropositionActivite.EnAttente)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Statut, PropositionActivite.Refusee)
                .SetProperty(p => p.DateTraitement, DateTime.Now));

        if (lignes == 0) return false;

        await _archive.EnregistrerAsync(ServiceArchive.Modification, "Proposition", id, new
        {
            Statut = new { avant = PropositionActivite.EnAttente, apres = PropositionActivite.Refusee },
            RaisonRefus = raison
        });

        var proposition = await db.PropositionsActivite.AsNoTracking().FirstAsync(p => p.Id == id);
        _notifications.NotifierRefusProposition(proposition, raison);

        return true;
    }

    // Seuls les champs de l'activite sont modifiables : le proposeur, le
    // statut et les dates restent ceux d'origine.
    private static void CopierChamps(PropositionActivite source, PropositionActivite cible)
    {
        cible.Titre = source.Titre?.Trim();
        cible.Description = source.Description?.Trim();
        cible.DateHeur = source.DateHeur;
        cible.Lieu = source.Lieu?.Trim();
        cible.CapaciteMax = source.CapaciteMax;
        cible.ImageRef = source.ImageRef;
    }
}
