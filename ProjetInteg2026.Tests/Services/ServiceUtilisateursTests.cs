using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ProjetInteg2026.Models;
using ProjetInteg2026.Services;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Services;

public sealed class ServiceUtilisateursTests : IDisposable
{
    private readonly BaseDonneesTest _bd = new();
    private readonly BoiteCourriels _boite = new();
    private readonly ServiceProvider _conteneur;
    private readonly AvisComptes _avis = new();

    public ServiceUtilisateursTests() => _conteneur = Fabrique.ConteneurCourriel(_boite.Racine);

    public void Dispose()
    {
        _conteneur.Dispose();
        _boite.Dispose();
        _bd.Dispose();
    }

    private async Task<(ServiceUtilisateurs Service, Utilisateur Admin)> ServiceAsync(string role = "admin")
    {
        var admin = await Fabrique.AjouterUtilisateurAsync(_bd, role: role, identifiant: $"{role}-actif");
        var etat = await Fabrique.EtatAsync(_bd, admin);
        var service = new ServiceUtilisateurs(_bd, etat, new ServiceArchive(_bd, etat),
            FabriqueNotifications.Creer(_bd, _conteneur, new JetonsInscription(new EphemeralDataProtectionProvider())),
            _avis);
        return (service, admin);
    }

    private async Task<Utilisateur?> LireAsync(int id)
    {
        await using var db = _bd.CreateDbContext();
        return await db.Utilisateurs.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
    }

    // ---------- Liste ----------

    [Fact]
    public async Task Lister_Admin_VoitTousLesComptesSansMotDePasse()
    {
        var (service, _) = await ServiceAsync();
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "marie");
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "paul", estValide: false);

        var comptes = await service.ListerAsync();

        Assert.Equal(3, comptes.Count);
        Assert.All(comptes, c => Assert.Equal("", c.MotDePasse));
    }

    [Theory]
    [InlineData("moderateur")]
    [InlineData("gestionnaire")]
    [InlineData("citoyen")]
    public async Task Lister_PasAdmin_RienNEstRetourne(string role)
    {
        var (service, _) = await ServiceAsync(role);

        Assert.Empty(await service.ListerAsync());
    }

    // ---------- Bannissement ----------

    [Fact]
    public async Task Bannir_BloqueLeCompteArchiveEtEnvoieUnCourriel()
    {
        var (service, _) = await ServiceAsync();
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "marie", courriel: "marie@exemple.ca");

        Assert.Equal(ResultatActionCompte.Succes, await service.BannirAsync(cible.Id, "  Propos haineux  "));

        var enBase = await LireAsync(cible.Id);
        Assert.True(enBase!.EstBanni);
        Assert.Equal("Propos haineux", enBase.RaisonBannissement);
        Assert.NotNull(enBase.DateBannissement);

        var courriel = Assert.Single(await _boite.AttendreAsync(1));
        Assert.Equal("marie@exemple.ca", courriel.Destinataire);
        Assert.Equal(ModelesCourriel.SujetBannissement, courriel.Sujet);
        Assert.Contains(">Propos haineux</p>", courriel.Corps);

        await using var db = _bd.CreateDbContext();
        var archive = await db.Archives.SingleAsync();
        Assert.Equal("Utilisateur", archive.TypeEntite);
        Assert.Contains("Bannissement", archive.Details);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Bannir_SansRaison_Refuse(string raison)
    {
        var (service, _) = await ServiceAsync();
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd);

        await Assert.ThrowsAsync<ArgumentException>(() => service.BannirAsync(cible.Id, raison));
        Assert.False((await LireAsync(cible.Id))!.EstBanni);
    }

    [Fact]
    public async Task Bannir_SoiMeme_Refuse()
    {
        var (service, admin) = await ServiceAsync();

        Assert.Equal(ResultatActionCompte.SoiMeme, await service.BannirAsync(admin.Id, "Test"));
        Assert.False((await LireAsync(admin.Id))!.EstBanni);
    }

    [Fact]
    public async Task Bannir_PasAdmin_Refuse()
    {
        var (service, _) = await ServiceAsync("moderateur");
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd);

        Assert.Equal(ResultatActionCompte.NonAutorise, await service.BannirAsync(cible.Id, "Test"));
        Assert.False((await LireAsync(cible.Id))!.EstBanni);
    }

    [Fact]
    public async Task Bannir_DejaBanni_OuIntrouvable()
    {
        var (service, _) = await ServiceAsync();
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd);
        await service.BannirAsync(cible.Id, "Une fois");

        Assert.Equal(ResultatActionCompte.DejaFait, await service.BannirAsync(cible.Id, "Deux fois"));
        Assert.Equal(ResultatActionCompte.Introuvable, await service.BannirAsync(9999, "Test"));
    }

    [Fact]
    public async Task Debannir_RetablitLeCompteEtEnvoieUnCourriel()
    {
        var (service, _) = await ServiceAsync();
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd, courriel: "marie@exemple.ca");
        await service.BannirAsync(cible.Id, "Erreur");
        await _boite.AttendreAsync(1);

        Assert.Equal(ResultatActionCompte.Succes, await service.DebannirAsync(cible.Id));

        var enBase = await LireAsync(cible.Id);
        Assert.False(enBase!.EstBanni);
        Assert.Null(enBase.RaisonBannissement);
        var courriels = await _boite.AttendreAsync(2);
        Assert.Contains(courriels, c => c.Sujet == ModelesCourriel.SujetDebannissement);
        Assert.Equal(ResultatActionCompte.DejaFait, await service.DebannirAsync(cible.Id));
    }

    // ---------- Effet sur la connexion ----------

    [Fact]
    public async Task Banni_NePeutPlusSeConnecter()
    {
        var (service, _) = await ServiceAsync();
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "marie");
        await service.BannirAsync(cible.Id, "Spam");

        var auth = new AuthService(_bd, Fabrique.OptionsCourriel(), new EphemeralDataProtectionProvider());

        var (resultat, user) = await auth.ConnexionAsync("marie", Fabrique.MotDePasse);
        Assert.Equal(ResultatConnexion.Banni, resultat);
        Assert.Equal("Spam", user!.RaisonBannissement);

        // Mauvais mot de passe : on ne revele pas que le compte est banni.
        Assert.Equal(ResultatConnexion.Invalide, (await auth.ConnexionAsync("marie", "mauvais")).Resultat);
    }

    [Fact]
    public async Task Banni_SessionDuNavigateurRefuseeAuRechargement()
    {
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd);
        var js = new FauxJSRuntime();
        var protection = new EphemeralDataProtectionProvider();
        await Fabrique.EtatAsync(_bd, cible, js, protection);

        var (service, _) = await ServiceAsync();
        await service.BannirAsync(cible.Id, "Spam");

        // Rechargement de la page : nouveau circuit, meme session du navigateur.
        var etat = new EtatConnexion(new ProtectedSessionStorage(js, protection), _bd);
        await etat.RestaurerAsync();

        Assert.False(etat.isConnected);
    }

    [Fact]
    public async Task Bannir_DeconnecteToutDeSuiteLesOngletsOuverts()
    {
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd);
        var autre = await Fabrique.AjouterUtilisateurAsync(_bd);

        var ongletCible = new EtatConnexion(new ProtectedSessionStorage(new FauxJSRuntime(), new EphemeralDataProtectionProvider()), _bd, _avis);
        await ongletCible.ConnecterAsync(cible);
        var ongletAutre = new EtatConnexion(new ProtectedSessionStorage(new FauxJSRuntime(), new EphemeralDataProtectionProvider()), _bd, _avis);
        await ongletAutre.ConnecterAsync(autre);

        var changements = 0;
        ongletCible.OnChange += () => changements++;

        var (service, _) = await ServiceAsync();
        await service.BannirAsync(cible.Id, "Spam");

        Assert.False(ongletCible.isConnected);
        Assert.True(ongletCible.CompteRetire);
        Assert.Equal(1, changements);
        Assert.True(ongletAutre.isConnected);
    }

    [Fact]
    public async Task AvisComptes_UnAbonneEnErreur_NeBloquePasLesAutres()
    {
        var recus = new List<int>();
        _avis.CompteRetire += _ => throw new InvalidOperationException("circuit ferme");
        _avis.CompteRetire += recus.Add;

        _avis.Retirer(7);

        Assert.Equal([7], recus);
    }

    // ---------- Suppression ----------

    [Fact]
    public async Task Supprimer_RetireLeCompteEtEnvoieUnCourriel()
    {
        var (service, _) = await ServiceAsync();
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "marie", courriel: "marie@exemple.ca");

        Assert.Equal(ResultatActionCompte.Succes, await service.SupprimerAsync(cible.Id, "Compte en double"));

        Assert.Null(await LireAsync(cible.Id));

        var courriel = Assert.Single(await _boite.AttendreAsync(1));
        Assert.Equal("marie@exemple.ca", courriel.Destinataire);
        Assert.Equal(ModelesCourriel.SujetSuppressionCompte, courriel.Sujet);
        Assert.Contains("Bonjour marie", courriel.Corps);
        Assert.Contains(">Compte en double</p>", courriel.Corps);

        await using var db = _bd.CreateDbContext();
        var archive = await db.Archives.SingleAsync();
        Assert.Equal(ServiceArchive.Suppression, archive.Action);
        Assert.Contains("marie@exemple.ca", archive.Details);
        Assert.DoesNotContain("AQAAAA", archive.Details); // aucun hachage de mot de passe
    }

    [Fact]
    public async Task Supprimer_SansRaison_CourrielSansSectionRaison()
    {
        var (service, _) = await ServiceAsync();
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd);

        Assert.Equal(ResultatActionCompte.Succes, await service.SupprimerAsync(cible.Id, null));

        var courriel = Assert.Single(await _boite.AttendreAsync(1));
        Assert.DoesNotContain("Raison :", courriel.Corps);
    }

    [Fact]
    public async Task Supprimer_GardeLesInscriptionsDuCitoyen()
    {
        var (service, _) = await ServiceAsync();
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd, courriel: "marie@exemple.ca");
        var activite = await Fabrique.AjouterActiviteAsync(_bd);
        var citoyen = await Fabrique.AjouterCitoyenAsync(_bd, courriel: "marie@exemple.ca");
        await Fabrique.InscrireAsync(_bd, activite, citoyen);

        await service.SupprimerAsync(cible.Id, null);

        await using var db = _bd.CreateDbContext();
        Assert.Single(db.Inscriptions);
    }

    [Fact]
    public async Task Supprimer_SoiMemeOuPasAdmin_Refuse()
    {
        var (service, admin) = await ServiceAsync();
        Assert.Equal(ResultatActionCompte.SoiMeme, await service.SupprimerAsync(admin.Id, null));

        var (serviceModo, _) = await ServiceAsync("moderateur");
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd);
        Assert.Equal(ResultatActionCompte.NonAutorise, await serviceModo.SupprimerAsync(cible.Id, null));

        Assert.NotNull(await LireAsync(admin.Id));
        Assert.NotNull(await LireAsync(cible.Id));
        await Task.Delay(200);
        Assert.Empty(_boite.Lire());
    }

    [Fact]
    public async Task Supprimer_DeconnecteLOngletOuvert()
    {
        var cible = await Fabrique.AjouterUtilisateurAsync(_bd);
        var onglet = new EtatConnexion(new ProtectedSessionStorage(new FauxJSRuntime(), new EphemeralDataProtectionProvider()), _bd, _avis);
        await onglet.ConnecterAsync(cible);

        var (service, _) = await ServiceAsync();
        await service.SupprimerAsync(cible.Id, null);

        Assert.False(onglet.isConnected);
    }
}
