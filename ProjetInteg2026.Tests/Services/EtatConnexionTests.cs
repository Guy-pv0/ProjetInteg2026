using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;
using ProjetInteg2026.Services;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Services;

public sealed class EtatConnexionTests : IDisposable
{
    private readonly BaseDonneesTest _bd = new();
    private readonly FauxJSRuntime _navigateur = new();
    private readonly EphemeralDataProtectionProvider _protection = new();

    public void Dispose() => _bd.Dispose();

    private EtatConnexion NouveauCircuit() =>
        new(new ProtectedSessionStorage(_navigateur, _protection), _bd);

    [Fact]
    public void ParDefaut_Deconnecte()
    {
        var etat = NouveauCircuit();

        Assert.False(etat.isConnected);
        Assert.False(etat.isGestionnaire);
        Assert.False(etat.EstRestaure);
        Assert.Equal("/", etat.PageDeDemarrage);
    }

    // Trois niveaux hierarchiques : chacun garde les droits des niveaux en dessous.
    [Theory]
    [InlineData("admin", true, true, true)]
    [InlineData("moderateur", false, true, true)]
    [InlineData("gestionnaire", false, false, true)]
    [InlineData("citoyen", false, false, false)]
    public async Task NiveauxDeDroit(string role, bool admin, bool moderateur, bool gestionnaire)
    {
        var etat = NouveauCircuit();
        await etat.ConnecterAsync(new Utilisateur { Id = 3, Role = role });

        Assert.True(etat.isConnected);
        Assert.Equal(admin, etat.isAdmin);
        Assert.Equal(moderateur, etat.isModerateur);
        Assert.Equal(gestionnaire, etat.isGestionnaire);
    }

    [Theory]
    [InlineData("admin", "/Admin/3")]
    [InlineData("moderateur", "/Admin/3")]
    [InlineData("gestionnaire", "/Admin/3")]
    [InlineData("citoyen", "/")]
    public async Task PageDeDemarrage_SelonLeRole(string role, string attendu)
    {
        var etat = NouveauCircuit();
        await etat.ConnecterAsync(new Utilisateur { Id = 3, Role = role });

        Assert.Equal(attendu, etat.PageDeDemarrage);
    }

    [Fact]
    public async Task SessionStockee_SeulementLId_EtChiffree()
    {
        var etat = NouveauCircuit();
        await etat.ConnecterAsync(new Utilisateur { Id = 3, Identifiant = "bob", MotDePasse = "hache-secret" });

        var valeur = Assert.Single(_navigateur.Stockage).Value;
        Assert.DoesNotContain("bob", valeur);
        Assert.DoesNotContain("hache-secret", valeur);
    }

    [Fact]
    public async Task Restaurer_RetrouveLUtilisateurApresRechargement()
    {
        var user = await Fabrique.AjouterUtilisateurAsync(_bd, role: "admin");
        await NouveauCircuit().ConnecterAsync(user);

        var recharge = NouveauCircuit();
        await recharge.RestaurerAsync();

        Assert.True(recharge.EstRestaure);
        Assert.Equal(user.Id, recharge.Utilisateur?.Id);
        Assert.True(recharge.isAdmin);
    }

    [Fact]
    public async Task Restaurer_RelitLeRoleEnBase()
    {
        // Un admin retrograde perd ses droits au prochain chargement.
        var user = await Fabrique.AjouterUtilisateurAsync(_bd, role: "admin");
        await NouveauCircuit().ConnecterAsync(user);
        await using (var db = _bd.CreateDbContext())
        {
            (await db.Utilisateurs.SingleAsync()).Role = "gestionnaire";
            await db.SaveChangesAsync();
        }

        var recharge = NouveauCircuit();
        await recharge.RestaurerAsync();

        Assert.False(recharge.isAdmin);
        Assert.True(recharge.isGestionnaire);
    }

    [Fact]
    public async Task Restaurer_CompteSupprime_Deconnecte()
    {
        var user = await Fabrique.AjouterUtilisateurAsync(_bd);
        await NouveauCircuit().ConnecterAsync(user);
        await using (var db = _bd.CreateDbContext())
        {
            db.Utilisateurs.Remove(await db.Utilisateurs.SingleAsync());
            await db.SaveChangesAsync();
        }

        var recharge = NouveauCircuit();
        await recharge.RestaurerAsync();

        Assert.False(recharge.isConnected);
        Assert.True(recharge.EstRestaure);
    }

    [Fact]
    public async Task Restaurer_CompteNonValide_Deconnecte()
    {
        var user = await Fabrique.AjouterUtilisateurAsync(_bd, estValide: false);
        await NouveauCircuit().ConnecterAsync(user);

        var recharge = NouveauCircuit();
        await recharge.RestaurerAsync();

        Assert.False(recharge.isConnected);
    }

    [Fact]
    public async Task Restaurer_StockageIllisible_DeconnecteSansException()
    {
        var user = await Fabrique.AjouterUtilisateurAsync(_bd);
        await NouveauCircuit().ConnecterAsync(user);

        // Cles de protection changees (redemarrage sans cles persistees).
        var autreServeur = new EtatConnexion(new ProtectedSessionStorage(_navigateur, new EphemeralDataProtectionProvider()), _bd);
        await autreServeur.RestaurerAsync();

        Assert.False(autreServeur.isConnected);
        Assert.True(autreServeur.EstRestaure);
    }

    [Fact]
    public async Task Restaurer_JavaScriptIndisponible_DeconnecteSansException()
    {
        _navigateur.Indisponible = true;
        var etat = NouveauCircuit();

        await etat.RestaurerAsync();

        Assert.False(etat.isConnected);
        Assert.True(etat.EstRestaure);
    }

    [Fact]
    public async Task Restaurer_UneSeuleFoisParCircuit()
    {
        var etat = NouveauCircuit();
        var notifications = 0;
        etat.OnChange += () => notifications++;

        await etat.RestaurerAsync();
        await etat.RestaurerAsync();

        Assert.Equal(1, notifications);
    }

    [Fact]
    public async Task Deconnecter_VideLaSessionEtNotifie()
    {
        var etat = NouveauCircuit();
        await etat.ConnecterAsync(new Utilisateur { Id = 3 });
        var notifie = false;
        etat.OnChange += () => notifie = true;

        await etat.DeconnecterAsync();

        Assert.False(etat.isConnected);
        Assert.Empty(_navigateur.Stockage);
        Assert.True(notifie);

        var recharge = NouveauCircuit();
        await recharge.RestaurerAsync();
        Assert.False(recharge.isConnected);
    }
}
