using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using ProjetInteg2026.Models;
using ProjetInteg2026.Services;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Services;

public sealed class ServiceNotificationsTests : IDisposable
{
    private readonly BaseDonneesTest _bd = new();
    private readonly BoiteCourriels _boite = new();
    private readonly ServiceProvider _conteneur;
    private readonly JetonsInscription _jetons = new(new EphemeralDataProtectionProvider());
    private readonly ServiceNotifications _service;

    public ServiceNotificationsTests()
    {
        _conteneur = Fabrique.ConteneurCourriel(_boite.Racine);
        _service = FabriqueNotifications.Creer(_bd, _conteneur, _jetons);
    }

    public void Dispose()
    {
        _conteneur.Dispose();
        _boite.Dispose();
        _bd.Dispose();
    }

    private static Activite Copie(Activite a, string? lieu = null, int? capacite = null) => new()
    {
        Id = a.Id,
        Titre = a.Titre,
        Description = a.Description,
        DateHeur = a.DateHeur,
        Lieu = lieu ?? a.Lieu,
        CapaciteMax = capacite ?? a.CapaciteMax
    };

    /// <summary>Jeton du lien « /{page}?jeton=... » trouve dans le courriel.</summary>
    private static string Jeton(string corps, string page)
    {
        var correspondance = Regex.Match(corps, $"{page}\\?jeton=([^\"&<]+)");
        Assert.True(correspondance.Success, $"Lien {page} absent du courriel");
        return Uri.UnescapeDataString(WebUtility.HtmlDecode(correspondance.Groups[1].Value));
    }

    [Fact]
    public async Task Modification_AviseConfirmeesEtProvisoires_AvecOuiEtNon()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, lieu: "Salle A");
        var confirmee = await Fabrique.InscrireAsync(_bd, activite,
            await Fabrique.AjouterCitoyenAsync(_bd, "Marie", courriel: "marie@exemple.ca"));
        var provisoire = await Fabrique.InscrireAsync(_bd, activite,
            await Fabrique.AjouterCitoyenAsync(_bd, "Paul", courriel: "paul@exemple.ca"), Inscription.Provisoire);
        await Fabrique.InscrireAsync(_bd, activite,
            await Fabrique.AjouterCitoyenAsync(_bd, "Luc", courriel: "luc@exemple.ca"), Inscription.Completee);

        var avises = await _service.NotifierModificationAsync(activite, Copie(activite, lieu: "Salle B"));

        Assert.Equal(2, avises);
        var courriels = await _boite.AttendreAsync(2);
        Assert.Equal(2, courriels.Count);
        Assert.DoesNotContain(courriels, c => c.Destinataire == "luc@exemple.ca");

        // Confirmee : « Oui » mene a la page qui confirme que la place est gardee.
        var marie = courriels.Single(c => c.Destinataire == "marie@exemple.ca");
        Assert.Contains("Serez-vous toujours présent(e)", marie.Corps);
        Assert.Equal(confirmee.Id, _jetons.Lire(Jeton(marie.Corps, "GarderInscription")));
        Assert.Equal(confirmee.Id, _jetons.Lire(Jeton(marie.Corps, "AnnulerInscription")));

        // Provisoire : « Oui » est le lien de confirmation de l'inscription.
        var paul = courriels.Single(c => c.Destinataire == "paul@exemple.ca");
        Assert.Equal(provisoire.Id, _jetons.LireConfirmation(Jeton(paul.Corps, "ConfirmerInscription")));
        Assert.Equal(provisoire.Id, _jetons.Lire(Jeton(paul.Corps, "AnnulerInscription")));
        Assert.DoesNotContain("GarderInscription", paul.Corps);
    }

    [Fact]
    public async Task Modification_CapaciteSeulement_AucunCourriel()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, capacite: 10);
        await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd));

        Assert.Equal(0, await _service.NotifierModificationAsync(activite, Copie(activite, capacite: 20)));

        await Task.Delay(200);
        Assert.Empty(_boite.Lire());
    }

    [Fact]
    public async Task RetraitFautePlaces_AviseAvecLaPositionEnListeAttente()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, titre: "Yoga");
        var citoyen = await Fabrique.AjouterCitoyenAsync(_bd, "Marie", courriel: "marie@exemple.ca");
        var inscription = await Fabrique.InscrireAsync(_bd, activite, citoyen);
        inscription.IdActiviteNavigation = activite;
        inscription.IdCitoyenNavigation = citoyen;

        var envoyes = _service.NotifierRetraitFautePlaces([new RetraitFautePlaces(inscription, 2)]);

        Assert.Equal(1, envoyes);
        var courriel = Assert.Single(await _boite.AttendreAsync(1));
        Assert.Equal("marie@exemple.ca", courriel.Destinataire);
        Assert.Equal("Plus de place disponible : Yoga", courriel.Sujet);
        Assert.Contains("liste d'attente (position 2)", WebUtility.HtmlDecode(courriel.Corps));
        Assert.Contains($"https://site.test/Detail/{activite.Id}", courriel.Corps);
    }

    [Fact]
    public async Task RetraitParticipant_AviseLeCitoyen()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, titre: "Yoga");
        var citoyen = await Fabrique.AjouterCitoyenAsync(_bd, "Marie", courriel: "marie@exemple.ca");
        var inscription = await Fabrique.InscrireAsync(_bd, activite, citoyen);
        inscription.IdActiviteNavigation = activite;
        inscription.IdCitoyenNavigation = citoyen;

        _service.NotifierRetraitParticipant(inscription, "Inscription en double");

        var courriel = Assert.Single(await _boite.AttendreAsync(1));
        Assert.Equal("marie@exemple.ca", courriel.Destinataire);
        Assert.Equal("Retrait de votre inscription : Yoga", courriel.Sujet);
        Assert.Contains(">Inscription en double</p>", courriel.Corps);
        Assert.Contains($"https://site.test/Detail/{activite.Id}", courriel.Corps);
    }

    [Fact]
    public async Task RefusProposition_SansCourriel_RienNEstEnvoye()
    {
        var proposition = Fabrique.PropositionValide();
        proposition.CourrielProposeur = null;

        _service.NotifierRefusProposition(proposition, "Raison");

        await Task.Delay(200);
        Assert.Empty(_boite.Lire());
    }
}
