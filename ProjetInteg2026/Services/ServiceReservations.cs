using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public enum ResultatReservation
{
    /// <summary>Une place est gardee le temps de remplir le formulaire.</summary>
    Reservee,

    /// <summary>Toutes les places sont prises ou reservees : le formulaire mene a la liste d'attente.</summary>
    Complete,

    /// <summary>Activite introuvable ou deja commencee.</summary>
    Fermee
}

public sealed record Reservation(ResultatReservation Resultat, string? Jeton = null, DateTime? ExpirationUtc = null);

public enum ResultatDemande
{
    Inscrit,

    /// <summary>
    /// Place gardee de facon provisoire (citoyen non connecte) : un courriel
    /// avec le lien de confirmation lui a ete envoye.
    /// </summary>
    ConfirmationRequise,

    EnAttente,
    DejaInscrit,
    DejaEnAttente,

    /// <summary>La reservation a expire et il n'y a plus de place : il faut passer par la liste d'attente.</summary>
    ReservationExpiree,

    Fermee
}

public sealed record Demande(ResultatDemande Resultat, int? IdInscription = null, int? Position = null);

/// <summary>Issue du clic sur le lien « Confirmer mon inscription ».</summary>
public enum ResultatConfirmation
{
    Confirmee,
    DejaConfirmee,

    /// <summary>Delai depasse : la place a ete (ou va etre) donnee au suivant.</summary>
    Expiree,

    /// <summary>L'activite a deja commence.</summary>
    Fermee
}

public sealed record EtatPlaces(int Capacite, int Inscrits, int Reservees, int EnAttente)
{
    public int Restantes => Math.Max(0, Capacite - Inscrits - Reservees);
}

/// <summary>Participant retire faute de places, avec sa position dans la liste d'attente.</summary>
public sealed record RetraitFautePlaces(Inscription Inscription, int Position);

/// <param name="Reussie">
/// Faux si les inscriptions choisies ne correspondent plus au nombre de
/// personnes en trop (quelqu'un s'est inscrit ou desinscrit entre-temps) :
/// rien n'a change, il faut refaire la selection.
/// </param>
/// <param name="EnTrop">Nombre de personnes a retirer selon l'etat actuel.</param>
public sealed record ReductionCapacite(bool Reussie, int EnTrop, IReadOnlyList<RetraitFautePlaces> Retraits);

/// <summary>
/// Places des activites : reservation temporaire pendant que le formulaire
/// est rempli, inscription, et liste d'attente (premier arrive, premier servi).
///
/// Une inscription faite sans etre connecte (ou une place donnee a une
/// personne de la liste d'attente sans compte valide) est provisoire : elle
/// garde la place pendant MinutesConfirmation, le temps de cliquer sur le
/// lien du courriel. Sinon elle est supprimee et la place passe au suivant.
///
/// Chaque operation qui attribue une place se fait dans une transaction qui
/// verrouille la ligne de l'activite (SELECT ... FOR UPDATE) : deux personnes,
/// meme sur deux postes differents, ne peuvent pas obtenir la meme place.
/// </summary>
public class ServiceReservations
{
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly IServiceScopeFactory _scopes;
    private readonly JetonsInscription _jetons;
    private readonly OptionsReservations _options;
    private readonly AdresseSite _adresse;
    private readonly ILogger<ServiceReservations> _journal;

    public ServiceReservations(
        IDbContextFactory<AppDbContext> factory,
        IServiceScopeFactory scopes,
        JetonsInscription jetons,
        IOptions<OptionsReservations> options,
        AdresseSite adresse,
        ILogger<ServiceReservations> journal)
    {
        _factory = factory;
        _scopes = scopes;
        _jetons = jetons;
        _options = options.Value;
        // Les promotions se font souvent en tache de fond, sans page ouverte :
        // AdresseSite donne une adresse ou le serveur ecoute vraiment.
        _adresse = adresse;
        _journal = journal;
    }

    public TimeSpan DureeReservation => TimeSpan.FromMinutes(Math.Max(1, _options.MinutesReservation));

    /// <summary>Temps pour cliquer sur le lien du courriel avant que la place provisoire soit liberee.</summary>
    public TimeSpan DureeConfirmation => TimeSpan.FromMinutes(Math.Max(1, _options.MinutesConfirmation));

    /// <summary>
    /// Leve (avec l'id de l'activite) apres chaque changement de places :
    /// reservation, liberation, inscription, liste d'attente. Les pages
    /// ouvertes s'y abonnent pour rafraichir le nombre de places en direct.
    /// </summary>
    public event Action<int>? PlacesModifiees;

    /// <summary>Places prises (inscriptions + reservations actives) par activite, pour l'accueil.</summary>
    public async Task<Dictionary<int, int>> ObtenirPlacesPrisesAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var maintenant = DateTime.UtcNow;

        var prises = await db.Inscriptions
            .GroupBy(i => i.IdActivite)
            .Select(g => new { IdActivite = g.Key, Nombre = g.Count() })
            .ToDictionaryAsync(x => x.IdActivite, x => x.Nombre);

        var reservees = await db.ReservationsPlace
            .Where(r => r.DateExpiration > maintenant)
            .GroupBy(r => r.IdActivite)
            .Select(g => new { IdActivite = g.Key, Nombre = g.Count() })
            .ToListAsync();

        foreach (var r in reservees)
            prises[r.IdActivite] = prises.GetValueOrDefault(r.IdActivite) + r.Nombre;

        return prises;
    }

    public async Task<EtatPlaces> ObtenirEtatAsync(int idActivite)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var maintenant = DateTime.UtcNow;

        var capacite = await db.Activites
            .Where(a => a.Id == idActivite)
            .Select(a => a.CapaciteMax)
            .FirstOrDefaultAsync() ?? 0;

        return new EtatPlaces(
            capacite,
            await db.Inscriptions.CountAsync(i => i.IdActivite == idActivite),
            await db.ReservationsPlace.CountAsync(r => r.IdActivite == idActivite && r.DateExpiration > maintenant),
            await db.ListeAttente.CountAsync(l => l.IdActivite == idActivite));
    }

    /// <summary>
    /// Appele au clic sur « S'inscrire ». Garde une place si possible ; sinon
    /// le formulaire servira a rejoindre la liste d'attente.
    /// </summary>
    /// <param name="jetonActuel">Reservation deja obtenue par ce formulaire (rouvert), s'il y a lieu.</param>
    public Task<Reservation> ReserverAsync(int idActivite, string? jetonActuel = null) =>
        EnTransactionAsync(idActivite, async (db, activite, promues) =>
        {
            if (EstFermee(activite))
                return new Reservation(ResultatReservation.Fermee);

            // Les places liberees vont d'abord a la liste d'attente.
            await PromouvoirDansTransactionAsync(db, activite!, promues);

            var maintenant = DateTime.UtcNow;

            if (!string.IsNullOrEmpty(jetonActuel))
            {
                // On ne prolonge pas : rouvrir le formulaire ne doit pas permettre de garder une place indefiniment.
                var existante = await db.ReservationsPlace.FirstOrDefaultAsync(r =>
                    r.Jeton == jetonActuel && r.IdActivite == idActivite && r.DateExpiration > maintenant);

                if (existante is not null)
                    return new Reservation(ResultatReservation.Reservee, existante.Jeton, existante.DateExpiration);
            }

            // Premier arrive, premier servi : personne ne passe devant la liste d'attente.
            if (await db.ListeAttente.AnyAsync(l => l.IdActivite == idActivite)
                || await PlacesLibresAsync(db, activite!) <= 0)
            {
                return new Reservation(ResultatReservation.Complete);
            }

            var reservation = new ReservationPlace
            {
                IdActivite = idActivite,
                Jeton = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
                DateCreation = maintenant,
                DateExpiration = maintenant + DureeReservation
            };

            db.ReservationsPlace.Add(reservation);
            await db.SaveChangesAsync();

            return new Reservation(ResultatReservation.Reservee, reservation.Jeton, reservation.DateExpiration);
        });

    /// <summary>Formulaire ferme sans etre soumis : la place revient au suivant.</summary>
    public async Task LibererAsync(string? jeton)
    {
        if (string.IsNullOrEmpty(jeton))
            return;

        int? idActivite;

        await using (var db = await _factory.CreateDbContextAsync())
        {
            idActivite = await db.ReservationsPlace
                .Where(r => r.Jeton == jeton)
                .Select(r => (int?)r.IdActivite)
                .FirstOrDefaultAsync();

            if (idActivite is null)
                return;

            await db.ReservationsPlace.Where(r => r.Jeton == jeton).ExecuteDeleteAsync();
        }

        await PromouvoirAsync(idActivite.Value);
    }

    /// <summary>
    /// Soumission du formulaire avec une reservation. Un citoyen connecte
    /// (<paramref name="courrielCompte"/> fourni) est inscrit tout de suite ;
    /// sinon l'inscription est provisoire et un courriel de confirmation part.
    /// </summary>
    public async Task<Demande> ConfirmerAsync(int idActivite, string jeton, Citoyen formulaire, string? courrielCompte)
    {
        var demande = await ConfirmerDansTransactionAsync(idActivite, jeton, formulaire, courrielCompte);
        DemanderConfirmationSiRequise(demande);
        return demande;
    }

    private Task<Demande> ConfirmerDansTransactionAsync(int idActivite, string jeton, Citoyen formulaire, string? courrielCompte) =>
        EnTransactionAsync(idActivite, async (db, activite, promues) =>
        {
            if (EstFermee(activite))
                return new Demande(ResultatDemande.Fermee);

            var maintenant = DateTime.UtcNow;

            // Quelle que soit l'issue, la reservation a servi : on la retire
            // tout de suite pour qu'elle ne soit pas comptee dans les places prises.
            var reservation = await db.ReservationsPlace
                .FirstOrDefaultAsync(r => r.Jeton == jeton && r.IdActivite == idActivite);
            var reservationValide = reservation is not null && reservation.DateExpiration > maintenant;

            if (reservation is not null)
            {
                db.ReservationsPlace.Remove(reservation);
                await db.SaveChangesAsync();
            }

            var citoyen = await TrouverOuCreerCitoyenAsync(db, formulaire, courrielCompte);

            if (await InscriptionExistanteAsync(db, idActivite, citoyen.Id, courrielCompte) is { } dejaLa)
                return dejaLa;

            if (reservationValide)
            {
                // Garde-fou si la capacite a ete reduite pendant que le formulaire etait ouvert.
                var inscrits = await db.Inscriptions.CountAsync(i => i.IdActivite == idActivite);
                if (inscrits >= (activite!.CapaciteMax ?? 0))
                    return new Demande(ResultatDemande.ReservationExpiree);
            }
            else
            {
                // Reservation expiree : la place est peut-etre encore libre, mais
                // les personnes deja en liste d'attente passent avant.
                await PromouvoirDansTransactionAsync(db, activite!, promues);

                var quelquUnAttend = await db.ListeAttente
                    .AnyAsync(l => l.IdActivite == idActivite && l.IdCitoyen != citoyen.Id);

                if (quelquUnAttend || await PlacesLibresAsync(db, activite!) <= 0)
                    return new Demande(ResultatDemande.ReservationExpiree);
            }

            var attente = await db.ListeAttente
                .FirstOrDefaultAsync(l => l.IdActivite == idActivite && l.IdCitoyen == citoyen.Id);
            if (attente is not null)
                db.ListeAttente.Remove(attente);

            var confirmee = courrielCompte is not null;
            var inscription = NouvelleInscription(idActivite, citoyen.Id, confirmee);
            db.Inscriptions.Add(inscription);
            await db.SaveChangesAsync();

            return new Demande(confirmee ? ResultatDemande.Inscrit : ResultatDemande.ConfirmationRequise, inscription.Id);
        });

    /// <summary>
    /// Soumission du formulaire quand l'activite est complete. Si une place
    /// est libre (et que personne n'attend avant), l'inscription est immediate.
    /// </summary>
    public async Task<Demande> RejoindreListeAttenteAsync(int idActivite, Citoyen formulaire, string? courrielCompte)
    {
        var demande = await RejoindreListeAttenteDansTransactionAsync(idActivite, formulaire, courrielCompte);
        DemanderConfirmationSiRequise(demande);
        return demande;
    }

    private Task<Demande> RejoindreListeAttenteDansTransactionAsync(int idActivite, Citoyen formulaire, string? courrielCompte) =>
        EnTransactionAsync(idActivite, async (db, activite, promues) =>
        {
            if (EstFermee(activite))
                return new Demande(ResultatDemande.Fermee);

            var citoyen = await TrouverOuCreerCitoyenAsync(db, formulaire, courrielCompte);

            if (await InscriptionExistanteAsync(db, idActivite, citoyen.Id, courrielCompte) is { } dejaLa)
                return dejaLa;

            var demande = await db.ListeAttente
                .FirstOrDefaultAsync(l => l.IdActivite == idActivite && l.IdCitoyen == citoyen.Id);

            if (demande is not null)
                return new Demande(ResultatDemande.DejaEnAttente, Position: await PositionAsync(db, demande));

            demande = new ListeAttente
            {
                IdActivite = idActivite,
                IdCitoyen = citoyen.Id,
                DateDemande = DateTime.UtcNow
            };
            db.ListeAttente.Add(demande);
            await db.SaveChangesAsync();

            // Une place a pu se liberer entre-temps : on sert la liste dans l'ordre.
            await PromouvoirDansTransactionAsync(db, activite!, promues);

            var propre = await db.Inscriptions
                .FirstOrDefaultAsync(i => i.IdActivite == idActivite && i.IdCitoyen == citoyen.Id);

            if (propre is not null)
            {
                // La personne est sur la page : pas de courriel « une place s'est liberee ».
                promues.Remove(propre.Id);

                // C'est la regle du formulaire qui s'applique (connecte ou non),
                // pas celle de la liste d'attente (compte valide ou non).
                var confirmee = courrielCompte is not null;
                propre.Statut = confirmee ? Inscription.Confirmee : Inscription.Provisoire;
                propre.DateExpirationConfirmation = confirmee ? null : DateTime.UtcNow + DureeConfirmation;
                await db.SaveChangesAsync();

                return new Demande(confirmee ? ResultatDemande.Inscrit : ResultatDemande.ConfirmationRequise, propre.Id);
            }

            return new Demande(ResultatDemande.EnAttente, Position: await PositionAsync(db, demande));
        });

    /// <summary>
    /// Donne les places libres aux premieres personnes de la liste d'attente.
    /// A appeler apres une annulation ; la tache de fond s'occupe des reservations expirees.
    /// </summary>
    /// <returns>Nombre de personnes inscrites depuis la liste d'attente.</returns>
    public async Task<int> PromouvoirAsync(int idActivite)
    {
        try
        {
            return await EnTransactionAsync(idActivite, async (db, activite, promues) =>
            {
                if (activite is not null)
                    await PromouvoirDansTransactionAsync(db, activite, promues);

                return promues.Count;
            });
        }
        catch (Exception ex)
        {
            // Une annulation ne doit jamais echouer a cause de la liste d'attente :
            // la tache de fond reessaiera.
            _journal.LogError(ex, "Promotion de la liste d'attente de l'activite {IdActivite} impossible", idActivite);
            return 0;
        }
    }

    /// <summary>
    /// Nombre d'inscrits a retirer si la capacite passe a <paramref name="nouvelleCapacite"/>.
    /// Toujours 0 pour une activite commencee : il n'y a plus de liste d'attente.
    /// </summary>
    public async Task<int> CompterEnTropAsync(int idActivite, int nouvelleCapacite)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var activite = await db.Activites.AsNoTracking().FirstOrDefaultAsync(a => a.Id == idActivite);
        return await EnTropAsync(db, activite, nouvelleCapacite);
    }

    /// <summary>
    /// Change la capacite d'une activite. Si elle devient inferieure au nombre
    /// d'inscrits, les inscriptions choisies par le gestionnaire sont retirees
    /// et ces personnes passent en tete de la liste d'attente (dans leur ordre
    /// d'inscription) : elles recuperent les premieres places qui se liberent.
    ///
    /// Tout se fait sous le verrou de l'activite : la tache de fond ne peut pas
    /// les reinscrire entre le retrait et la baisse de capacite.
    /// </summary>
    /// <param name="idsInscriptions">Exactement le nombre de personnes en trop.</param>
    public Task<ReductionCapacite> ReduireCapaciteAsync(int idActivite, int nouvelleCapacite, IReadOnlyCollection<int> idsInscriptions) =>
        EnTransactionAsync(idActivite, async (db, activite, promues) =>
        {
            if (activite is null)
                return new ReductionCapacite(false, 0, []);

            var enTrop = await EnTropAsync(db, activite, nouvelleCapacite);

            var aRetirer = await db.Inscriptions
                .Include(i => i.IdActiviteNavigation)
                .Include(i => i.IdCitoyenNavigation)
                .Where(i => i.IdActivite == idActivite && idsInscriptions.Contains(i.Id))
                .OrderBy(i => i.DateInscription)
                .ThenBy(i => i.Id)
                .ToListAsync();

            // La liste a change depuis l'ouverture de la fenetre : on ne devine pas.
            if (aRetirer.Count != enTrop || idsInscriptions.Count != enTrop)
                return new ReductionCapacite(false, enTrop, []);

            activite.CapaciteMax = nouvelleCapacite;

            if (aRetirer.Count == 0)
            {
                await db.SaveChangesAsync();
                return new ReductionCapacite(true, 0, []);
            }

            // Devant la premiere demande actuelle : priorite sur ceux qui attendaient deja.
            var premiere = await db.ListeAttente
                .Where(l => l.IdActivite == idActivite)
                .OrderBy(l => l.DateDemande)
                .Select(l => (DateTime?)l.DateDemande)
                .FirstOrDefaultAsync();
            var debut = (premiere ?? DateTime.UtcNow).AddSeconds(-aRetirer.Count);

            var idsCitoyens = aRetirer.Select(i => i.IdCitoyen).ToList();
            var dejaEnAttente = await db.ListeAttente
                .Where(l => l.IdActivite == idActivite && idsCitoyens.Contains(l.IdCitoyen))
                .ToListAsync();
            db.ListeAttente.RemoveRange(dejaEnAttente);

            for (var rang = 0; rang < aRetirer.Count; rang++)
            {
                db.Inscriptions.Remove(aRetirer[rang]);
                db.ListeAttente.Add(new ListeAttente
                {
                    IdActivite = idActivite,
                    IdCitoyen = aRetirer[rang].IdCitoyen,
                    DateDemande = debut.AddSeconds(rang)
                });
            }

            await db.SaveChangesAsync();

            return new ReductionCapacite(true, 0,
                aRetirer.Select((inscription, rang) => new RetraitFautePlaces(inscription, rang + 1)).ToList());
        });

    private static async Task<int> EnTropAsync(AppDbContext db, Activite? activite, int nouvelleCapacite)
    {
        if (EstFermee(activite))
            return 0;

        var inscrits = await db.Inscriptions.CountAsync(i => i.IdActivite == activite!.Id);
        return Math.Max(0, inscrits - Math.Max(0, nouvelleCapacite));
    }

    /// <summary>
    /// Passage de la tache de fond : listes d'attente des activites commencees,
    /// reservations expirees et places liberees.
    /// </summary>
    public async Task TraiterAsync(CancellationToken arret = default)
    {
        await FermerListesAttenteAsync(arret);

        // Inscriptions provisoires non confirmees a temps : leur place se libere.
        var confirmationsExpirees = await ExpirerConfirmationsAsync(arret);

        List<int> ids;

        await using (var db = await _factory.CreateDbContextAsync(arret))
        {
            var maintenant = DateTime.UtcNow;
            var maintenantLocal = DateTime.Now;

            var expirees = await db.ReservationsPlace
                .Where(r => r.DateExpiration <= maintenant)
                .Select(r => r.IdActivite)
                .Distinct()
                .ToListAsync(arret);

            var avecAttente = await db.ListeAttente
                .Where(l => l.IdActiviteNavigation.DateHeur > maintenantLocal)
                .Select(l => l.IdActivite)
                .Distinct()
                .ToListAsync(arret);

            ids = expirees.Union(avecAttente).Union(confirmationsExpirees).ToList();
        }

        foreach (var id in ids)
        {
            arret.ThrowIfCancellationRequested();
            await PromouvoirAsync(id);
        }
    }

    /// <summary>
    /// Clic sur le lien du courriel : l'inscription provisoire devient
    /// confirmee, si le delai n'est pas depasse.
    /// </summary>
    public async Task<ResultatConfirmation> ConfirmerInscriptionAsync(int idInscription)
    {
        int idActivite;

        await using (var db = await _factory.CreateDbContextAsync())
        {
            var inscription = await db.Inscriptions
                .AsNoTracking()
                .Include(i => i.IdActiviteNavigation)
                .FirstOrDefaultAsync(i => i.Id == idInscription);

            // Supprimee par la tache de fond : le delai etait depasse.
            if (inscription is null)
                return ResultatConfirmation.Expiree;

            if (inscription.Statut != Inscription.Provisoire)
                return ResultatConfirmation.DejaConfirmee;

            if (EstFermee(inscription.IdActiviteNavigation))
                return ResultatConfirmation.Fermee;

            // Conditionnel et atomique : si la tache de fond vient de la
            // supprimer (ou si un autre onglet l'a confirmee), rien ne change.
            var maintenant = DateTime.UtcNow;
            var confirmees = await db.Inscriptions
                .Where(i => i.Id == idInscription
                         && i.Statut == Inscription.Provisoire
                         && i.DateExpirationConfirmation > maintenant)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.Statut, Inscription.Confirmee)
                    .SetProperty(i => i.DateExpirationConfirmation, (DateTime?)null));

            if (confirmees == 0)
            {
                var statut = await db.Inscriptions
                    .Where(i => i.Id == idInscription)
                    .Select(i => i.Statut)
                    .FirstOrDefaultAsync();

                return statut == Inscription.Confirmee ? ResultatConfirmation.DejaConfirmee : ResultatConfirmation.Expiree;
            }

            idActivite = inscription.IdActivite;
        }

        Signaler(idActivite);
        return ResultatConfirmation.Confirmee;
    }

    /// <summary>
    /// Supprime les inscriptions provisoires dont le delai de confirmation est
    /// depasse et avise les personnes par courriel.
    /// </summary>
    /// <returns>Activites dont une place vient de se liberer.</returns>
    public async Task<List<int>> ExpirerConfirmationsAsync(CancellationToken arret = default)
    {
        var avis = new List<(string Courriel, string Prenom, string Titre, DateTime? Debut, string? Lieu, int IdActivite)>();
        var activites = new List<int>();
        var nombre = 0;

        await using (var db = await _factory.CreateDbContextAsync(arret))
        {
            var maintenant = DateTime.UtcNow;

            var expirees = await db.Inscriptions
                .AsNoTracking()
                .Include(i => i.IdActiviteNavigation)
                .Include(i => i.IdCitoyenNavigation)
                .Where(i => i.Statut == Inscription.Provisoire
                         && i.DateExpirationConfirmation != null
                         && i.DateExpirationConfirmation <= maintenant)
                .ToListAsync(arret);

            foreach (var inscription in expirees)
            {
                // Conditionnel : la personne a peut-etre confirme a l'instant.
                var supprimees = await db.Inscriptions
                    .Where(i => i.Id == inscription.Id
                             && i.Statut == Inscription.Provisoire
                             && i.DateExpirationConfirmation <= maintenant)
                    .ExecuteDeleteAsync(arret);

                if (supprimees == 0)
                    continue;

                nombre++;
                if (!activites.Contains(inscription.IdActivite))
                    activites.Add(inscription.IdActivite);

                var citoyen = inscription.IdCitoyenNavigation;
                var activite = inscription.IdActiviteNavigation;

                // Activite deja commencee : un « reinscrivez-vous » n'aurait pas de sens.
                if (!string.IsNullOrWhiteSpace(citoyen.Email) && !EstFermee(activite))
                {
                    avis.Add((citoyen.Email, citoyen.Prenom ?? "", activite.Titre ?? "Activité",
                        activite.DateHeur, activite.Lieu, activite.Id));
                }
            }
        }

        if (activites.Count == 0)
            return activites;

        _journal.LogInformation("{Nombre} inscription(s) provisoire(s) expiree(s)", nombre);

        foreach (var id in activites)
            Signaler(id);

        using var portee = _scopes.CreateScope();
        var service = portee.ServiceProvider.GetRequiredService<ServiceCourriel>();

        foreach (var (courriel, prenom, titre, debut, lieu, idActivite) in avis)
        {
            try
            {
                await service.EnvoyerAsync(
                    courriel,
                    ModelesCourriel.SujetConfirmationExpiree(titre),
                    ModelesCourriel.ConfirmationExpiree(prenom, titre, debut, lieu, LienActivite(idActivite)));
            }
            catch (Exception ex)
            {
                _journal.LogError(ex, "Avis d'inscription non confirmee a {Destinataire} impossible", courriel);
            }
        }

        return activites;
    }

    /// <summary>
    /// L'activite a commence : les personnes encore en liste d'attente n'auront
    /// pas de place. On les retire de la liste et on les avise par courriel.
    /// </summary>
    /// <returns>Nombre de personnes avisees.</returns>
    public async Task<int> FermerListesAttenteAsync(CancellationToken arret = default)
    {
        List<(string Courriel, string Prenom, string Titre, DateTime? Debut, string? Lieu)> avis;
        List<int> activites;

        await using (var db = await _factory.CreateDbContextAsync(arret))
        {
            var maintenantLocal = DateTime.Now;

            var demandes = await db.ListeAttente
                .Include(l => l.IdActiviteNavigation)
                .Include(l => l.IdCitoyenNavigation)
                .Where(l => l.IdActiviteNavigation.DateHeur != null
                         && l.IdActiviteNavigation.DateHeur <= maintenantLocal)
                .ToListAsync(arret);

            if (demandes.Count == 0)
                return 0;

            avis = demandes
                .Where(d => !string.IsNullOrWhiteSpace(d.IdCitoyenNavigation.Email))
                .Select(d => (
                    d.IdCitoyenNavigation.Email!,
                    d.IdCitoyenNavigation.Prenom ?? "",
                    d.IdActiviteNavigation.Titre ?? "Activité",
                    d.IdActiviteNavigation.DateHeur,
                    d.IdActiviteNavigation.Lieu))
                .ToList();
            activites = demandes.Select(d => d.IdActivite).Distinct().ToList();

            // Retire avant d'envoyer : un echec d'envoi ne doit jamais faire
            // repartir le meme avis au prochain passage.
            db.ListeAttente.RemoveRange(demandes);
            await db.SaveChangesAsync(arret);
        }

        foreach (var id in activites)
            Signaler(id);

        _journal.LogInformation("{Nombre} personne(s) retiree(s) de listes d'attente d'activites commencees", avis.Count);

        using var portee = _scopes.CreateScope();
        var service = portee.ServiceProvider.GetRequiredService<ServiceCourriel>();

        foreach (var (courriel, prenom, titre, debut, lieu) in avis)
        {
            try
            {
                await service.EnvoyerAsync(
                    courriel,
                    ModelesCourriel.SujetListeAttenteSansPlace(titre),
                    ModelesCourriel.ListeAttenteSansPlace(prenom, titre, debut, lieu, _adresse.Url));
            }
            catch (Exception ex)
            {
                _journal.LogError(ex, "Avis de fin de liste d'attente a {Destinataire} impossible", courriel);
            }
        }

        return avis.Count;
    }

    private void Signaler(int idActivite)
    {
        if (PlacesModifiees is not { } abonnes)
            return;

        // Une page fermee ou en erreur ne doit pas empecher les autres d'etre avisees.
        foreach (var abonne in abonnes.GetInvocationList().Cast<Action<int>>())
        {
            try
            {
                abonne(idActivite);
            }
            catch (Exception ex)
            {
                _journal.LogWarning(ex, "Abonne aux changements de places en erreur");
            }
        }
    }

    private static bool EstFermee(Activite? activite) =>
        activite is null || activite.DateHeur is null || activite.DateHeur <= DateTime.Now;

    /// <param name="confirmee">Faux : provisoire, le temps de cliquer sur le lien du courriel.</param>
    private Inscription NouvelleInscription(int idActivite, int idCitoyen, bool confirmee) => new()
    {
        IdActivite = idActivite,
        IdCitoyen = idCitoyen,
        DateInscription = DateTime.UtcNow,
        Statut = confirmee ? Inscription.Confirmee : Inscription.Provisoire,
        DateExpirationConfirmation = confirmee ? null : DateTime.UtcNow + DureeConfirmation
    };

    /// <summary>
    /// Le citoyen a deja une inscription a cette activite. Si elle attend
    /// encore sa confirmation : un citoyen connecte la confirme du coup, les
    /// autres recoivent le courriel de nouveau (sans prolonger le delai).
    /// </summary>
    /// <returns>La reponse a donner, ou null si l'inscription peut se faire normalement.</returns>
    private static async Task<Demande?> InscriptionExistanteAsync(AppDbContext db, int idActivite, int idCitoyen, string? courrielCompte)
    {
        var existante = await db.Inscriptions
            .FirstOrDefaultAsync(i => i.IdActivite == idActivite && i.IdCitoyen == idCitoyen);

        if (existante is null)
            return null;

        if (existante.Statut != Inscription.Provisoire)
            return new Demande(ResultatDemande.DejaInscrit);

        if (existante.DateExpirationConfirmation <= DateTime.UtcNow)
        {
            // Expiree mais pas encore nettoyee par la tache de fond : on repart a zero.
            db.Inscriptions.Remove(existante);
            await db.SaveChangesAsync();
            return null;
        }

        if (courrielCompte is not null)
        {
            existante.Statut = Inscription.Confirmee;
            existante.DateExpirationConfirmation = null;
            await db.SaveChangesAsync();
            return new Demande(ResultatDemande.Inscrit, existante.Id);
        }

        return new Demande(ResultatDemande.ConfirmationRequise, existante.Id);
    }

    /// <summary>
    /// Le citoyen a-t-il un compte citoyen dont le courriel a deja ete valide ?
    /// Si oui, une place obtenue depuis la liste d'attente est confirmee d'office.
    /// </summary>
    private static async Task<bool> CompteValideAsync(AppDbContext db, int idCitoyen)
    {
        var courriel = await db.Citoyens
            .Where(c => c.Id == idCitoyen)
            .Select(c => c.Email)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(courriel))
            return false;

        var normalise = courriel.Trim().ToLower();

        return await db.Utilisateurs.AnyAsync(u =>
            u.Role == "citoyen" &&
            u.EstValide &&
            u.Courriel != null &&
            u.Courriel.ToLower() == normalise);
    }

    private static async Task<int> PlacesLibresAsync(AppDbContext db, Activite activite)
    {
        var maintenant = DateTime.UtcNow;
        var inscrits = await db.Inscriptions.CountAsync(i => i.IdActivite == activite.Id);
        var reservees = await db.ReservationsPlace.CountAsync(r => r.IdActivite == activite.Id && r.DateExpiration > maintenant);

        return (activite.CapaciteMax ?? 0) - inscrits - reservees;
    }

    private static async Task<int> PositionAsync(AppDbContext db, ListeAttente demande) =>
        await db.ListeAttente.CountAsync(l =>
            l.IdActivite == demande.IdActivite &&
            (l.DateDemande < demande.DateDemande ||
             (l.DateDemande == demande.DateDemande && l.Id < demande.Id))) + 1;

    /// <summary>Doit etre appele dans une transaction qui verrouille l'activite.</summary>
    private async Task PromouvoirDansTransactionAsync(AppDbContext db, Activite activite, List<int> promues)
    {
        var maintenant = DateTime.UtcNow;

        await db.ReservationsPlace
            .Where(r => r.IdActivite == activite.Id && r.DateExpiration <= maintenant)
            .ExecuteDeleteAsync();

        if (EstFermee(activite))
            return;

        var libres = await PlacesLibresAsync(db, activite);
        if (libres <= 0)
            return;

        var suivants = await db.ListeAttente
            .Where(l => l.IdActivite == activite.Id)
            .OrderBy(l => l.DateDemande)
            .ThenBy(l => l.Id)
            .Take(libres)
            .ToListAsync();

        var nouvelles = new List<Inscription>();

        foreach (var demande in suivants)
        {
            db.ListeAttente.Remove(demande);

            // Inscrit par un autre chemin entre-temps : on retire seulement la demande.
            if (await db.Inscriptions.AnyAsync(i => i.IdActivite == activite.Id && i.IdCitoyen == demande.IdCitoyen))
                continue;

            // Compte valide : courriel deja verifie, on inscrit directement.
            // Sinon la place est gardee le temps de confirmer par courriel.
            var inscription = NouvelleInscription(activite.Id, demande.IdCitoyen, await CompteValideAsync(db, demande.IdCitoyen));
            db.Inscriptions.Add(inscription);
            nouvelles.Add(inscription);
        }

        await db.SaveChangesAsync();
        promues.AddRange(nouvelles.Select(i => i.Id));
    }

    private static async Task<Citoyen> TrouverOuCreerCitoyenAsync(AppDbContext db, Citoyen formulaire, string? courrielCompte)
    {
        // Le compte connecte reste la source de reference pour son courriel.
        var courriel = string.IsNullOrWhiteSpace(courrielCompte) ? formulaire.Email : courrielCompte;

        var existant = await db.Citoyens.FirstOrDefaultAsync(c => c.Email == courriel);
        if (existant is not null)
            return existant;

        // Copie : l'objet du formulaire peut etre suivi par un autre contexte.
        var citoyen = new Citoyen
        {
            Nom = formulaire.Nom,
            Prenom = formulaire.Prenom,
            Email = courriel,
            Telephone = formulaire.Telephone
        };

        db.Citoyens.Add(citoyen);
        await db.SaveChangesAsync();
        return citoyen;
    }

    /// <summary>
    /// Ouvre une transaction, verrouille l'activite, execute l'action, valide,
    /// puis avise par courriel les personnes promues depuis la liste d'attente.
    /// </summary>
    private async Task<T> EnTransactionAsync<T>(int idActivite, Func<AppDbContext, Activite?, List<int>, Task<T>> action)
    {
        var promues = new List<int>();
        T resultat;

        await using (var db = await _factory.CreateDbContextAsync())
        {
            // READ COMMITTED : apres avoir attendu le verrou, on doit voir ce que
            // la transaction precedente vient de valider.
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

            // SQLite (tests) verrouille deja toute la base pendant une ecriture.
            if (db.Database.IsMySql())
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT id FROM activite WHERE id = {idActivite} FOR UPDATE");
            }

            var activite = await db.Activites.FirstOrDefaultAsync(a => a.Id == idActivite);

            resultat = await action(db, activite, promues);

            await transaction.CommitAsync();
        }

        Signaler(idActivite);

        if (promues.Count > 0)
        {
            _journal.LogInformation("{Nombre} personne(s) inscrite(s) depuis la liste d'attente", promues.Count);
            EnvoyerCourrielsInscriptions(promues, depuisListeAttente: true);
        }

        return resultat;
    }

    /// <summary>Inscription provisoire faite depuis la page : envoie le lien de confirmation.</summary>
    private void DemanderConfirmationSiRequise(Demande demande)
    {
        if (demande is { Resultat: ResultatDemande.ConfirmationRequise, IdInscription: { } id })
            EnvoyerCourrielsInscriptions([id], depuisListeAttente: false);
    }

    /// <summary>
    /// Courriels envoyes en arriere-plan : lien de confirmation pour une
    /// inscription provisoire, ou « une place s'est liberee » pour une
    /// personne de la liste d'attente inscrite d'office.
    /// </summary>
    private void EnvoyerCourrielsInscriptions(IReadOnlyList<int> idsInscriptions, bool depuisListeAttente)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await using var db = await _factory.CreateDbContextAsync();

                var inscriptions = await db.Inscriptions
                    .AsNoTracking()
                    .Include(i => i.IdActiviteNavigation)
                    .Include(i => i.IdCitoyenNavigation)
                    .Where(i => idsInscriptions.Contains(i.Id))
                    .ToListAsync();

                using var portee = _scopes.CreateScope();
                var service = portee.ServiceProvider.GetRequiredService<ServiceCourriel>();

                foreach (var inscription in inscriptions)
                {
                    if (inscription.IdCitoyenNavigation.Email is not { } courriel)
                        continue;

                    var activite = inscription.IdActiviteNavigation;
                    var titre = activite.Titre ?? "Activité";
                    var prenom = inscription.IdCitoyenNavigation.Prenom ?? "";

                    string sujet, corps;

                    if (inscription.Statut == Inscription.Provisoire)
                    {
                        sujet = depuisListeAttente
                            ? ModelesCourriel.SujetPromotionAConfirmer(titre)
                            : ModelesCourriel.SujetConfirmationRequise(titre);
                        corps = ModelesCourriel.ConfirmationRequise(
                            prenom, titre, activite.DateHeur, activite.Lieu,
                            LienConfirmation(inscription.Id), MinutesRestantes(inscription), depuisListeAttente);
                    }
                    else if (depuisListeAttente)
                    {
                        sujet = ModelesCourriel.SujetPromotionListeAttente(titre);
                        corps = ModelesCourriel.PromotionListeAttente(
                            prenom, titre, activite.DateHeur, activite.Lieu, LienAnnulation(inscription.Id));
                    }
                    else
                    {
                        // Deja confirmee entre-temps : la page envoie sa propre confirmation.
                        continue;
                    }

                    try
                    {
                        await service.EnvoyerAsync(courriel, sujet, corps);
                    }
                    catch (Exception ex)
                    {
                        _journal.LogError(ex, "Envoi de « {Sujet} » a {Destinataire} impossible", sujet, courriel);
                    }
                }
            }
            catch (Exception ex)
            {
                _journal.LogError(ex, "Courriels d'inscription (confirmation, liste d'attente) impossibles");
            }
        });
    }

    // Un courriel renvoye (formulaire soumis de nouveau) ne prolonge pas le delai : on annonce le temps qui reste.
    private int MinutesRestantes(Inscription inscription) =>
        inscription.DateExpirationConfirmation is { } fin
            ? Math.Max(1, (int)Math.Ceiling((fin - DateTime.UtcNow).TotalMinutes))
            : (int)DureeConfirmation.TotalMinutes;

    private string LienAnnulation(int idInscription) =>
        $"{_adresse.Url}/AnnulerInscription?jeton={Uri.EscapeDataString(_jetons.Creer(idInscription))}";

    private string LienConfirmation(int idInscription) =>
        $"{_adresse.Url}/ConfirmerInscription?jeton={Uri.EscapeDataString(_jetons.CreerConfirmation(idInscription))}";

    private string LienActivite(int idActivite) =>
        $"{_adresse.Url}/Detail/{idActivite}";
}
