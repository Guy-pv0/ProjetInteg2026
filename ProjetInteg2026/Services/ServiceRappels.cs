using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MySqlConnector;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

/// <summary>
/// Tache de fond : a intervalle regulier, envoie un rappel par courriel aux
/// citoyens inscrits a une activite qui approche (par defaut 3 jours et
/// 1 jour avant). Chaque envoi est consigne dans la table rappel.
/// </summary>
public class ServiceRappels : BackgroundService
{
    // Un rappel reste « EnCours » si l'application s'arrete pendant l'envoi :
    // passe ce delai, on considere qu'il a echoue et on le reprend.
    private static readonly TimeSpan DelaiReprise = TimeSpan.FromMinutes(30);

    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly IServiceScopeFactory _scopes;
    private readonly OptionsRappels _options;
    private readonly AdresseSite _adresse;
    private readonly ILogger<ServiceRappels> _journal;
    private readonly TimeZoneInfo _fuseau;

    public ServiceRappels(
        IDbContextFactory<AppDbContext> factory,
        IServiceScopeFactory scopes,
        IOptions<OptionsRappels> options,
        AdresseSite adresse,
        ILogger<ServiceRappels> journal)
    {
        _factory = factory;
        _scopes = scopes;
        _options = options.Value;
        _adresse = adresse;
        _journal = journal;
        _fuseau = TrouverFuseau(_options.FuseauHoraire);
    }

    protected override async Task ExecuteAsync(CancellationToken arret)
    {
        if (!_options.Actif)
        {
            _journal.LogInformation("Rappels desactives (Rappels:Actif = false)");
            return;
        }

        await _adresse.AttendreDemarrageAsync(arret);

        if (string.IsNullOrWhiteSpace(_adresse.Url))
        {
            _journal.LogError("Rappels desactives : adresse du site inconnue (Rappels:UrlSite), impossible de construire le lien d'annulation");
            return;
        }

        using var minuterie = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, _options.IntervalleMinutes)));

        do
        {
            try
            {
                await TraiterAsync(arret);
            }
            catch (Exception ex) when (!arret.IsCancellationRequested)
            {
                // Une erreur (base injoignable, table absente...) ne doit pas
                // arreter la tache : on reessaie au prochain passage.
                _journal.LogError(ex, "Verification des rappels impossible");
            }
        }
        while (await minuterie.WaitForNextTickAsync(arret));
    }

    private async Task TraiterAsync(CancellationToken arret)
    {
        // Les dates des activites sont en heure locale : on compare tout dans ce fuseau.
        var maintenant = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _fuseau);

        if (maintenant.Hour < _options.HeureDebut || maintenant.Hour >= _options.HeureFin)
        {
            return;
        }

        var delais = _options.DelaisJours
            .Where(d => d > 0)
            .Distinct()
            .OrderByDescending(d => d)
            .ToArray();

        if (delais.Length == 0)
        {
            return;
        }

        await using var db = await _factory.CreateDbContextAsync(arret);

        var horizon = maintenant.AddDays(delais[0]);

        var inscriptions = await db.Inscriptions
            .AsNoTracking()
            .Include(i => i.IdActiviteNavigation)
            .Include(i => i.IdCitoyenNavigation)
            // Une inscription provisoire (pas encore confirmee par courriel) n'a pas de rappel.
            .Where(i => i.IdActiviteNavigation.DateHeur > maintenant
                     && i.IdActiviteNavigation.DateHeur <= horizon
                     && i.Statut != Inscription.Provisoire
                     && i.IdCitoyenNavigation.Email != null)
            .ToListAsync(arret);

        if (inscriptions.Count == 0)
        {
            return;
        }

        var ids = inscriptions.Select(i => i.Id).ToList();

        var existants = await db.Rappels
            .AsNoTracking()
            .Where(r => ids.Contains(r.IdInscription))
            .ToListAsync(arret);

        var debutJournee = maintenant.Date;

        var envoyesAujourdhui = await db.Rappels
            .Where(r => r.Statut == Rappel.Envoye && r.DateEnvoi >= debutJournee)
            .GroupBy(r => r.Courriel)
            .Select(g => new { Courriel = g.Key, Nombre = g.Count() })
            .ToDictionaryAsync(x => x.Courriel, x => x.Nombre, StringComparer.OrdinalIgnoreCase, arret);

        foreach (var inscription in inscriptions.OrderBy(i => i.IdActiviteNavigation.DateHeur))
        {
            var activite = inscription.IdActiviteNavigation;
            var citoyen = inscription.IdCitoyenNavigation;

            var type = TypeApplicable(activite.DateHeur!.Value, inscription.DateInscription, maintenant, delais);

            if (type is null)
            {
                continue;
            }

            var existant = existants.FirstOrDefault(r => r.IdInscription == inscription.Id && r.TypeRappel == type);

            if (existant is not null && !PeutReprendre(existant, maintenant))
            {
                continue;
            }

            var courriel = citoyen.Email!;

            if (envoyesAujourdhui.GetValueOrDefault(courriel) >= _options.MaxParJourParCourriel)
            {
                _journal.LogInformation(
                    "Rappel {Type} pour {Courriel} reporte : limite de {Max} rappels par jour atteinte",
                    type, courriel, _options.MaxParJourParCourriel);
                continue;
            }

            var rappel = existant is null
                ? await ReserverAsync(inscription, type, courriel, maintenant, arret)
                : await ReprendreAsync(existant, maintenant, arret);

            // null : un autre poste qui partage la base s'en occupe deja.
            if (rappel is null)
            {
                continue;
            }

            if (await EnvoyerAsync(rappel, citoyen, activite, maintenant, arret))
            {
                envoyesAujourdhui[courriel] = envoyesAujourdhui.GetValueOrDefault(courriel) + 1;
            }
        }
    }

    /// <summary>
    /// Rappel a envoyer maintenant, ou null. Un seul delai s'applique a la
    /// fois : a 2 jours de l'activite, c'est encore le rappel J-3 (en retard),
    /// a 20 heures c'est le J-1. On ne rattrape donc jamais deux rappels d'un coup.
    /// </summary>
    private string? TypeApplicable(DateTime debut, DateTime? dateInscriptionUtc, DateTime maintenant, int[] delais)
    {
        var restant = debut - maintenant;

        // DateInscription est enregistree en UTC (voir Detail.razor).
        DateTime? inscritLe = dateInscriptionUtc is null
            ? null
            : TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(dateInscriptionUtc.Value, DateTimeKind.Utc), _fuseau);

        for (var i = 0; i < delais.Length; i++)
        {
            var delai = TimeSpan.FromDays(delais[i]);
            var suivant = i + 1 < delais.Length ? TimeSpan.FromDays(delais[i + 1]) : TimeSpan.Zero;

            if (restant > delai || restant <= suivant)
            {
                continue;
            }

            // Inscrit apres le moment prevu pour ce rappel : il a l'information
            // toute fraiche, on attend le rappel suivant au lieu d'en envoyer un tout de suite.
            if (inscritLe > debut - delai)
            {
                return null;
            }

            return $"J-{delais[i]}";
        }

        return null;
    }

    private bool PeutReprendre(Rappel rappel, DateTime maintenant) =>
        (rappel.Statut == Rappel.Echec && rappel.Tentatives < _options.MaxTentatives)
        || (rappel.Statut == Rappel.EnCours && rappel.DateDerniereTentative < maintenant - DelaiReprise);

    /// <summary>
    /// Cree la ligne du registre AVANT l'envoi. L'index unique
    /// (idInscription, typeRappel) fait office de verrou : si deux postes
    /// tentent le meme rappel, un seul reussit l'insertion.
    /// </summary>
    private async Task<Rappel?> ReserverAsync(
        Inscription inscription, string type, string courriel, DateTime maintenant, CancellationToken arret)
    {
        var rappel = new Rappel
        {
            IdInscription = inscription.Id,
            IdActivite = inscription.IdActivite,
            Courriel = courriel,
            TypeRappel = type,
            Statut = Rappel.EnCours,
            Tentatives = 0,
            JetonAnnulation = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            DateCreation = maintenant,
            DateDerniereTentative = maintenant
        };

        await using var db = await _factory.CreateDbContextAsync(arret);
        db.Rappels.Add(rappel);

        try
        {
            await db.SaveChangesAsync(arret);
            return rappel;
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
        {
            return null;
        }
    }

    /// <summary>Reprend un rappel echoue ; la condition du UPDATE sert de verrou.</summary>
    private async Task<Rappel?> ReprendreAsync(Rappel existant, DateTime maintenant, CancellationToken arret)
    {
        var limite = maintenant - DelaiReprise;
        var max = _options.MaxTentatives;

        await using var db = await _factory.CreateDbContextAsync(arret);

        var modifies = await db.Rappels
            .Where(r => r.Id == existant.Id
                     && ((r.Statut == Rappel.Echec && r.Tentatives < max)
                         || (r.Statut == Rappel.EnCours && r.DateDerniereTentative < limite)))
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Statut, Rappel.EnCours)
                .SetProperty(r => r.DateDerniereTentative, maintenant), arret);

        if (modifies == 0)
        {
            return null;
        }

        existant.Statut = Rappel.EnCours;
        existant.DateDerniereTentative = maintenant;
        return existant;
    }

    private async Task<bool> EnvoyerAsync(
        Rappel rappel, Citoyen citoyen, Activite activite, DateTime maintenant, CancellationToken arret)
    {
        var debut = activite.DateHeur!.Value;
        var titre = activite.Titre ?? "Activité";
        var quand = ModelesCourriel.Quand(debut, maintenant);
        var lien = $"{_adresse.Url}/AnnulerInscription?jeton={Uri.EscapeDataString(rappel.JetonAnnulation)}";
        var tentatives = rappel.Tentatives + 1;

        try
        {
            // ServiceCourriel est « scoped » : la tache de fond se cree sa propre portee.
            using var portee = _scopes.CreateScope();
            var courriel = portee.ServiceProvider.GetRequiredService<ServiceCourriel>();

            await courriel.EnvoyerAsync(
                rappel.Courriel,
                ModelesCourriel.SujetRappel(titre, quand),
                ModelesCourriel.Rappel(citoyen.Prenom ?? "", titre, debut, activite.Lieu, activite.Description, quand, lien));
        }
        catch (Exception ex) when (!arret.IsCancellationRequested)
        {
            _journal.LogWarning(ex,
                "Rappel {Type} de l'activite {IdActivite} a {Courriel} : echec de l'envoi (tentative {Tentative}/{Max})",
                rappel.TypeRappel, rappel.IdActivite, rappel.Courriel, tentatives, _options.MaxTentatives);

            await MarquerAsync(rappel.Id, Rappel.Echec, tentatives, null, ex.Message, CancellationToken.None);
            return false;
        }

        // CancellationToken.None : le courriel est parti, il faut le consigner
        // meme si l'application est en train de s'arreter.
        await MarquerAsync(rappel.Id, Rappel.Envoye, tentatives, maintenant, null, CancellationToken.None);

        _journal.LogInformation(
            "Rappel {Type} de l'activite {IdActivite} envoye a {Courriel}",
            rappel.TypeRappel, rappel.IdActivite, rappel.Courriel);

        return true;
    }

    private async Task MarquerAsync(
        int id, string statut, int tentatives, DateTime? dateEnvoi, string? erreur, CancellationToken arret)
    {
        await using var db = await _factory.CreateDbContextAsync(arret);

        await db.Rappels
            .Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Statut, statut)
                .SetProperty(r => r.Tentatives, tentatives)
                .SetProperty(r => r.DateEnvoi, dateEnvoi)
                .SetProperty(r => r.Erreur, erreur), arret);
    }

    private TimeZoneInfo TrouverFuseau(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            _journal.LogWarning("Fuseau horaire « {Fuseau} » introuvable : utilisation du fuseau du serveur", id);
            return TimeZoneInfo.Local;
        }
    }
}
