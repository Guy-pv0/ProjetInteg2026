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
            Options.Create(new OptionsRappels { UrlSite = "https://site.test" }),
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

    private async Task ExpirerReservationsAsync()
    {
        await using var db = _bd.CreateDbContext();
        await db.ReservationsPlace.ExecuteUpdateAsync(r =>
            r.SetProperty(x => x.DateExpiration, DateTime.UtcNow.AddMinutes(-1)));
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

        var demande = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);

        Assert.Equal(ResultatDemande.Inscrit, demande.Resultat);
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
        var inscrit = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);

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
            Assert.Equal(Inscription.Confirmee, nouvelInscrit.Statut);
        }

        var chloeEncore = await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Chloe"), null);
        Assert.Equal(new Demande(ResultatDemande.DejaEnAttente, Position: 1), chloeEncore);

        var courriels = await _boite.AttendreAsync(1);
        var avis = Assert.Single(courriels);
        Assert.Equal("bob@exemple.ca", avis.Destinataire);
        Assert.Contains("place", avis.Sujet);
        Assert.Contains("https://site.test/AnnulerInscription?jeton=", avis.Corps);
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

        var demande = await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);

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

        var demande = await _service.RejoindreListeAttenteAsync(activite.Id, Formulaire("Ana"), null);

        Assert.Equal(ResultatDemande.Inscrit, demande.Resultat);
        Assert.NotNull(demande.IdInscription);
        Assert.Equal(0, (await _service.ObtenirEtatAsync(activite.Id)).EnAttente);
    }

    [Fact]
    public async Task Confirmer_DejaInscrit_Refuse()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 5);
        var r1 = await _service.ReserverAsync(activite.Id);
        await _service.ConfirmerAsync(activite.Id, r1.Jeton!, Formulaire("Ana"), null);

        var r2 = await _service.ReserverAsync(activite.Id);
        var doublon = await _service.ConfirmerAsync(activite.Id, r2.Jeton!, Formulaire("Ana"), null);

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
        await _service.ConfirmerAsync(activite.Id, reservation.Jeton!, Formulaire("Ana"), null);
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
        await _service.ConfirmerAsync(activite.Id, r1.Jeton!, Formulaire("Ana"), null);
        await _service.ReserverAsync(activite.Id);

        Assert.Equal(2, (await _service.ObtenirPlacesPrisesAsync())[activite.Id]);

        // Une reservation expiree ne compte plus.
        await ExpirerReservationsAsync();
        Assert.Equal(1, (await _service.ObtenirPlacesPrisesAsync())[activite.Id]);
    }
}
