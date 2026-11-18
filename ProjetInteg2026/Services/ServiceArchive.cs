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
    public const string TypeActivite = "Activité";
    public const string ActeurTraductionAutomatique = "Système (traduction auto)";

    // Garde les accents lisibles dans la colonne details (pas de é).
    private static readonly JsonSerializerOptions _json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private static readonly JsonSerializerOptions _jsonRead = new()
    {
        PropertyNameCaseInsensitive = true
    };
    private static readonly HashSet<string> _champsActivite = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(Activite.Titre),
        nameof(Activite.Description),
        nameof(Activite.DateHeur),
        nameof(Activite.Lieu),
        nameof(Activite.CapaciteMax),
        nameof(Activite.ImageRef)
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
        Ajouter(db, action, typeEntite, idEntite, details);
        await db.SaveChangesAsync();
    }

    public void Ajouter(
        AppDbContext db,
        string action,
        string typeEntite,
        int? idEntite,
        object? details,
        string? identifiantAuteur = null,
        bool actionAutomatique = false)
    {
        db.Archives.Add(new Archive
        {
            DateAction = DateTime.Now,
            IdUtilisateur = actionAutomatique ? null : _etat.Utilisateur?.Id,
            Identifiant = identifiantAuteur ?? _etat.Utilisateur?.Identifiant,
            Action = action,
            TypeEntite = typeEntite,
            IdEntite = idEntite,
            Details = details is null ? null : JsonSerializer.Serialize(details, _json)
        });
    }

    public static bool EstModificationAnnulable(Archive entree)
    {
        if (entree.Action != Modification ||
            entree.TypeEntite != TypeActivite ||
            string.IsNullOrWhiteSpace(entree.Details))
            return false;

        try
        {
            using var document = JsonDocument.Parse(entree.Details);
            var details = document.RootElement;

            return EssayerLireSnapshots(details, out _, out _) ||
                   EssayerLireTraduction(details, out _, out _) ||
                   EssayerLireChangementsSimples(details, out _);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public async Task<bool> AnnulerModificationActiviteAsync(int idArchive)
    {
        if (!_etat.isAdmin)
            return false;

        await using var db = await _factory.CreateDbContextAsync();
        var entree = await db.Archives
            .AsNoTracking()
            .FirstOrDefaultAsync(item =>
                item.Id == idArchive &&
                item.Action == Modification &&
                item.TypeEntite == TypeActivite);

        if (entree?.IdEntite is not int idActivite ||
            !EstModificationAnnulable(entree) ||
            !await EstDerniereActionAsync(db, entree.Id, idActivite))
            return false;

        using var document = JsonDocument.Parse(entree.Details!);
        var details = document.RootElement;

        if (EssayerLireSnapshots(details, out var instantaneAvant, out var instantaneApres))
            return await AnnulerInstantaneAsync(db, entree.Id, idActivite, instantaneAvant!, instantaneApres!);

        if (EssayerLireTraduction(details, out var traductionAvant, out var traductionApres))
            return await AnnulerTraductionAsync(db, entree.Id, idActivite, traductionAvant, traductionApres);

        if (EssayerLireChangementsSimples(details, out var changements))
            return await AnnulerChangementsSimplesAsync(db, entree.Id, idActivite, changements);

        return false;
    }

    private async Task<bool> AnnulerInstantaneAsync(
        AppDbContext db,
        int idArchive,
        int idActivite,
        InstantaneActiviteJournal avant,
        InstantaneActiviteJournal apres)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await VerrouillerActiviteAsync(db, idActivite);

        if (!await EstDerniereActionAsync(db, idArchive, idActivite))
            return false;

        var activite = await db.Activites.FirstOrDefaultAsync(item => item.Id == idActivite);
        if (activite is null ||
            avant.Activite is null ||
            apres.Activite is null ||
            avant.Activite.Id != idActivite ||
            apres.Activite.Id != idActivite)
            return false;

        int inscriptions = await db.Inscriptions.CountAsync(item => item.IdActivite == idActivite);
        if (avant.Activite.CapaciteMax is int capacite && capacite < inscriptions)
            return false;

        var traductionsActuelles = await db.ActiviteTraductions
            .Where(item => item.IdActivite == idActivite)
            .ToListAsync();
        var valeursActuelles = await db.ValeurChampSupplementaire
            .Include(item => item.ChampSupplementaire)
            .Where(item => item.IdActivite == idActivite)
            .ToListAsync();
        var instantaneActuel = InstantaneComplet(activite, traductionsActuelles, valeursActuelles);

        if (!InstantanesIdentiques(instantaneActuel, apres))
            return false;

        var idsChamps = avant.ChampsSupplementaires
            .Select(item => item.IdChampSupplementaire)
            .Distinct()
            .ToList();
        var nomsChamps = await db.ChampSupplementaire
            .Where(champ => idsChamps.Contains(champ.Id))
            .ToDictionaryAsync(champ => champ.Id, champ => champ.Nom);

        if (nomsChamps.Count != idsChamps.Count)
            return false;

        activite.Titre = avant.Activite.Titre;
        activite.Description = avant.Activite.Description;
        activite.DateHeur = avant.Activite.DateHeur;
        activite.Lieu = avant.Activite.Lieu;
        activite.CapaciteMax = avant.Activite.CapaciteMax;
        activite.ImageRef = avant.Activite.ImageRef;

        var traductionsActuellesParCulture = traductionsActuelles.ToDictionary(item => item.Culture);
        var culturesRestaures = avant.Traductions.Select(item => item.Culture).ToHashSet();
        db.ActiviteTraductions.RemoveRange(
            traductionsActuelles.Where(item => !culturesRestaures.Contains(item.Culture)));

        var traductionsRestaures = new List<ActiviteTraduction>();
        foreach (var cible in avant.Traductions)
        {
            if (!traductionsActuellesParCulture.TryGetValue(cible.Culture, out var traduction))
            {
                traduction = new ActiviteTraduction
                {
                    IdActivite = idActivite,
                    Culture = cible.Culture
                };
                db.ActiviteTraductions.Add(traduction);
            }

            traduction.Titre = cible.Titre;
            traduction.Description = cible.Description;
            traductionsRestaures.Add(traduction);
        }

        var valeursActuellesParChamp = valeursActuelles.ToDictionary(item => item.IdChampSupplementaire);
        var idsChampsRestaures = avant.ChampsSupplementaires
            .Select(item => item.IdChampSupplementaire)
            .ToHashSet();
        db.ValeurChampSupplementaire.RemoveRange(
            valeursActuelles.Where(item => !idsChampsRestaures.Contains(item.IdChampSupplementaire)));

        var valeursRestaures = new List<ValeurChampSupplementaire>();
        foreach (var cible in avant.ChampsSupplementaires)
        {
            if (!valeursActuellesParChamp.TryGetValue(cible.IdChampSupplementaire, out var valeur))
            {
                valeur = new ValeurChampSupplementaire
                {
                    IdActivite = idActivite,
                    IdChampSupplementaire = cible.IdChampSupplementaire
                };
                db.ValeurChampSupplementaire.Add(valeur);
            }

            valeur.ValeurTexte = cible.ValeurTexte;
            valeur.ValeurNombre = cible.ValeurNombre;
            valeur.ValeurDate = cible.ValeurDate;
            valeur.ValeurBool = cible.ValeurBool;
            valeursRestaures.Add(valeur);
        }

        var instantaneRestaure = InstantaneComplet(
            activite, traductionsRestaures, valeursRestaures, nomsChamps);
        Ajouter(db, Modification, TypeActivite, idActivite, new
        {
            avant = instantaneActuel,
            apres = instantaneRestaure,
            AnnuleArchiveId = idArchive
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    private async Task<bool> AnnulerTraductionAsync(
        AppDbContext db,
        int idArchive,
        int idActivite,
        TraductionActiviteJournal? avant,
        TraductionActiviteJournal? apres)
    {
        string? culture = apres?.Culture ?? avant?.Culture;
        if (string.IsNullOrWhiteSpace(culture))
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync();
        await VerrouillerActiviteAsync(db, idActivite);

        if (!await EstDerniereActionAsync(db, idArchive, idActivite))
            return false;

        if (!await db.Activites.AnyAsync(item => item.Id == idActivite))
            return false;

        var traductionActuelle = await db.ActiviteTraductions
            .FirstOrDefaultAsync(item => item.IdActivite == idActivite && item.Culture == culture);
        var instantaneActuel = traductionActuelle is null
            ? null
            : new TraductionActiviteJournal
            {
                Culture = traductionActuelle.Culture,
                Titre = traductionActuelle.Titre,
                Description = traductionActuelle.Description
            };

        if (!InstantanesIdentiques(instantaneActuel, apres) ||
            InstantanesIdentiques(avant, apres))
            return false;

        if (avant is null)
        {
            if (traductionActuelle is not null)
                db.ActiviteTraductions.Remove(traductionActuelle);
        }
        else if (traductionActuelle is null)
        {
            db.ActiviteTraductions.Add(new ActiviteTraduction
            {
                IdActivite = idActivite,
                Culture = avant.Culture,
                Titre = avant.Titre,
                Description = avant.Description
            });
        }
        else
        {
            traductionActuelle.Titre = avant.Titre;
            traductionActuelle.Description = avant.Description;
        }

        Ajouter(db, Modification, TypeActivite, idActivite, new
        {
            Traduction = new { avant = instantaneActuel, apres = avant },
            AnnuleArchiveId = idArchive
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    private async Task<bool> AnnulerChangementsSimplesAsync(
        AppDbContext db,
        int idArchive,
        int idActivite,
        IReadOnlyDictionary<string, ChangementChampJournal> changements)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await VerrouillerActiviteAsync(db, idActivite);

        if (!await EstDerniereActionAsync(db, idArchive, idActivite))
            return false;

        var activite = await db.Activites.FirstOrDefaultAsync(item => item.Id == idActivite);
        if (activite is null)
            return false;

        foreach (var changement in changements)
        {
            if (!ValeurChampCorrespond(activite, changement.Key, changement.Value.Apres))
                return false;
        }

        var traductions = await db.ActiviteTraductions
            .Where(item => item.IdActivite == idActivite)
            .ToListAsync();
        var valeurs = await db.ValeurChampSupplementaire
            .Include(item => item.ChampSupplementaire)
            .Where(item => item.IdActivite == idActivite)
            .ToListAsync();
        var instantaneAvant = InstantaneComplet(activite, traductions, valeurs);

        foreach (var changement in changements)
            AppliquerValeurChamp(activite, changement.Key, changement.Value.Avant);

        var instantaneApres = InstantaneComplet(activite, traductions, valeurs);
        Ajouter(db, Modification, TypeActivite, idActivite, new
        {
            avant = instantaneAvant,
            apres = instantaneApres,
            AnnuleArchiveId = idArchive
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    private static async Task VerrouillerActiviteAsync(AppDbContext db, int idActivite) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT id FROM activite WHERE id = {idActivite} FOR UPDATE");

    private static async Task<bool> EstDerniereActionAsync(AppDbContext db, int idArchive, int idActivite)
    {
        int derniereAction = await db.Archives
            .Where(item => item.TypeEntite == TypeActivite && item.IdEntite == idActivite)
            .OrderByDescending(item => item.DateAction)
            .ThenByDescending(item => item.Id)
            .Select(item => item.Id)
            .FirstOrDefaultAsync();

        return derniereAction == idArchive;
    }

    private static bool EssayerLireSnapshots(
        JsonElement details,
        out InstantaneActiviteJournal? avant,
        out InstantaneActiviteJournal? apres)
    {
        avant = null;
        apres = null;
        if (!EssayerLirePaire(details, out avant, out apres))
            return false;

        return avant?.Activite is not null && apres?.Activite is not null;
    }

    private static bool EssayerLireTraduction(
        JsonElement details,
        out TraductionActiviteJournal? avant,
        out TraductionActiviteJournal? apres)
    {
        avant = null;
        apres = null;
        return EssayerLirePropriete(details, "Traduction", out var traduction) &&
               EssayerLirePaire(traduction, out avant, out apres) &&
               (avant is null || !string.IsNullOrWhiteSpace(avant.Culture)) &&
               (apres is null || !string.IsNullOrWhiteSpace(apres.Culture));
    }

    private static bool EssayerLirePaire<T>(
        JsonElement details,
        out T? avant,
        out T? apres) where T : class
    {
        avant = null;
        apres = null;
        if (!EssayerLirePropriete(details, "avant", out var valeurAvant) ||
            !EssayerLirePropriete(details, "apres", out var valeurApres))
            return false;

        avant = valeurAvant.ValueKind == JsonValueKind.Null
            ? null
            : valeurAvant.Deserialize<T>(_jsonRead);
        apres = valeurApres.ValueKind == JsonValueKind.Null
            ? null
            : valeurApres.Deserialize<T>(_jsonRead);
        return true;
    }

    private static bool EssayerLireChangementsSimples(
        JsonElement details,
        out Dictionary<string, ChangementChampJournal> changements)
    {
        changements = new Dictionary<string, ChangementChampJournal>(StringComparer.OrdinalIgnoreCase);
        if (details.ValueKind != JsonValueKind.Object)
            return false;

        foreach (var propriete in details.EnumerateObject())
        {
            if (!_champsActivite.Contains(propriete.Name) ||
                !EssayerLirePropriete(propriete.Value, "avant", out var avant) ||
                !EssayerLirePropriete(propriete.Value, "apres", out var apres))
                continue;

            changements[propriete.Name] = new ChangementChampJournal(avant.Clone(), apres.Clone());
        }

        return changements.Count > 0;
    }

    private static bool EssayerLirePropriete(JsonElement objet, string nom, out JsonElement valeur)
    {
        if (objet.ValueKind == JsonValueKind.Object)
        {
            foreach (var propriete in objet.EnumerateObject())
            {
                if (propriete.Name.Equals(nom, StringComparison.OrdinalIgnoreCase))
                {
                    valeur = propriete.Value;
                    return true;
                }
            }
        }

        valeur = default;
        return false;
    }

    private static bool ValeurChampCorrespond(Activite activite, string nom, JsonElement valeur) =>
        nom.ToLowerInvariant() switch
        {
            "titre" => activite.Titre == LireValeur<string?>(valeur),
            "description" => activite.Description == LireValeur<string?>(valeur),
            "dateheur" => activite.DateHeur == LireValeur<DateTime?>(valeur),
            "lieu" => activite.Lieu == LireValeur<string?>(valeur),
            "capacitemax" => activite.CapaciteMax == LireValeur<int?>(valeur),
            "imageref" => activite.ImageRef == LireValeur<string?>(valeur),
            _ => false
        };

    private static void AppliquerValeurChamp(Activite activite, string nom, JsonElement valeur)
    {
        switch (nom.ToLowerInvariant())
        {
            case "titre":
                activite.Titre = LireValeur<string?>(valeur);
                break;
            case "description":
                activite.Description = LireValeur<string?>(valeur);
                break;
            case "dateheur":
                activite.DateHeur = LireValeur<DateTime?>(valeur);
                break;
            case "lieu":
                activite.Lieu = LireValeur<string?>(valeur);
                break;
            case "capacitemax":
                activite.CapaciteMax = LireValeur<int?>(valeur);
                break;
            case "imageref":
                activite.ImageRef = LireValeur<string?>(valeur);
                break;
        }
    }

    private static T? LireValeur<T>(JsonElement valeur) =>
        valeur.ValueKind == JsonValueKind.Null ? default : valeur.Deserialize<T>(_jsonRead);

    private sealed record ChangementChampJournal(JsonElement Avant, JsonElement Apres);

    private sealed class InstantaneActiviteJournal
    {
        public ActiviteJournal? Activite { get; set; }
        public List<TraductionActiviteJournal> Traductions { get; set; } = new();
        public List<ValeurChampSupplementaireJournal> ChampsSupplementaires { get; set; } = new();
    }

    private sealed class ActiviteJournal
    {
        public int Id { get; set; }
        public string? Titre { get; set; }
        public string? Description { get; set; }
        public DateTime? DateHeur { get; set; }
        public string? Lieu { get; set; }
        public int? CapaciteMax { get; set; }
        public string? ImageRef { get; set; }
    }

    private sealed class TraductionActiviteJournal
    {
        public string Culture { get; set; } = "";
        public string Titre { get; set; } = "";
        public string Description { get; set; } = "";
    }

    private sealed class ValeurChampSupplementaireJournal
    {
        public int IdChampSupplementaire { get; set; }
        public string? Nom { get; set; }
        public string? ValeurTexte { get; set; }
        public decimal? ValeurNombre { get; set; }
        public DateTime? ValeurDate { get; set; }
        public bool ValeurBool { get; set; }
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

    public static object InstantaneComplet(
        Activite activite,
        IEnumerable<ActiviteTraduction> traductions,
        IEnumerable<ValeurChampSupplementaire> valeursSupplementaires,
        IReadOnlyDictionary<int, string>? nomsChampsSupplementaires = null) => new
    {
        Activite = Instantane(activite),
        Traductions = traductions
            .OrderBy(traduction => traduction.Culture)
            .Select(traduction => new
            {
                traduction.Culture,
                traduction.Titre,
                traduction.Description
            })
            .ToList(),
        ChampsSupplementaires = valeursSupplementaires
            .OrderBy(valeur => valeur.IdChampSupplementaire)
            .Select(valeur => new
            {
                valeur.IdChampSupplementaire,
                Nom = nomsChampsSupplementaires != null &&
                      nomsChampsSupplementaires.TryGetValue(valeur.IdChampSupplementaire, out var nom)
                    ? nom
                    : valeur.ChampSupplementaire?.Nom,
                valeur.ValeurTexte,
                valeur.ValeurNombre,
                valeur.ValeurDate,
                valeur.ValeurBool
            })
            .ToList()
    };

    public static bool InstantanesIdentiques(object? avant, object? apres) =>
        JsonSerializer.Serialize(avant, _json) == JsonSerializer.Serialize(apres, _json);
}
