using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;
using ProjetInteg2026.Services;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Services;

public sealed class ServiceArchiveTests : IDisposable
{
    private readonly BaseDonneesTest _bd = new();

    public void Dispose() => _bd.Dispose();

    [Fact]
    public async Task Enregistrer_ConserveUneCopieDeLUtilisateur()
    {
        var admin = await Fabrique.AjouterUtilisateurAsync(_bd, role: "admin", identifiant: "chef");
        var archive = new ServiceArchive(_bd, await Fabrique.EtatAsync(_bd, admin));

        await archive.EnregistrerAsync(ServiceArchive.Suppression, "Activité", 12, new { Titre = "Yoga" });

        await using var db = _bd.CreateDbContext();
        var ligne = await db.Archives.SingleAsync();
        Assert.Equal(admin.Id, ligne.IdUtilisateur);
        Assert.Equal("chef", ligne.Identifiant);
        Assert.Equal("Suppression", ligne.Action);
        Assert.Equal("Activité", ligne.TypeEntite);
        Assert.Equal(12, ligne.IdEntite);
        Assert.InRange(ligne.DateAction, DateTime.Now.AddMinutes(-1), DateTime.Now);
    }

    [Fact]
    public async Task Enregistrer_Visiteur_SansUtilisateur()
    {
        var archive = new ServiceArchive(_bd, await Fabrique.EtatAsync(_bd));

        await archive.EnregistrerAsync(ServiceArchive.Suppression, "Inscription", 1, null);

        await using var db = _bd.CreateDbContext();
        var ligne = await db.Archives.SingleAsync();
        Assert.Null(ligne.IdUtilisateur);
        Assert.Null(ligne.Details);
    }

    [Fact]
    public async Task Enregistrer_DetailsEnJsonAvecAccentsLisibles()
    {
        var archive = new ServiceArchive(_bd, await Fabrique.EtatAsync(_bd));

        await archive.EnregistrerAsync(ServiceArchive.Creation, "Activité", 1, new { Lieu = "Île Saint-Quentin" });

        await using var db = _bd.CreateDbContext();
        var details = (await db.Archives.SingleAsync()).Details!;
        Assert.Contains("Île Saint-Quentin", details);
        Assert.Equal("Île Saint-Quentin", JsonDocument.Parse(details).RootElement.GetProperty("Lieu").GetString());
    }

    [Fact]
    public void Constantes_ValeursAttenduesEnBase()
    {
        Assert.Equal("Création", ServiceArchive.Creation);
        Assert.Equal("Modification", ServiceArchive.Modification);
        Assert.Equal("Suppression", ServiceArchive.Suppression);
    }

    [Fact]
    public async Task Changements_SeulementLesChampsModifies()
    {
        var activite = await Fabrique.AjouterActiviteAsync(_bd, titre: "Avant", capacite: 10);
        await using var db = _bd.CreateDbContext();
        var suivie = await db.Activites.SingleAsync();

        suivie.Titre = "Apres";
        suivie.CapaciteMax = 10; // meme valeur : ne compte pas

        var changements = ServiceArchive.Changements(db.Entry(suivie));

        var titre = Assert.Single(changements);
        Assert.Equal(nameof(Activite.Titre), titre.Key);
        var json = JsonSerializer.Serialize(titre.Value);
        Assert.Contains("\"avant\":\"Avant\"", json);
        Assert.Contains("\"apres\":\"Apres\"", json);
        _ = activite;
    }

    [Fact]
    public async Task Changements_AucuneModification_DictionnaireVide()
    {
        await Fabrique.AjouterActiviteAsync(_bd);
        await using var db = _bd.CreateDbContext();
        var suivie = await db.Activites.SingleAsync();

        Assert.Empty(ServiceArchive.Changements(db.Entry(suivie)));
    }

    [Fact]
    public void Instantane_CopieLesChampsSansLesCollections()
    {
        var activite = new Activite
        {
            Id = 4, Titre = "Yoga", Description = "d", Lieu = "l", CapaciteMax = 3, ImageRef = "i",
            DateHeur = new DateTime(2026, 12, 1, 10, 0, 0)
        };
        activite.Inscriptions.Add(new Inscription());

        var json = JsonSerializer.Serialize(ServiceArchive.Instantane(activite));

        Assert.Contains("\"Titre\":\"Yoga\"", json);
        Assert.Contains("\"CapaciteMax\":3", json);
        Assert.DoesNotContain("Inscriptions", json);
        Assert.DoesNotContain("Categories", json);
    }
}
