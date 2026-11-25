using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ProjetInteg2026.Models;
using AnnulerInscription = ProjetInteg2026.Components.Pages.AnnulerInscription;
using GarderInscription = ProjetInteg2026.Components.Pages.GarderInscription;
using ProjetInteg2026.Services;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Pages;

/// <summary>
/// Liens des courriels : « Non, je me desinscris » (/AnnulerInscription) et
/// « Oui, je garde ma place » (/GarderInscription), rendus avec bUnit.
/// </summary>
public sealed class DesinscriptionParCourrielTests : IDisposable
{
    private readonly BaseDonneesTest _bd = new();
    private readonly BoiteCourriels _boite = new();
    private readonly ServiceProvider _conteneur;
    private readonly JetonsInscription _jetons = new(new EphemeralDataProtectionProvider());
    private readonly Bunit.TestContext _ctx = new();

    public DesinscriptionParCourrielTests()
    {
        _conteneur = Fabrique.ConteneurCourriel(_boite.Racine);
    }

    public void Dispose()
    {
        _ctx.Dispose();
        _conteneur.Dispose();
        _boite.Dispose();
        _bd.Dispose();
    }

    private async Task EnregistrerServicesAsync()
    {
        var etat = await Fabrique.EtatAsync(_bd);
        var scopes = _conteneur.GetRequiredService<IServiceScopeFactory>();

        _ctx.Services.AddSingleton<IDbContextFactory<AppDbContext>>(_bd);
        _ctx.Services.AddSingleton(etat);
        _ctx.Services.AddSingleton(_jetons);
        _ctx.Services.AddSingleton(new ServiceArchive(_bd, etat));
        _ctx.Services.AddSingleton(FabriqueNotifications.Creer(_bd, _conteneur, _jetons));
        _ctx.Services.AddSingleton(new ServiceReservations(
            _bd, scopes, _jetons,
            Options.Create(new OptionsReservations { MinutesReservation = 10 }),
            new AdresseSite(Options.Create(new OptionsRappels { UrlSite = "https://site.test" })),
            NullLogger<ServiceReservations>.Instance));
    }

    private async Task<(Activite Activite, Inscription Inscription)> InscriptionAsync(DateTime? date = null)
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, titre: "Yoga", dateHeur: date);
        var citoyen = await Fabrique.AjouterCitoyenAsync(_bd, "Marie", courriel: "marie@exemple.ca");
        return (activite, await Fabrique.InscrireAsync(_bd, activite, citoyen));
    }

    /// <summary>Ouvre la page comme le ferait le lien du courriel : /{Page}?jeton=...</summary>
    private IRenderedComponent<T> Ouvrir<T>(string jeton) where T : IComponent
    {
        _ctx.Services.GetRequiredService<NavigationManager>()
            .NavigateTo($"/{typeof(T).Name}?jeton={Uri.EscapeDataString(jeton)}");
        return _ctx.RenderComponent<T>();
    }

    private async Task<bool> InscriptionExisteAsync(int id)
    {
        await using var db = _bd.CreateDbContext();
        return await db.Inscriptions.AnyAsync(i => i.Id == id);
    }

    // ---------- « Non, je me desinscris » ----------

    [Fact]
    public async Task Annuler_LienDuCourriel_DemandeConfirmationSansRienSupprimer()
    {
        await EnregistrerServicesAsync();
        var (_, inscription) = await InscriptionAsync();

        var page = Ouvrir<AnnulerInscription>(_jetons.Creer(inscription.Id));

        page.WaitForAssertion(() => Assert.Contains("Voulez-vous vraiment annuler", page.Markup));
        Assert.Contains("Yoga", page.Markup);
        // Un antivirus qui ouvre le lien ne doit pas desinscrire la personne.
        Assert.True(await InscriptionExisteAsync(inscription.Id));
    }

    [Fact]
    public async Task Annuler_Clic_SupprimeLInscriptionEtEnvoieLAccuseDeReception()
    {
        await EnregistrerServicesAsync();
        var (_, inscription) = await InscriptionAsync();

        var page = Ouvrir<AnnulerInscription>(_jetons.Creer(inscription.Id));
        page.WaitForAssertion(() => page.Find("button.btn-danger"));
        page.Find("button.btn-danger").Click();

        page.WaitForAssertion(() => Assert.Contains("est annulée", page.Markup));
        Assert.False(await InscriptionExisteAsync(inscription.Id));

        var courriel = Assert.Single(await _boite.AttendreAsync(1));
        Assert.Equal("marie@exemple.ca", courriel.Destinataire);
        Assert.Equal("Inscription annulée : Yoga", courriel.Sujet);

        await using var db = _bd.CreateDbContext();
        Assert.Contains("lien d'un courriel", (await db.Archives.SingleAsync()).Details);
    }

    [Fact]
    public async Task Annuler_LienDejaUtilise_MessageDErreur()
    {
        await EnregistrerServicesAsync();
        var (_, inscription) = await InscriptionAsync();
        var jeton = _jetons.Creer(inscription.Id);

        await using (var db = _bd.CreateDbContext())
            await db.Inscriptions.Where(i => i.Id == inscription.Id).ExecuteDeleteAsync();

        var page = Ouvrir<AnnulerInscription>(jeton);

        page.WaitForAssertion(() => Assert.Contains("déjà été annulée", page.Markup));
        Assert.Empty(page.FindAll("button.btn-danger"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("jeton-falsifie")]
    public async Task Annuler_JetonInvalide_MessageDErreur(string jeton)
    {
        await EnregistrerServicesAsync();
        var (_, inscription) = await InscriptionAsync();

        var page = Ouvrir<AnnulerInscription>(jeton);

        page.WaitForAssertion(() => Assert.Contains("invalide", page.Markup));
        Assert.True(await InscriptionExisteAsync(inscription.Id));
    }

    [Fact]
    public async Task Annuler_JetonDeConfirmation_NeSertPasADesinscrire()
    {
        await EnregistrerServicesAsync();
        var (_, inscription) = await InscriptionAsync();

        var page = Ouvrir<AnnulerInscription>(_jetons.CreerConfirmation(inscription.Id));

        page.WaitForAssertion(() => Assert.Contains("invalide", page.Markup));
    }

    [Fact]
    public async Task Annuler_ActiviteCommencee_Impossible()
    {
        await EnregistrerServicesAsync();
        var (_, inscription) = await InscriptionAsync(DateTime.Now.AddHours(-1));

        var page = Ouvrir<AnnulerInscription>(_jetons.Creer(inscription.Id));

        page.WaitForAssertion(() => Assert.Contains("déjà commencée ou terminée", page.Markup));
        Assert.True(await InscriptionExisteAsync(inscription.Id));
    }

    [Fact]
    public async Task Annuler_JetonDUnRappel_Fonctionne()
    {
        await EnregistrerServicesAsync();
        var (activite, inscription) = await InscriptionAsync();

        await using (var db = _bd.CreateDbContext())
        {
            db.Rappels.Add(new Rappel
            {
                IdInscription = inscription.Id,
                IdActivite = activite.Id,
                Courriel = "marie@exemple.ca",
                TypeRappel = "J-2",
                Statut = "Envoye",
                JetonAnnulation = "jeton-rappel-123",
                DateCreation = DateTime.UtcNow,
                DateDerniereTentative = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var page = Ouvrir<AnnulerInscription>("jeton-rappel-123");
        page.WaitForAssertion(() => page.Find("button.btn-danger"));
        page.Find("button.btn-danger").Click();

        page.WaitForAssertion(() => Assert.Contains("est annulée", page.Markup));
        Assert.False(await InscriptionExisteAsync(inscription.Id));
    }

    // ---------- « Oui, je garde ma place » ----------

    [Fact]
    public async Task Garder_LienDuCourriel_ConfirmeQueLaPlaceEstConservee()
    {
        await EnregistrerServicesAsync();
        var (_, inscription) = await InscriptionAsync();
        var jeton = _jetons.Creer(inscription.Id);

        var page = Ouvrir<GarderInscription>(jeton);

        page.WaitForAssertion(() => Assert.Contains("est conservée", page.Markup));
        Assert.Contains("Yoga", page.Markup);
        Assert.True(await InscriptionExisteAsync(inscription.Id));
        // On peut encore changer d'idee depuis cette page.
        Assert.Equal($"/AnnulerInscription?jeton={Uri.EscapeDataString(jeton)}",
            page.Find("a.btn-outline-danger").GetAttribute("href"));
    }

    [Fact]
    public async Task Garder_InscriptionAnnulee_MessageDErreur()
    {
        await EnregistrerServicesAsync();

        var page = Ouvrir<GarderInscription>(_jetons.Creer(9999));

        page.WaitForAssertion(() => Assert.Contains("invalide, ou l'inscription a été annulée", page.Markup));
    }

    [Fact]
    public async Task Garder_InscriptionProvisoire_RenvoieAuLienDeConfirmation()
    {
        await EnregistrerServicesAsync();
        var activite = await Fabrique.AjouterActiviteAsync(_bd);
        var inscription = await Fabrique.InscrireAsync(_bd, activite, await Fabrique.AjouterCitoyenAsync(_bd), Inscription.Provisoire);

        var page = Ouvrir<GarderInscription>(_jetons.Creer(inscription.Id));

        page.WaitForAssertion(() => Assert.Contains("pas encore confirmée", page.Markup));
    }
}
