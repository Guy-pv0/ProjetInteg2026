using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Services;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Services;

public sealed class AuthServiceTests : IDisposable
{
    private readonly BaseDonneesTest _bd = new();
    private readonly EphemeralDataProtectionProvider _protection = new();

    private AuthService Service(Action<OptionsCourriel>? options = null) =>
        new(_bd, Fabrique.OptionsCourriel(options), _protection);

    public void Dispose() => _bd.Dispose();

    // ---------- Creation de compte ----------

    [Fact]
    public async Task Creer_CompteEnAttenteAvecJeton()
    {
        var (resultat, user, jeton) = await Service().CreerAsync("bob", "bob@exemple.ca", "Secret1!", "citoyen", "819-555-1234");

        Assert.Equal(ResultatCreation.Succes, resultat);
        Assert.NotNull(user);
        Assert.False(user!.EstValide);
        Assert.Matches("^[0-9A-F]{64}$", jeton);

        await using var db = _bd.CreateDbContext();
        var enBase = await db.Utilisateurs.SingleAsync();
        Assert.Equal(jeton, enBase.JetonValidation);
        Assert.Equal("819-555-1234", enBase.Telephone);
    }

    [Fact]
    public async Task Creer_MotDePasseJamaisStockeEnClair()
    {
        await Service().CreerAsync("bob", "bob@exemple.ca", "Secret1!", "citoyen", "819-555-1234");

        await using var db = _bd.CreateDbContext();
        var hache = (await db.Utilisateurs.SingleAsync()).MotDePasse;
        Assert.NotEqual("Secret1!", hache);
        Assert.DoesNotContain("Secret1!", hache);
        Assert.True(hache.Length > 40);
    }

    [Fact]
    public async Task Creer_DeuxComptes_MotsDePasseIdentiques_HachesDifferents()
    {
        var service = Service();
        await service.CreerAsync("bob", "bob@exemple.ca", "Secret1!", "citoyen", "819-555-1234");
        await service.CreerAsync("alice", "alice@exemple.ca", "Secret1!", "citoyen", "819-555-1234");

        await using var db = _bd.CreateDbContext();
        var haches = await db.Utilisateurs.Select(u => u.MotDePasse).ToListAsync();
        Assert.NotEqual(haches[0], haches[1]);
    }

    [Fact]
    public async Task Creer_JetonExpireSelonLaConfiguration()
    {
        var avant = DateTime.UtcNow;
        var (_, user, _) = await Service(o => o.HeuresValiditeJeton = 48)
            .CreerAsync("bob", "bob@exemple.ca", "x", "admin");

        Assert.InRange(user!.JetonExpiration!.Value, avant.AddHours(48), DateTime.UtcNow.AddHours(48));
    }

    [Fact]
    public async Task Creer_EspacesRetires()
    {
        var (_, user, _) = await Service().CreerAsync("  bob  ", "  bob@exemple.ca ", "x", "citoyen", " 819-555-1234 ");

        Assert.Equal("bob", user!.Identifiant);
        Assert.Equal("bob@exemple.ca", user.Courriel);
        Assert.Equal("819-555-1234", user.Telephone);
    }

    [Fact]
    public async Task Creer_IdentifiantDejaUtilise()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");

        var (resultat, user, _) = await Service().CreerAsync("bob", "autre@exemple.ca", "x", "admin");

        Assert.Equal(ResultatCreation.IdentifiantDejaUtilise, resultat);
        Assert.Null(user);
    }

    [Fact]
    public async Task Creer_CourrielDejaUtilise()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob", courriel: "bob@exemple.ca");

        var (resultat, _, _) = await Service().CreerAsync("robert", "bob@exemple.ca", "x", "admin");

        Assert.Equal(ResultatCreation.CourrielDejaUtilise, resultat);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("8195551234")]
    [InlineData("819-555-12345")]
    public async Task Creer_CitoyenSansTelephoneValide_Refuse(string? telephone)
    {
        var (resultat, _, _) = await Service().CreerAsync("bob", "bob@exemple.ca", "x", "citoyen", telephone);

        Assert.Equal(ResultatCreation.TelephoneInvalide, resultat);
        await using var db = _bd.CreateDbContext();
        Assert.Empty(db.Utilisateurs);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("moderateur")]
    [InlineData("gestionnaire")]
    public async Task Creer_Personnel_TelephoneNonRequisNiConserve(string role)
    {
        var (resultat, user, _) = await Service().CreerAsync("bob", "bob@exemple.ca", "x", role, "819-555-1234");

        Assert.Equal(ResultatCreation.Succes, resultat);
        Assert.Equal(role, user!.Role);
        Assert.Null(user.Telephone);
    }

    [Theory]
    [InlineData("superadmin")]
    [InlineData("Admin")]
    [InlineData("")]
    public async Task Creer_RoleInconnu_Exception(string role)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Service().CreerAsync("bob", "bob@exemple.ca", "x", role));
    }

    // ---------- Validation du courriel ----------

    [Fact]
    public async Task Valider_ActiveLeCompteEtEffaceLeJeton()
    {
        var service = Service();
        var (_, _, jeton) = await service.CreerAsync("bob", "bob@exemple.ca", "x", "admin");

        var (resultat, user) = await service.ValiderCourrielAsync(jeton);

        Assert.Equal(ResultatValidation.Succes, resultat);
        await using var db = _bd.CreateDbContext();
        var enBase = await db.Utilisateurs.SingleAsync(u => u.Id == user!.Id);
        Assert.True(enBase.EstValide);
        Assert.Null(enBase.JetonValidation);
        Assert.Null(enBase.JetonExpiration);
    }

    [Fact]
    public async Task Valider_LienUtiliseDeuxFois_JetonInconnu()
    {
        var service = Service();
        var (_, _, jeton) = await service.CreerAsync("bob", "bob@exemple.ca", "x", "admin");
        await service.ValiderCourrielAsync(jeton);

        var (resultat, _) = await service.ValiderCourrielAsync(jeton);

        Assert.Equal(ResultatValidation.JetonInconnu, resultat);
    }

    [Fact]
    public async Task Valider_JetonExpire_CompteResteInactif()
    {
        var service = Service();
        var (_, user, jeton) = await service.CreerAsync("bob", "bob@exemple.ca", "x", "admin");
        await using (var db = _bd.CreateDbContext())
        {
            var enBase = await db.Utilisateurs.SingleAsync();
            enBase.JetonExpiration = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var (resultat, _) = await service.ValiderCourrielAsync(jeton);

        Assert.Equal(ResultatValidation.JetonExpire, resultat);
        await using var verif = _bd.CreateDbContext();
        Assert.False((await verif.Utilisateurs.SingleAsync(u => u.Id == user!.Id)).EstValide);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    public async Task Valider_JetonAbsentOuInconnu(string? jeton)
    {
        await Service().CreerAsync("bob", "bob@exemple.ca", "x", "admin");

        var (resultat, user) = await Service().ValiderCourrielAsync(jeton);

        Assert.Equal(ResultatValidation.JetonInconnu, resultat);
        Assert.Null(user);
    }

    [Fact]
    public async Task RegenererJeton_RemplaceLAncien()
    {
        var service = Service();
        var (_, user, ancien) = await service.CreerAsync("bob", "bob@exemple.ca", "x", "admin");

        var nouveau = await service.RegenererJetonAsync(user!.Id);

        Assert.NotNull(nouveau);
        Assert.NotEqual(ancien, nouveau);
        Assert.Equal(ResultatValidation.JetonInconnu, (await service.ValiderCourrielAsync(ancien)).Resultat);
        Assert.Equal(ResultatValidation.Succes, (await service.ValiderCourrielAsync(nouveau)).Resultat);
    }

    [Fact]
    public async Task RegenererJeton_CompteDejaValideOuInexistant_Null()
    {
        var valide = await Fabrique.AjouterUtilisateurAsync(_bd, estValide: true);

        Assert.Null(await Service().RegenererJetonAsync(valide.Id));
        Assert.Null(await Service().RegenererJetonAsync(9999));
    }

    // ---------- Connexion ----------

    [Fact]
    public async Task Connexion_ParIdentifiant()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");

        var (resultat, user) = await Service().ConnexionAsync("bob", Fabrique.MotDePasse);

        Assert.Equal(ResultatConnexion.Succes, resultat);
        Assert.Equal("bob", user!.Identifiant);
    }

    [Fact]
    public async Task Connexion_ParCourriel()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob", courriel: "bob@exemple.ca");

        var (resultat, _) = await Service().ConnexionAsync("  bob@exemple.ca ", Fabrique.MotDePasse);

        Assert.Equal(ResultatConnexion.Succes, resultat);
    }

    [Fact]
    public async Task Connexion_MauvaisMotDePasse_Invalide()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");

        var (resultat, user) = await Service().ConnexionAsync("bob", "mauvais");

        Assert.Equal(ResultatConnexion.Invalide, resultat);
        Assert.Null(user);
    }

    [Fact]
    public async Task Connexion_MotDePasseSensibleALaCasse()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");

        var (resultat, _) = await Service().ConnexionAsync("bob", Fabrique.MotDePasse.ToUpperInvariant());

        Assert.Equal(ResultatConnexion.Invalide, resultat);
    }

    [Fact]
    public async Task Connexion_CompteInexistant_MemeReponseQueMauvaisMotDePasse()
    {
        // Ne pas permettre de deviner quels identifiants existent.
        var (resultat, user) = await Service().ConnexionAsync("personne", "x");

        Assert.Equal(ResultatConnexion.Invalide, resultat);
        Assert.Null(user);
    }

    [Fact]
    public async Task Connexion_CourrielNonValide_SeulementAvecLeBonMotDePasse()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob", estValide: false);

        Assert.Equal(ResultatConnexion.CourrielNonValide, (await Service().ConnexionAsync("bob", Fabrique.MotDePasse)).Resultat);
        Assert.Equal(ResultatConnexion.Invalide, (await Service().ConnexionAsync("bob", "mauvais")).Resultat);
    }

    [Fact]
    public async Task Connexion_MotDePasseEnClairEnBase_RefuseSansPlanter()
    {
        await using (var db = _bd.CreateDbContext())
        {
            db.Utilisateurs.Add(new() { Identifiant = "ancien", MotDePasse = "motdepasse", Courriel = "a@exemple.ca", EstValide = true });
            await db.SaveChangesAsync();
        }

        var (resultat, _) = await Service().ConnexionAsync("ancien", "motdepasse");

        Assert.Equal(ResultatConnexion.Invalide, resultat);
    }

    // ---------- Mot de passe oublie ----------

    [Fact]
    public async Task Reinitialisation_CycleComplet()
    {
        var service = Service();
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");

        var (user, jeton) = await service.DemanderReinitialisationAsync("bob");
        Assert.NotNull(user);
        Assert.Equal("bob", (await service.VerifierJetonReinitialisationAsync(jeton))!.Identifiant);

        Assert.True(await service.ReinitialiserMotDePasseAsync(jeton, "Nouveau456!"));

        Assert.Equal(ResultatConnexion.Invalide, (await service.ConnexionAsync("bob", Fabrique.MotDePasse)).Resultat);
        Assert.Equal(ResultatConnexion.Succes, (await service.ConnexionAsync("bob", "Nouveau456!")).Resultat);
    }

    [Fact]
    public async Task Reinitialisation_LienNeSertQuUneFois()
    {
        var service = Service();
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");
        var (_, jeton) = await service.DemanderReinitialisationAsync("bob");

        Assert.True(await service.ReinitialiserMotDePasseAsync(jeton, "Premier1!"));
        Assert.False(await service.ReinitialiserMotDePasseAsync(jeton, "Deuxieme2!"));
        Assert.Null(await service.VerifierJetonReinitialisationAsync(jeton));
    }

    [Fact]
    public async Task Reinitialisation_InvalideSiLeMotDePasseAChangeEntreTemps()
    {
        var service = Service();
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");
        var (_, premier) = await service.DemanderReinitialisationAsync("bob");
        var (_, second) = await service.DemanderReinitialisationAsync("bob");

        Assert.True(await service.ReinitialiserMotDePasseAsync(second, "Nouveau1!"));

        Assert.False(await service.ReinitialiserMotDePasseAsync(premier, "Pirate1!"));
    }

    [Fact]
    public async Task Reinitialisation_ValideAussiLeCourriel()
    {
        var service = Service();
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob", estValide: false);
        var (_, jeton) = await service.DemanderReinitialisationAsync("bob");

        await service.ReinitialiserMotDePasseAsync(jeton, "Nouveau1!");

        Assert.Equal(ResultatConnexion.Succes, (await service.ConnexionAsync("bob", "Nouveau1!")).Resultat);
    }

    [Fact]
    public async Task Reinitialisation_LienExpire()
    {
        var service = Service(o => o.MinutesValiditeReinitialisation = 0);
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");
        var (_, jeton) = await service.DemanderReinitialisationAsync("bob");

        await Task.Delay(20);

        Assert.Null(await service.VerifierJetonReinitialisationAsync(jeton));
        Assert.False(await service.ReinitialiserMotDePasseAsync(jeton, "Nouveau1!"));
    }

    [Fact]
    public async Task Reinitialisation_CompteInconnuOuSansCourriel_AucunJeton()
    {
        await using (var db = _bd.CreateDbContext())
        {
            db.Utilisateurs.Add(new() { Identifiant = "sanscourriel", MotDePasse = "x", EstValide = true });
            await db.SaveChangesAsync();
        }

        Assert.Equal((null, null), await Service().DemanderReinitialisationAsync("personne"));
        Assert.Equal((null, null), await Service().DemanderReinitialisationAsync("sanscourriel"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("n-importe-quoi")]
    public async Task Reinitialisation_JetonInvalide(string? jeton)
    {
        Assert.Null(await Service().VerifierJetonReinitialisationAsync(jeton));
        Assert.False(await Service().ReinitialiserMotDePasseAsync(jeton, "x"));
    }

    [Fact]
    public async Task Reinitialisation_JetonDUnAutreServeur_Refuse()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");
        var (_, jeton) = await new AuthService(_bd, Fabrique.OptionsCourriel(), new EphemeralDataProtectionProvider())
            .DemanderReinitialisationAsync("bob");

        Assert.Null(await Service().VerifierJetonReinitialisationAsync(jeton));
    }

    [Fact]
    public async Task Reinitialisation_JetonNeRevelePasLeMotDePasse()
    {
        await Fabrique.AjouterUtilisateurAsync(_bd, identifiant: "bob");
        var (user, jeton) = await Service().DemanderReinitialisationAsync("bob");

        Assert.DoesNotContain(user!.MotDePasse, jeton);
    }
}
