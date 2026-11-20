using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ProjetInteg2026.Models;
using ProjetInteg2026.Services;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Services;

public sealed class ServiceReservationsTests : IDisposable
{
    private readonly BaseDonneesTest _bd = new();
    private readonly BoiteCourriels _boite = new();
    private readonly ServiceProvider _conteneur;
    private readonly ServiceReservations _service;

    public ServiceReservationsTests()
    {
        _conteneur = Fabrique.ConteneurCourriel(_boite.Racine);
        _service = new ServiceReservations(
            _bd,
            _conteneur.GetRequiredService<IServiceScopeFactory>(),
            new JetonsInscription(new EphemeralDataProtectionProvider()),
            Options.Create(new OptionsReservations { MinutesReservation = 10 }),
            new AdresseSite(Options.Create(new OptionsRappels { UrlSite = "https://site.test" })),
            NullLogger<ServiceReservations>.Instance);
    }

    public void Dispose()
    {
        _conteneur.Dispose();
        _boite.Dispose();
        _bd.Dispose();
    }

    private static Citoyen Formulaire(string prenom) => new()
    {
        Prenom = prenom,
        Nom = "Test",
        Email = $"{prenom.ToLowerInvariant()}@exemple.ca",
        Telephone = "819-555-0000"
    };

    /// <summary>Courriel du compte connecte : l'inscription est confirmee sans passer par le courriel.</summary>
    private static string Connecte(string prenom) => $"{prenom.ToLowerInvariant()}@exemple.ca";

    private async Task ExpirerReservationsAsync()
    {
        await using var db = _bd.CreateDbContext();
        await db.ReservationsPlace.ExecuteUpdateAsync(r =>
            r.SetProperty(x => x.DateExpiration, DateTime.UtcNow.AddMinutes(-1)));
    }

    private async Task ExpirerConfirmationsAsync()
    {
        await using var db = _bd.CreateDbContext();
        await db.Inscriptions
            .Where(i => i.Statut == Inscription.Provisoire)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.DateExpirationConfirmation, DateTime.UtcNow.AddMinutes(-1)));
    }

    private async Task<Inscription> LireInscriptionAsync(int id)
    {
        await using var db = _bd.CreateDbContext();
        return await db.Inscriptions.AsNoTracking().SingleAsync(i => i.Id == id);
    }

    [Fact]
    public async Task Reserver_GardeLaPlace_LePersonneSuivanteVoitComplet()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);

        var premier = await _service.ReserverAsync(activite.Id);
        var second = await _service.ReserverAsync(activite.Id);

        Assert.Equal(ResultatReservation.Reservee, premier.Resultat);
        Assert.NotNull(premier.Jeton);
        Assert.InRange(premier.ExpirationUtc!.Value, DateTime.UtcNow.AddMinutes(9), DateTime.UtcNow.AddMinutes(11));
        Assert.Equal(ResultatReservation.Complete, second.Resultat);

        var etat = await _service.ObtenirEtatAsync(activite.Id);
        Assert.Equal(0, etat.Inscrits);
        Assert.Equal(1, etat.Reservees);
        Assert.Equal(0, etat.Restantes);
    }

    [Fact]
    public async Task Reserver_RouvrirLeFormulaire_NeProlongePasEtNeDoublePas()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 2);

        var premiere = await _service.ReserverAsync(activite.Id);
        var rouverte = await _service.ReserverAsync(activite.Id, premiere.Jeton);

        Assert.Equal(premiere.Jeton, rouverte.Jeton);
        Assert.Equal(1, (await _service.ObtenirEtatAsync(activite.Id)).Reservees);
    }

    [Fact]
    public async Task Confirmer_AvecReservation_InscritEtRetireLaReservation()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);

        var demande = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), Connecte("Ana"));

        Assert.Equal(ResultatDemande.Inscrit, demande.Resultat);
        Assert.Equal(Inscription.Confirmee, (await LireInscriptionAsync(demande.IdInscription!.Value)).Statut);
        var etat = await _service.ObtenirEtatAsync(activite.Id);
        Assert.Equal(1, etat.Inscrits);
        Assert.Equal(0, etat.Reservees);
    }

    [Fact]
    public async Task Liberer_RendLaPlaceAuSuivant()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);

        await _service.LibererAsync(reservation.Jeton);

        Assert.Equal(ResultatReservation.Reservee, (await _service.ReserverAsync(activite.Id)).Resultat);
    }

    [Fact]
    public async Task ListeAttente_PremierArrivePremierServi()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);
        var inscrit = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), Connecte("Ana"));

        var bob = await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Bob"), null);
        var chloe = await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Chloe"), null);

        Assert.Equal(new Demande(ResultatDemande.EnAttente, Position: 1), bob);
        Assert.Equal(new Demande(ResultatDemande.EnAttente, Position: 2), chloe);

        // Ana annule : la place va a Bob, pas a Chloe.
        await using (var db = _bd.CreateDbContext())
        {
            await db.Inscriptions.Where(i => i.Id == inscrit.IdInscription).ExecuteDeleteAsync();
        }

        Assert.Equal(1, await _service.PromouvoirAsync(activite.Id));
        await _boite.AttendreAsync(1);

        await using (var db = _bd.CreateDbContext())
        {
            var nouvelInscrit = await db.Inscriptions.Include(i => i.IdCitoyenNavigation).SingleAsync();
            Assert.Equal("Bob", nouvelInscrit.IdCitoyenNavigation.Prenom);

            // Bob n'a pas de compte : la place lui est gardee le temps de confirmer.
            Assert.Equal(Inscription.Provisoire, nouvelInscrit.Statut);
            Assert.NotNull(nouvelInscrit.DateExpirationConfirmation);
        }

        var chloeEncore = await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Chloe"), null);
        Assert.Equal(new Demande(ResultatDemande.DejaEnAttente, Position: 1), chloeEncore);

        var courriels = await _boite.AttendreAsync(1);
        var avis = Assert.Single(courriels);
        Assert.Equal("bob@exemple.ca", avis.Destinataire);
        Assert.Contains("place", avis.Sujet);
        Assert.Contains("confirmez", avis.Sujet);
        Assert.Contains("https://site.test/ConfirmerInscription?jeton=", avis.Corps);
        Assert.Contains("1 heure", avis.Corps);
    }

    [Fact]
    public async Task Reserver_QuelquUnAttend_PersonneNePasseDevant()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);
        await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Bob"), null);

        // La reservation de quelqu'un d'autre expire : la place va a Bob,
        // et un nouveau visiteur ne peut pas la prendre.
        await ExpirerReservationsAsync();
        var nouveau = await _service.ReserverAsync(activite.Id);

        Assert.Equal(ResultatReservation.Complete, nouveau.Resultat);
        await using var db = _bd.CreateDbContext();
        Assert.Equal("Bob", (await db.Inscriptions.Include(i => i.IdCitoyenNavigation).SingleAsync()).IdCitoyenNavigation.Prenom);

        // L'avis part en arriere-plan sur la meme connexion SQLite : on l'attend.
        Assert.Single(await _boite.AttendreAsync(1));

        // Celui dont la reservation a expire doit passer par la liste d'attente.
        var tardif = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);
        Assert.Equal(ResultatDemande.ReservationExpiree, tardif.Resultat);
    }

    [Fact]
    public async Task Confirmer_ReservationExpireeMaisPlaceLibre_Inscrit()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);
        await ExpirerReservationsAsync();

        var demande = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), Connecte("Ana"));

        Assert.Equal(ResultatDemande.Inscrit, demande.Resultat);
    }

    [Fact]
    public async Task Traiter_ReservationExpiree_PromeutLaListeAttente()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        await _service.ReserverAsync(activite.Id);
        await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Bob"), null);
        await ExpirerReservationsAsync();

        await _service.TraiterAsync();
        await _boite.AttendreAsync(1);

        var etat = await _service.ObtenirEtatAsync(activite.Id);
        Assert.Equal(1, etat.Inscrits);
        Assert.Equal(0, etat.Reservees);
        Assert.Equal(0, etat.EnAttente);
    }

    [Fact]
    public async Task RejoindreListeAttente_PlaceLibre_InscritToutDeSuite()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);

        var demande = await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Ana"), Connecte("Ana"));

        Assert.Equal(ResultatDemande.Inscrit, demande.Resultat);
        Assert.NotNull(demande.IdInscription);
        Assert.Equal(0, (await _service.ObtenirEtatAsync(activite.Id)).EnAttente);
    }

    [Fact]
    public async Task Confirmer_DejaInscrit_Refuse()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 5);
        var r1 = await _service.ReserverAsync(activite.Id);
        await _service.ConfirmerAsync(activite.Id, r1.Jeton!, Formulaire("Ana"), Connecte("Ana"));

        var r2 = await _service.ReserverAsync(activite.Id);
        var doublon = await _service.ConfirmerAsync(activite.Id, r2.Jeton!, Formulaire("Ana"), Connecte("Ana"));

        Assert.Equal(ResultatDemande.DejaInscrit, doublon.Resultat);
        var etat = await _service.ObtenirEtatAsync(activite.Id);
        Assert.Equal(1, etat.Inscrits);
        Assert.Equal(0, etat.Reservees);
    }

    [Fact]
    public async Task ActivitePassee_Fermee()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, dateHeur: DateTime.Now.AddHours(-1));

        Assert.Equal(ResultatReservation.Fermee, (await _service.ReserverAsync(activite.Id)).Resultat);
        Assert.Equal(ResultatDemande.Fermee,
            (await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Ana"), null)).Resultat);
    }

    [Fact]
    public async Task Traiter_ActiviteCommenceeSansPlace_RetireDeLaListeEtAvise()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);
        await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), Connecte("Ana"));
        await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Bob"), null);

        // Toujours en attente pendant que l'activite est a venir : aucun avis.
        Assert.Equal(0, await _service.FermerListesAttenteAsync());

        await using (var db = _bd.CreateDbContext())
        {
            await db.Activites.Where(a => a.Id == activite.Id)
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.DateHeur, DateTime.Now.AddMinutes(-1)));
        }

        await _service.TraiterAsync();

        var avis = Assert.Single(await _boite.AttendreAsync(1));
        Assert.Equal("bob@exemple.ca", avis.Destinataire);
        Assert.Contains("Aucune place", avis.Sujet);
        Assert.Contains("https://site.test", avis.Corps);

        var etat = await _service.ObtenirEtatAsync(activite.Id);
        Assert.Equal(0, etat.EnAttente);
        Assert.Equal(1, etat.Inscrits);

        // Passage suivant : personne n'est avise deux fois.
        Assert.Equal(0, await _service.FermerListesAttenteAsync());
    }

    [Fact]
    public async Task PlacesModifiees_LeveApresReservationEtLiberation()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 2);
        var recues = new List<int>();
        _service.PlacesModifiees += recues.Add;

        var reservation = await _service.ReserverAsync(activite.Id);
        Assert.Equal([activite.Id], recues);

        await _service.LibererAsync(reservation.Jeton);
        Assert.Equal(2, recues.Count);
        Assert.All(recues, id => Assert.Equal(activite.Id, id));
    }

    [Fact]
    public async Task ObtenirPlacesPrises_CompteInscriptionsEtReservationsActives()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 5);
        var r1 = await _service.ReserverAsync(activite.Id);
        await _service.ConfirmerAsync(activite.Id, r1.Jeton!, Formulaire("Ana"), Connecte("Ana"));
        await _service.ReserverAsync(activite.Id);

        Assert.Equal(2, (await _service.ObtenirPlacesPrisesAsync())[activite.Id]);

        // Une reservation expiree ne compte plus.
        await ExpirerReservationsAsync();
        Assert.Equal(1, (await _service.ObtenirPlacesPrisesAsync())[activite.Id]);
    }

    [Fact]
    public async Task Confirmer_SansConnexion_ProvisoireEtCourrielDeConfirmation()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);

        var demande = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);

        Assert.Equal(ResultatDemande.ConfirmationRequise, demande.Resultat);
        var inscription = await LireInscriptionAsync(demande.IdInscription!.Value);
        Assert.Equal(Inscription.Provisoire, inscription.Statut);
        Assert.InRange(inscription.DateExpirationConfirmation!.Value, DateTime.UtcNow.AddMinutes(59), DateTime.UtcNow.AddMinutes(61));

        // Le courriel part en arriere-plan sur la meme connexion SQLite : on l'attend.
        var courriel = Assert.Single(await _boite.AttendreAsync(1));

        // La place provisoire compte comme prise.
        Assert.Equal(ResultatReservation.Complete, (await _service.ReserverAsync(activite.Id)).Resultat);

        Assert.Equal("ana@exemple.ca", courriel.Destinataire);
        Assert.Contains("Confirmez", courriel.Sujet);
        Assert.Contains("https://site.test/ConfirmerInscription?jeton=", courriel.Corps);
    }

    [Fact]
    public async Task ConfirmerInscription_DansLeDelai_DevientConfirmee()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);
        var demande = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);
        await _boite.AttendreAsync(1);

        Assert.Equal(ResultatConfirmation.Confirmee, await _service.ConfirmerInscriptionAsync(demande.IdInscription!.Value));

        var inscription = await LireInscriptionAsync(demande.IdInscription.Value);
        Assert.Equal(Inscription.Confirmee, inscription.Statut);
        Assert.Null(inscription.DateExpirationConfirmation);

        // Deuxieme clic sur le lien, et passage de la tache de fond : rien ne change.
        Assert.Equal(ResultatConfirmation.DejaConfirmee, await _service.ConfirmerInscriptionAsync(demande.IdInscription.Value));
        await _service.TraiterAsync();
        Assert.Equal(1, (await _service.ObtenirEtatAsync(activite.Id)).Inscrits);
    }

    [Fact]
    public async Task ConfirmerInscription_DelaiDepasse_Expiree()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);
        var demande = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);
        await _boite.AttendreAsync(1);
        await ExpirerConfirmationsAsync();

        // Pas encore nettoyee par la tache de fond : le lien est quand meme refuse.
        Assert.Equal(ResultatConfirmation.Expiree, await _service.ConfirmerInscriptionAsync(demande.IdInscription!.Value));

        await _service.TraiterAsync();
        Assert.Equal(ResultatConfirmation.Expiree, await _service.ConfirmerInscriptionAsync(demande.IdInscription.Value));
    }

    [Fact]
    public async Task Traiter_ConfirmationExpiree_LibereLaPlaceEtAviseLeSuivant()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);
        var ana = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);
        await _boite.AttendreAsync(1);
        var bob = await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Bob"), null);
        Assert.Equal(ResultatDemande.EnAttente, bob.Resultat);

        await ExpirerConfirmationsAsync();
        await _service.TraiterAsync();

        // Ana : demande de confirmation puis avis d'expiration. Bob : place a confirmer.
        var courriels = await _boite.AttendreAsync(3);

        // Ana est retiree ; Bob obtient la place, provisoirement lui aussi.
        await using (var db = _bd.CreateDbContext())
        {
            Assert.False(await db.Inscriptions.AnyAsync(i => i.Id == ana.IdInscription));
            var nouvelle = await db.Inscriptions.Include(i => i.IdCitoyenNavigation).SingleAsync();
            Assert.Equal("Bob", nouvelle.IdCitoyenNavigation.Prenom);
            Assert.Equal(Inscription.Provisoire, nouvelle.Statut);
        }

        Assert.Equal(0, (await _service.ObtenirEtatAsync(activite.Id)).EnAttente);

        Assert.Equal(3, courriels.Count);
        Assert.Contains(courriels, c => c.Destinataire == "ana@exemple.ca" && c.Sujet.Contains("non confirmée")
                                     && c.Corps.Contains($"https://site.test/Detail/{activite.Id}"));
        Assert.Contains(courriels, c => c.Destinataire == "bob@exemple.ca" && c.Sujet.Contains("place s'est libérée")
                                     && c.Corps.Contains("https://site.test/ConfirmerInscription?jeton="));

        // Passage suivant : personne n'est avise deux fois.
        Assert.Empty(await _service.ExpirerConfirmationsAsync());
    }

    [Fact]
    public async Task ListeAttente_CompteValide_InscritSansConfirmation()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, courriel: "bob@exemple.ca");
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);
        var reservation = await _service.ReserverAsync(activite.Id);
        var ana = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), Connecte("Ana"));
        await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Bob"), null);

        await using (var db = _bd.CreateDbContext())
        {
            await db.Inscriptions.Where(i => i.Id == ana.IdInscription).ExecuteDeleteAsync();
        }

        Assert.Equal(1, await _service.PromouvoirAsync(activite.Id));
        var avis = Assert.Single(await _boite.AttendreAsync(1));

        await using (var db = _bd.CreateDbContext())
        {
            var inscription = await db.Inscriptions.SingleAsync();
            Assert.Equal(Inscription.Confirmee, inscription.Statut);
            Assert.Null(inscription.DateExpirationConfirmation);
        }

        Assert.Equal("bob@exemple.ca", avis.Destinataire);
        Assert.Contains("https://site.test/AnnulerInscription?jeton=", avis.Corps);
        Assert.DoesNotContain("ConfirmerInscription", avis.Corps);
    }

    [Fact]
    public async Task Confirmer_DejaProvisoire_RenvoieLeLienPuisConfirmeUneFoisConnecte()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 5);
        var r1 = await _service.ReserverAsync(activite.Id);
        var premiere = await _service.ConfirmerAsync(activite.Id, r1.Jeton!, Formulaire("Ana"), null);
        await _boite.AttendreAsync(1);
        var expiration = (await LireInscriptionAsync(premiere.IdInscription!.Value)).DateExpirationConfirmation;

        // Formulaire soumis de nouveau sans etre connecte : meme inscription, delai inchange.
        var r2 = await _service.ReserverAsync(activite.Id);
        var seconde = await _service.ConfirmerAsync(activite.Id, r2.Jeton!, Formulaire("Ana"), null);
        Assert.Equal(2, (await _boite.AttendreAsync(2)).Count);

        Assert.Equal(new Demande(ResultatDemande.ConfirmationRequise, premiere.IdInscription), seconde);
        Assert.Equal(expiration, (await LireInscriptionAsync(premiere.IdInscription.Value)).DateExpirationConfirmation);

        // Une fois connectee, la meme demande confirme l'inscription.
        var r3 = await _service.ReserverAsync(activite.Id);
        var connectee = await _service.ConfirmerAsync(activite.Id, r3.Jeton!, Formulaire("Ana"), Connecte("Ana"));

        Assert.Equal(new Demande(ResultatDemande.Inscrit, premiere.IdInscription), connectee);
        Assert.Equal(Inscription.Confirmee, (await LireInscriptionAsync(premiere.IdInscription.Value)).Statut);

        var etat = await _service.ObtenirEtatAsync(activite.Id);
        Assert.Equal(1, etat.Inscrits);
        Assert.Equal(0, etat.Reservees);
    }

    [Fact]
    public async Task RejoindreListeAttente_PlaceLibreSansConnexion_Provisoire()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 1);

        var demande = await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Ana"), null);

        Assert.Equal(ResultatDemande.ConfirmationRequise, demande.Resultat);
        Assert.Equal(Inscription.Provisoire, (await LireInscriptionAsync(demande.IdInscription!.Value)).Statut);

        // Un seul courriel : la demande de confirmation, pas « une place s'est liberee ».
        var courriel = Assert.Single(await _boite.AttendreAsync(1));
        Assert.Contains("Confirmez", courriel.Sujet);
    }

    [Fact]
    public async Task ReduireCapacite_RetireLesChoisis_EnTeteDeListeAttente()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 3);
        var ana = await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Ana"),
            dateInscriptionUtc: DateTime.UtcNow.AddDays(-3));
        var bob = await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Bob"),
            dateInscriptionUtc: DateTime.UtcNow.AddDays(-2));
        var eve = await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Eve"),
            dateInscriptionUtc: DateTime.UtcNow.AddDays(-1));
        var dan = await Fabrique.AjouterCitoyenAsync(_bd, "Dan");

        await using (var db = _bd.CreateDbContext())
        {
            db.ListeAttente.Add(new ListeAttente
            {
                IdActivite = activite.Id,
                IdCitoyen = dan.Id,
                DateDemande = DateTime.UtcNow.AddHours(-1)
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(2, await _service.CompterEnTropAsync(activite.Id, 1));

        // Ordre de la selection sans importance : c'est l'ordre d'inscription qui compte.
        var reduction = await _service.ReduireCapaciteAsync(activite.Id, 1, [eve.Id, bob.Id]);

        Assert.True(reduction.Reussie);
        Assert.Equal([bob.Id, eve.Id], reduction.Retraits.Select(r => r.Inscription.Id));
        Assert.Equal([1, 2], reduction.Retraits.Select(r => r.Position));
        Assert.Equal("Bob", reduction.Retraits[0].Inscription.IdCitoyenNavigation.Prenom);

        var etat = await _service.ObtenirEtatAsync(activite.Id);
        Assert.Equal(1, etat.Capacite);
        Assert.Equal(1, etat.Inscrits);
        Assert.Equal(3, etat.EnAttente);

        await using (var db = _bd.CreateDbContext())
        {
            var ordre = await db.ListeAttente
                .Where(l => l.IdActivite == activite.Id)
                .OrderBy(l => l.DateDemande).ThenBy(l => l.Id)
                .Select(l => l.IdCitoyen)
                .ToListAsync();
            Assert.Equal([bob.IdCitoyen, eve.IdCitoyen, dan.Id], ordre);

            // Une place se libere : elle revient a Bob, pas a Dan.
            await db.Inscriptions.Where(i => i.Id == ana.Id).ExecuteDeleteAsync();
        }

        Assert.Equal(1, await _service.PromouvoirAsync(activite.Id));

        await using (var db = _bd.CreateDbContext())
        {
            var inscrit = await db.Inscriptions.SingleAsync(i => i.IdActivite == activite.Id);
            Assert.Equal(bob.IdCitoyen, inscrit.IdCitoyen);
        }
    }

    [Fact]
    public async Task ReduireCapacite_SelectionQuiNeCorrespondPlus_RienNeChange()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 3);
        var ana = await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Ana"));
        await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Bob"));
        await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Eve"));

        // Le gestionnaire a choisi une personne, mais il en faut deux.
        var reduction = await _service.ReduireCapaciteAsync(activite.Id, 1, [ana.Id]);

        Assert.False(reduction.Reussie);
        Assert.Equal(2, reduction.EnTrop);
        Assert.Empty(reduction.Retraits);

        var etat = await _service.ObtenirEtatAsync(activite.Id);
        Assert.Equal(3, etat.Capacite);
        Assert.Equal(3, etat.Inscrits);
        Assert.Equal(0, etat.EnAttente);
    }

    [Fact]
    public async Task ReduireCapacite_AssezDePlaces_ChangeSeulementLaCapacite()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 5);
        await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Ana"));

        var reduction = await _service.ReduireCapaciteAsync(activite.Id, 2, []);

        Assert.True(reduction.Reussie);
        Assert.Empty(reduction.Retraits);
        Assert.Equal(2, (await _service.ObtenirEtatAsync(activite.Id)).Capacite);
    }

    [Fact]
    public async Task CompterEnTrop_ActiviteCommencee_Zero()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 2, dateHeur: DateTime.Now.AddHours(-1));
        await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Ana"));
        await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd, "Bob"));

        Assert.Equal(0, await _service.CompterEnTropAsync(activite.Id, 1));
    }
}
