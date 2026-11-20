using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProjetInteg2026.Models;
using ProjetInteg2026.Services;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Services;

public sealed class ServicePropositionsTests : IDisposable
{
    private readonly BaseDonneesTest _bd = new();
    private readonly BoiteCourriels _boite = new();
    private readonly ServiceProvider _conteneur;

    public ServicePropositionsTests() => _conteneur = Fabrique.ConteneurCourriel(_boite.Racine);

    public void Dispose()
    {
        _conteneur.Dispose();
        _boite.Dispose();
        _bd.Dispose();
    }

    private ServicePropositions Creer(EtatConnexion etat) =>
        new(_bd, etat, new ServiceArchive(_bd, etat),
            FabriqueNotifications.Creer(_bd, _conteneur, new JetonsInscription(new EphemeralDataProtectionProvider())));

    private async Task<ServicePropositions> ServiceAsync(string? role)
    {
        Utilisateur? user = role is null ? null : await Fabrique.AjouterUtilisateurAsync(_bd, role: role);
        var etat = await Fabrique.EtatAsync(_bd, user);
        return Creer(etat);
    }

    // ---------- Soumission ----------

    [Fact]
    public async Task Soumettre_Visiteur_EnregistreEnAttente()
    {
        var service = await ServiceAsync(null);

        await service.SoumettreAsync(Fabrique.PropositionValide());

        await using var db = _bd.CreateDbContext();
        var enBase = await db.PropositionsActivite.SingleAsync();
        Assert.Equal(PropositionActivite.EnAttente, enBase.Statut);
        Assert.Null(enBase.IdUtilisateur);
        Assert.InRange(enBase.DateSoumission, DateTime.Now.AddMinutes(-1), DateTime.Now);
    }

    [Fact]
    public async Task Soumettre_CitoyenConnecte_LieLeCompte()
    {
        var citoyen = await Fabrique.AjouterUtilisateurAsync(_bd, role: "citoyen");
        var etat = await Fabrique.EtatAsync(_bd, citoyen);
        var service = Creer(etat);

        await service.SoumettreAsync(Fabrique.PropositionValide());

        await using var db = _bd.CreateDbContext();
        Assert.Equal(citoyen.Id, (await db.PropositionsActivite.SingleAsync()).IdUtilisateur);
    }

    [Fact]
    public async Task Soumettre_IgnoreLesChampsReservesAuxModerateurs()
    {
        var service = await ServiceAsync(null);
        var proposition = Fabrique.PropositionValide();
        proposition.Id = 999;
        proposition.Statut = PropositionActivite.Acceptee;
        proposition.IdActiviteCreee = 5;
        proposition.IdUtilisateur = 1;
        proposition.DateTraitement = DateTime.Now;

        await service.SoumettreAsync(proposition);

        await using var db = _bd.CreateDbContext();
        var enBase = await db.PropositionsActivite.SingleAsync();
        Assert.NotEqual(999, enBase.Id);
        Assert.Equal(PropositionActivite.EnAttente, enBase.Statut);
        Assert.Null(enBase.IdActiviteCreee);
        Assert.Null(enBase.IdUtilisateur);
        Assert.Null(enBase.DateTraitement);
    }

    [Fact]
    public async Task Soumettre_RetireLesEspaces()
    {
        var service = await ServiceAsync(null);
        var proposition = Fabrique.PropositionValide();
        proposition.Titre = "  Yoga  ";
        proposition.PrenomProposeur = " Julie ";
        proposition.CourrielProposeur = " julie@exemple.ca ";
        proposition.TelephoneProposeur = " 819-555-4321 ";

        await service.SoumettreAsync(proposition);

        await using var db = _bd.CreateDbContext();
        var enBase = await db.PropositionsActivite.SingleAsync();
        Assert.Equal("Yoga", enBase.Titre);
        Assert.Equal("Julie", enBase.PrenomProposeur);
        Assert.Equal("julie@exemple.ca", enBase.CourrielProposeur);
        Assert.Equal("819-555-4321", enBase.TelephoneProposeur);
    }

    [Fact]
    public async Task Soumettre_RefuseUneImageSansHttps()
    {
        var service = await ServiceAsync(null);
        var proposition = Fabrique.PropositionValide();
        proposition.ImageRef = "http://exemple.ca/image.png";

        await Assert.ThrowsAsync<ArgumentException>(() => service.SoumettreAsync(proposition));

        await using var db = _bd.CreateDbContext();
        Assert.Empty(db.PropositionsActivite);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Soumettre_TelephoneVide_DevientNull(string telephone)
    {
        var service = await ServiceAsync(null);
        var proposition = Fabrique.PropositionValide();
        proposition.TelephoneProposeur = telephone;

        await service.SoumettreAsync(proposition);

        await using var db = _bd.CreateDbContext();
        Assert.Null((await db.PropositionsActivite.SingleAsync()).TelephoneProposeur);
    }

    // ---------- Droits ----------

    [Theory]
    [InlineData(null)]
    [InlineData("citoyen")]
    [InlineData("gestionnaire")]
    public async Task SousModerateur_AucunAcces(string? role)
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync(role);

        Assert.Empty(await service.ListerEnAttenteAsync());
        Assert.Null(await service.ObtenirAsync(proposition.Id));
        Assert.False(await service.ModifierAsync(proposition));
        Assert.Null(await service.AccepterAsync(proposition.Id));
        Assert.False(await service.RefuserAsync(proposition.Id, "Hors du territoire de la ville."));

        await using var db = _bd.CreateDbContext();
        Assert.Equal(PropositionActivite.EnAttente, (await db.PropositionsActivite.SingleAsync()).Statut);
        Assert.Empty(db.Activites);
    }

    [Theory]
    [InlineData("moderateur")]
    [InlineData("admin")]
    public async Task ModerateurEtPlus_Acces(string role)
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync(role);

        Assert.Single(await service.ListerEnAttenteAsync());
        Assert.NotNull(await service.ObtenirAsync(proposition.Id));
    }

    // ---------- Liste ----------

    [Fact]
    public async Task ListerEnAttente_PlusAnciennesDAbord_SansLesTraitees()
    {
        await Fabrique.AjouterPropositionAsync(_bd, "Recente", dateSoumission: DateTime.Now.AddHours(-1));
        await Fabrique.AjouterPropositionAsync(_bd, "Ancienne", dateSoumission: DateTime.Now.AddDays(-3));
        await Fabrique.AjouterPropositionAsync(_bd, "Refusee", PropositionActivite.Refusee);
        await Fabrique.AjouterPropositionAsync(_bd, "Acceptee", PropositionActivite.Acceptee);
        var service = await ServiceAsync("moderateur");

        var liste = await service.ListerEnAttenteAsync();

        Assert.Equal(["Ancienne", "Recente"], liste.Select(p => p.Titre));
    }

    // ---------- Modification ----------

    [Fact]
    public async Task Modifier_CorrigeLesChampsDeLActivite_SansToucherAuProposeur()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");
        var corrigee = await service.ObtenirAsync(proposition.Id);
        corrigee!.Titre = " Grande corvee ";
        corrigee.CapaciteMax = 50;
        corrigee.NomProposeur = "Pirate";
        corrigee.CourrielProposeur = "pirate@exemple.ca";
        corrigee.Statut = PropositionActivite.Acceptee;

        Assert.True(await service.ModifierAsync(corrigee));

        await using var db = _bd.CreateDbContext();
        var enBase = await db.PropositionsActivite.SingleAsync();
        Assert.Equal("Grande corvee", enBase.Titre);
        Assert.Equal(50, enBase.CapaciteMax);
        Assert.Equal("Gagnon", enBase.NomProposeur);
        Assert.Equal("julie@exemple.ca", enBase.CourrielProposeur);
        Assert.Equal(PropositionActivite.EnAttente, enBase.Statut);
    }

    [Fact]
    public async Task Modifier_ArchiveLesChangements()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");
        proposition.Lieu = "Salle municipale";

        await service.ModifierAsync(proposition);

        await using var db = _bd.CreateDbContext();
        var archive = await db.Archives.SingleAsync();
        Assert.Equal(ServiceArchive.Modification, archive.Action);
        Assert.Equal("Proposition", archive.TypeEntite);
        Assert.Contains("Salle municipale", archive.Details);
    }

    [Fact]
    public async Task Modifier_SansChangement_PasDArchive()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");

        Assert.True(await service.ModifierAsync(proposition));

        await using var db = _bd.CreateDbContext();
        Assert.Empty(db.Archives);
    }

    [Fact]
    public async Task Modifier_PropositionDejaTraitee_Refuse()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd, statut: PropositionActivite.Refusee);
        var service = await ServiceAsync("moderateur");
        proposition.Titre = "Autre";

        Assert.False(await service.ModifierAsync(proposition));
    }

    // ---------- Acceptation ----------

    [Fact]
    public async Task Accepter_CreeLActiviteEtMarqueLaProposition()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");

        var idActivite = await service.AccepterAsync(proposition.Id);

        Assert.NotNull(idActivite);
        await using var db = _bd.CreateDbContext();
        var activite = await db.Activites.SingleAsync();
        Assert.Equal(idActivite, activite.Id);
        Assert.Equal(proposition.Titre, activite.Titre);
        Assert.Equal(proposition.Description, activite.Description);
        Assert.Equal(proposition.Lieu, activite.Lieu);
        Assert.Equal(proposition.CapaciteMax, activite.CapaciteMax);

        var traitee = await db.PropositionsActivite.SingleAsync();
        Assert.Equal(PropositionActivite.Acceptee, traitee.Statut);
        Assert.Equal(idActivite, traitee.IdActiviteCreee);
        Assert.NotNull(traitee.DateTraitement);
    }

    [Fact]
    public async Task Accepter_SansImage_ImageParDefaut()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("admin");

        await service.AccepterAsync(proposition.Id);

        await using var db = _bd.CreateDbContext();
        Assert.Equal($"https://picsum.photos/seed/proposition-{proposition.Id}/800/600", (await db.Activites.SingleAsync()).ImageRef);
    }

    [Fact]
    public async Task Accepter_AvecCorrectionsEtTraductionAnglaise()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");
        var corrigee = Fabrique.PropositionValide("Titre corrige");
        corrigee.ImageRef = "https://exemple.ca/a.png";

        var idActivite = await service.AccepterAsync(proposition.Id, corrigee, " Clean-up ", " Picking up litter ");

        await using var db = _bd.CreateDbContext();
        var activite = await db.Activites.SingleAsync();
        Assert.Equal("Titre corrige", activite.Titre);
        Assert.Equal("https://exemple.ca/a.png", activite.ImageRef);

        var traduction = await db.ActiviteTraductions.SingleAsync();
        Assert.Equal(idActivite, traduction.IdActivite);
        Assert.Equal("en-CA", traduction.Culture);
        Assert.Equal("Clean-up", traduction.Titre);
        Assert.Equal("Picking up litter", traduction.Description);
    }

    [Fact]
    public async Task Accepter_SansTraduction_AucuneLigneDeTraduction()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");

        await service.AccepterAsync(proposition.Id, null, "  ", "");

        await using var db = _bd.CreateDbContext();
        Assert.Empty(db.ActiviteTraductions);
    }

    [Fact]
    public async Task Accepter_DeuxFois_UneSeuleActivite()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");

        Assert.NotNull(await service.AccepterAsync(proposition.Id));
        Assert.Null(await service.AccepterAsync(proposition.Id));

        await using var db = _bd.CreateDbContext();
        Assert.Single(db.Activites);
    }

    [Fact]
    public async Task Accepter_PropositionRefusee_Impossible()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd, statut: PropositionActivite.Refusee);
        var service = await ServiceAsync("moderateur");

        Assert.Null(await service.AccepterAsync(proposition.Id));
        await using var db = _bd.CreateDbContext();
        Assert.Empty(db.Activites);
    }

    [Fact]
    public async Task Accepter_ArchiveLaCreationAvecLeModerateur()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var moderateur = await Fabrique.AjouterUtilisateurAsync(_bd, role: "moderateur", identifiant: "modo");
        var etat = await Fabrique.EtatAsync(_bd, moderateur);
        var service = Creer(etat);

        var idActivite = await service.AccepterAsync(proposition.Id);

        await using var db = _bd.CreateDbContext();
        var archive = await db.Archives.SingleAsync();
        Assert.Equal(ServiceArchive.Creation, archive.Action);
        Assert.Equal("Activité", archive.TypeEntite);
        Assert.Equal(idActivite, archive.IdEntite);
        Assert.Equal("modo", archive.Identifiant);
        Assert.Contains("julie@exemple.ca", archive.Details);
    }

    // ---------- Refus ----------

    [Fact]
    public async Task Refuser_GardeLaPropositionPourLHistorique()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");

        Assert.True(await service.RefuserAsync(proposition.Id, "Hors du territoire de la ville."));

        await using var db = _bd.CreateDbContext();
        var enBase = await db.PropositionsActivite.SingleAsync();
        Assert.Equal(PropositionActivite.Refusee, enBase.Statut);
        Assert.NotNull(enBase.DateTraitement);
        Assert.Empty(db.Activites);
        Assert.Contains(PropositionActivite.Refusee, (await db.Archives.SingleAsync()).Details);
    }

    [Fact]
    public async Task Refuser_DejaAcceptee_Impossible()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");
        await service.AccepterAsync(proposition.Id);

        Assert.False(await service.RefuserAsync(proposition.Id, "Hors du territoire de la ville."));
        Assert.False(await service.RefuserAsync(9999, "Hors du territoire de la ville."));
    }

    [Fact]
    public async Task Refuser_EnvoieLaRaisonAuProposeurParCourriel()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd, titre: "Tournoi de pétanque");
        var service = await ServiceAsync("moderateur");

        Assert.True(await service.RefuserAsync(proposition.Id, "  Le parc est ferme pour travaux.  "));

        var courriel = Assert.Single(await _boite.AttendreAsync(1));
        Assert.Equal("julie@exemple.ca", courriel.Destinataire);
        Assert.Equal("Votre proposition d'activité : Tournoi de pétanque", courriel.Sujet);
        Assert.Contains("Bonjour Julie", courriel.Corps);
        Assert.Contains(">Le parc est ferme pour travaux.</p>", courriel.Corps);
        Assert.Contains("https://site.test/ProposerActivite", courriel.Corps);
    }

    [Fact]
    public async Task Refuser_ConserveLaRaisonDansLArchive()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");

        await service.RefuserAsync(proposition.Id, "Doublon d'une activité existante.");

        await using var db = _bd.CreateDbContext();
        Assert.Contains("Doublon d", (await db.Archives.SingleAsync()).Details);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Refuser_SansRaison_RefuseEtNeChangeRien(string raison)
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");

        await Assert.ThrowsAsync<ArgumentException>(() => service.RefuserAsync(proposition.Id, raison));

        await using var db = _bd.CreateDbContext();
        Assert.Equal(PropositionActivite.EnAttente, (await db.PropositionsActivite.SingleAsync()).Statut);
        Assert.Empty(_boite.Lire());
    }

    [Fact]
    public async Task Refuser_RaisonTropLongue_Refusee()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd);
        var service = await ServiceAsync("moderateur");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RefuserAsync(proposition.Id, new string('x', ServicePropositions.LongueurMaxRaisonRefus + 1)));
    }

    [Fact]
    public async Task Refuser_DejaTraitee_AucunCourriel()
    {
        var proposition = await Fabrique.AjouterPropositionAsync(_bd, statut: PropositionActivite.Acceptee);
        var service = await ServiceAsync("moderateur");

        Assert.False(await service.RefuserAsync(proposition.Id, "Raison"));

        await Task.Delay(200);
        Assert.Empty(_boite.Lire());
    }
}
