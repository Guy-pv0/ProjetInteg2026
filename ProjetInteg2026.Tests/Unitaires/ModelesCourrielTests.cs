using ProjetInteg2026.Services;

namespace ProjetInteg2026.Tests.Unitaires;

public class ModelesCourrielTests
{
    private const string Injection = "<script>alert('x')</script>";
    private const string Lien = "https://site.test/AnnulerInscription?jeton=abc&x=1";
    private const string LienOui = "https://site.test/GarderInscription?jeton=abc&x=1";

    [Theory]
    [InlineData(0, "aujourd'hui")]
    [InlineData(-2, "aujourd'hui")]
    [InlineData(1, "demain")]
    [InlineData(3, "dans 3 jours")]
    public void Quand_DonneLeDelaiEnMots(int jours, string attendu)
    {
        var maintenant = new DateTime(2026, 11, 4, 23, 30, 0);

        Assert.Equal(attendu, ModelesCourriel.Quand(maintenant.Date.AddDays(jours).AddHours(9), maintenant));
    }

    [Fact]
    public void Quand_CompteLesJoursCalendaires_PasLesHeures()
    {
        // 30 minutes avant minuit, une activite a 0h30 est bien « demain ».
        var maintenant = new DateTime(2026, 11, 4, 23, 30, 0);

        Assert.Equal("demain", ModelesCourriel.Quand(new DateTime(2026, 11, 5, 0, 30, 0), maintenant));
    }

    [Fact]
    public void DateHeure_FormatFrancaisComplet()
    {
        Assert.Equal("jeudi 5 novembre 2026 à 14h00", ModelesCourriel.DateHeure(new DateTime(2026, 11, 5, 14, 0, 0)));
    }

    [Fact]
    public void DateHeure_SansDate_AConfirmer()
    {
        Assert.Equal("À confirmer", ModelesCourriel.DateHeure(null));
    }

    [Fact]
    public void Sujets_ContiennentLeTitre()
    {
        Assert.Equal("Rappel : Yoga demain", ModelesCourriel.SujetRappel("Yoga", "demain"));
        Assert.Equal("Inscription confirmée : Yoga", ModelesCourriel.SujetConfirmationInscription("Yoga"));
        Assert.Equal("Changement à l'activité : Yoga", ModelesCourriel.SujetModification("Yoga"));
    }

    [Fact]
    public void Validation_ContientLienNomEtDuree()
    {
        var html = ModelesCourriel.Validation("bob", "https://site.test/ConfirmationCourriel?jeton=A1&b=2", 24);

        Assert.Contains("Bonjour bob,", html);
        Assert.Contains("href=\"https://site.test/ConfirmationCourriel?jeton=A1&amp;b=2\"", html);
        Assert.Contains("expire dans 24 heures", html);
    }

    [Fact]
    public void Reinitialisation_ContientLienEtMinutes()
    {
        var html = ModelesCourriel.Reinitialisation("bob", "https://site.test/r?jeton=Z", 60);

        Assert.Contains("href=\"https://site.test/r?jeton=Z\"", html);
        Assert.Contains("expire dans 60 minutes", html);
    }

    [Fact]
    public void Rappel_AfficheLesDetailsDeLActivite()
    {
        var html = ModelesCourriel.Rappel("Marie", "Yoga", new DateTime(2026, 11, 5, 9, 15, 0),
            "Parc Pie-XII", "Apportez un tapis", "demain", Lien);

        Assert.Contains("jeudi 5 novembre 2026", html);
        Assert.Contains("09h15", html);
        Assert.Contains("Parc Pie-XII", html);
        Assert.Contains("Apportez un tapis", html);
        Assert.Contains("a lieu demain", html);
        Assert.Contains("Annuler mon inscription", html);
    }

    [Fact]
    public void Rappel_SansLieu_AConfirmer()
    {
        var html = ModelesCourriel.Rappel("Marie", "Yoga", DateTime.Now, "  ", null, "demain", Lien);

        // HtmlEncode ecrit « À » sous la forme &#192; : on compare le texte affiche.
        Assert.Contains("À confirmer", System.Net.WebUtility.HtmlDecode(html));
    }

    [Fact]
    public void ConfirmationInscription_ContientLeLienDAnnulation()
    {
        var html = ModelesCourriel.ConfirmationInscription("Marie", "Yoga", null, null, Lien);

        Assert.Contains("est confirmée", html);
        Assert.Contains("href=\"https://site.test/AnnulerInscription?jeton=abc&amp;x=1\"", html);
    }

    [Fact]
    public void Modification_ListeAvantApres()
    {
        var html = ModelesCourriel.Modification("Marie", "Yoga", DateTime.Now, "Salle B", "desc",
            [("Lieu", "Salle A", "Salle B")], descriptionModifiee: false, Lien, LienOui);

        Assert.Contains("line-through;\">Salle A</span>", html);
        Assert.Contains("<strong>Salle B</strong>", html);
        Assert.DoesNotContain("La description a été mise à jour", html);
    }

    [Fact]
    public void Modification_DescriptionSeulement_PasDeTableauDeChangements()
    {
        var html = ModelesCourriel.Modification("Marie", "Yoga", DateTime.Now, "Salle B", "Nouvelle description",
            [], descriptionModifiee: true, Lien, LienOui);

        Assert.Contains("La description a été mise à jour", html);
        Assert.Contains("Nouvelle description", html);
        Assert.DoesNotContain("line-through", html);
    }

    [Fact]
    public void Modification_DemandeOuiOuNon()
    {
        var html = ModelesCourriel.Modification("Marie", "Yoga", DateTime.Now, "Salle B", "desc",
            [("Lieu", "Salle A", "Salle B")], descriptionModifiee: false, Lien, LienOui);

        Assert.Contains("Serez-vous toujours présent(e)", html);
        Assert.Contains("href=\"https://site.test/GarderInscription?jeton=abc&amp;x=1\"", html);
        Assert.Contains("Oui, je garde ma place", html);
        Assert.Contains("href=\"https://site.test/AnnulerInscription?jeton=abc&amp;x=1\"", html);
        Assert.Contains("Non, je me désinscris", html);
    }

    [Fact]
    public void RefusProposition_ContientLaRaison()
    {
        Assert.Equal("Votre proposition d'activité : Yoga", ModelesCourriel.SujetRefusProposition("Yoga"));

        var html = ModelesCourriel.RefusProposition("Julie", "Yoga", "Date deja prise", "https://site.test/ProposerActivite");

        Assert.Contains("Bonjour Julie", html);
        Assert.Contains("<strong>Yoga</strong>", html);
        Assert.Contains(">Date deja prise</p>", html);
        Assert.Contains("href=\"https://site.test/ProposerActivite\"", html);
    }

    [Fact]
    public void RetraitParticipant_AvecRaison()
    {
        Assert.Equal("Retrait de votre inscription : Yoga", ModelesCourriel.SujetRetraitParticipant("Yoga"));

        var html = ModelesCourriel.RetraitParticipant("Marie", "Yoga", DateTime.Now, "Salle B", " Comportement ", "https://site.test/Detail/3");

        Assert.Contains("a été retirée par notre équipe", html);
        Assert.Contains(">Comportement</p>", html);
        Assert.Contains("href=\"https://site.test/Detail/3\"", html);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void RetraitParticipant_SansRaison_PasDeSection(string? raison)
    {
        var html = ModelesCourriel.RetraitParticipant("Marie", "Yoga", DateTime.Now, "Salle B", raison, "https://site.test/Detail/3");

        Assert.DoesNotContain("Raison :", html);
    }

    // Tous les champs viennent de formulaires publics : aucun ne doit pouvoir
    // injecter de balises dans un courriel.
    public static TheoryData<string, string> CourrielsAvecInjection() => new()
    {
        { "Validation", ModelesCourriel.Validation(Injection, Lien, 24) },
        { "Reinitialisation", ModelesCourriel.Reinitialisation(Injection, Lien, 60) },
        { "Rappel", ModelesCourriel.Rappel(Injection, Injection, DateTime.Now, Injection, Injection, "demain", Lien) },
        { "Confirmation", ModelesCourriel.ConfirmationInscription(Injection, Injection, DateTime.Now, Injection, Lien) },
        {
            "Modification", ModelesCourriel.Modification(Injection, Injection, DateTime.Now, Injection, Injection,
                [(Injection, Injection, Injection)], true, Lien, LienOui)
        },
        { "RefusProposition", ModelesCourriel.RefusProposition(Injection, Injection, Injection, Lien) },
        { "RetraitParticipant", ModelesCourriel.RetraitParticipant(Injection, Injection, DateTime.Now, Injection, Injection, Lien) },
        { "Bannissement", ModelesCourriel.Bannissement(Injection, Injection) },
        { "Debannissement", ModelesCourriel.Debannissement(Injection, Lien) },
        { "SuppressionCompte", ModelesCourriel.SuppressionCompte(Injection, Injection) },
        { "LienMalveillant", ModelesCourriel.Validation("bob", "\"><script>alert(1)</script>", 24) },
    };

    [Theory]
    [MemberData(nameof(CourrielsAvecInjection))]
    public void ChampsDeFormulaire_SontEncodesEnHtml(string modele, string html)
    {
        Assert.False(html.Contains("<script>"), $"Balise injectee dans le courriel {modele}");
        Assert.Contains("&lt;script&gt;", html);
    }

    [Theory]
    [MemberData(nameof(CourrielsAvecInjection))]
    public void Courriels_SontDesDocumentsHtmlFrancaisComplets(string modele, string html)
    {
        _ = modele;
        Assert.StartsWith("<!DOCTYPE html>", html.TrimStart());
        Assert.Contains("<html lang=\"fr\">", html);
        Assert.Contains("<meta charset=\"utf-8\">", html);
        Assert.Contains("Activités Trois-Rivières", html);
        Assert.EndsWith("</html>", html.TrimEnd());
    }
}
