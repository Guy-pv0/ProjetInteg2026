using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using NSubstitute;
using ProjetInteg2026.Services;

namespace ProjetInteg2026.Tests.Unitaires;

public class AdresseSiteTests
{
    private static AdresseSite Creer(string urlConfiguree, params string[] ecoutees)
    {
        var adresses = new ServerAddressesFeature();
        foreach (var adresse in ecoutees)
            adresses.Addresses.Add(adresse);

        var fonctions = new FeatureCollection();
        fonctions.Set<IServerAddressesFeature>(adresses);

        var serveur = Substitute.For<IServer>();
        serveur.Features.Returns(fonctions);

        return new AdresseSite(Options.Create(new OptionsRappels { UrlSite = urlConfiguree }), serveur);
    }

    [Fact]
    public void ProfilHttp_ConfigurationSurUnAutrePort_PrendLePortEcoute()
    {
        // Le bogue : lien vers https://localhost:7087 alors que l'application tourne sur 5062.
        var adresse = Creer("https://localhost:7087", "http://localhost:5062");

        Assert.Equal("http://localhost:5062", adresse.Url);
    }

    [Fact]
    public void ProfilHttps_ConfigurationEcoutee_LaGarde()
    {
        var adresse = Creer("https://localhost:7087/", "http://localhost:5062", "https://localhost:7087");

        Assert.Equal("https://localhost:7087", adresse.Url);
    }

    [Fact]
    public void SansConfiguration_PrefereHttps()
    {
        var adresse = Creer("", "http://localhost:5062", "https://localhost:7087");

        Assert.Equal("https://localhost:7087", adresse.Url);
    }

    [Theory]
    [InlineData("http://[::]:8080")]
    [InlineData("http://+:8080")]
    [InlineData("http://*:8080")]
    [InlineData("http://0.0.0.0:8080")]
    public void ToutesLesInterfaces_DevientLocalhost(string ecoutee)
    {
        Assert.Equal("http://localhost:8080", Creer("", ecoutee).Url);
    }

    [Fact]
    public void VraiDomaine_EstToujoursGarde()
    {
        // Derriere un proxy, le serveur ecoute sur un port interne.
        var adresse = Creer("https://activites.v3r.net", "http://localhost:5000");

        Assert.Equal("https://activites.v3r.net", adresse.Url);
    }

    [Fact]
    public void ServeurPasEncoreDemarre_PrendLaConfiguration()
    {
        Assert.Equal("https://localhost:7087", Creer("https://localhost:7087").Url);
    }
}
