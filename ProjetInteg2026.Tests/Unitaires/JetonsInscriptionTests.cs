using Microsoft.AspNetCore.DataProtection;
using ProjetInteg2026.Services;

namespace ProjetInteg2026.Tests.Unitaires;

public class JetonsInscriptionTests
{
    private readonly EphemeralDataProtectionProvider _protection = new();

    [Theory]
    [InlineData(1)]
    [InlineData(42)]
    [InlineData(int.MaxValue)]
    public void Creer_PuisLire_RetrouveLId(int id)
    {
        var jetons = new JetonsInscription(_protection);

        Assert.Equal(id, jetons.Lire(jetons.Creer(id)));
    }

    [Fact]
    public void Jeton_NeContientPasLIdEnClair()
    {
        var jeton = new JetonsInscription(_protection).Creer(123456);

        Assert.DoesNotContain("123456", jeton);
    }

    [Fact]
    public void Jeton_PasseTelQuelDansUneUrl()
    {
        var jeton = new JetonsInscription(_protection).Creer(7);

        Assert.Matches("^[A-Za-z0-9_-]+$", jeton);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("pas-un-jeton")]
    [InlineData("CfDJ8AAAAAAAAAAAAAAAAAAAAAA")]
    public void Lire_JetonInvalide_RetourneNull(string? jeton)
    {
        Assert.Null(new JetonsInscription(_protection).Lire(jeton));
    }

    [Fact]
    public void Lire_JetonFalsifie_RetourneNull()
    {
        var jetons = new JetonsInscription(_protection);
        var jeton = jetons.Creer(5);
        var falsifie = jeton[..^2] + (jeton[^2] == 'A' ? "B" : "A") + jeton[^1];

        Assert.Null(jetons.Lire(falsifie));
    }

    [Fact]
    public void Lire_JetonDUnAutreUsage_RetourneNull()
    {
        // Un jeton de reinitialisation de mot de passe ne doit pas annuler une inscription.
        var autre = _protection.CreateProtector("ProjetInteg2026.ReinitialiserMotDePasse").Protect("5");

        Assert.Null(new JetonsInscription(_protection).Lire(autre));
    }

    [Fact]
    public void Confirmation_PuisLire_RetrouveLId()
    {
        var jetons = new JetonsInscription(_protection);

        Assert.Equal(42, jetons.LireConfirmation(jetons.CreerConfirmation(42)));
    }

    [Fact]
    public void JetonsAnnulationEtConfirmation_NeSontPasInterchangeables()
    {
        var jetons = new JetonsInscription(_protection);

        // Le lien d'annulation ne doit pas confirmer, ni le lien de confirmation annuler.
        Assert.Null(jetons.LireConfirmation(jetons.Creer(5)));
        Assert.Null(jetons.Lire(jetons.CreerConfirmation(5)));
    }

    [Fact]
    public void Lire_JetonDUneAutreInstallation_RetourneNull()
    {
        var jeton = new JetonsInscription(new EphemeralDataProtectionProvider()).Creer(5);

        Assert.Null(new JetonsInscription(_protection).Lire(jeton));
    }
}
