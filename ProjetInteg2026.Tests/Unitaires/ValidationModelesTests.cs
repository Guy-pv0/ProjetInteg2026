using System.ComponentModel.DataAnnotations;
using System.Globalization;
using ProjetInteg2026.Models;
using ProjetInteg2026.Tests.Infrastructure;

namespace ProjetInteg2026.Tests.Unitaires;

public class ValidationModelesTests
{
    public ValidationModelesTests()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("fr-CA");
    }

    private static List<ValidationResult> Valider(object modele)
    {
        var resultats = new List<ValidationResult>();
        Validator.TryValidateObject(modele, new ValidationContext(modele), resultats, validateAllProperties: true);
        return resultats;
    }

    private static bool ErreurSur(object modele, string propriete) =>
        Valider(modele).Any(r => r.MemberNames.Contains(propriete));

    private static Citoyen CitoyenValide() => new()
    {
        Nom = "Tremblay",
        Prenom = "Marie",
        Email = "marie@exemple.ca",
        Telephone = "819-555-1234"
    };

    // ---------- Citoyen (formulaire d'inscription a une activite) ----------

    [Fact]
    public void Citoyen_Valide_AucuneErreur()
    {
        Assert.Empty(Valider(CitoyenValide()));
    }

    [Theory]
    [InlineData(nameof(Citoyen.Nom))]
    [InlineData(nameof(Citoyen.Prenom))]
    [InlineData(nameof(Citoyen.Email))]
    [InlineData(nameof(Citoyen.Telephone))]
    public void Citoyen_ChampObligatoire(string propriete)
    {
        var citoyen = CitoyenValide();
        typeof(Citoyen).GetProperty(propriete)!.SetValue(citoyen, null);

        Assert.True(ErreurSur(citoyen, propriete));
    }

    [Theory]
    [InlineData("8195551234")]
    [InlineData("819 555 1234")]
    [InlineData("(819) 555-1234")]
    [InlineData("819-555-123")]
    [InlineData("819-555-12345")]
    [InlineData("abc-def-ghij")]
    public void Citoyen_TelephoneMalFormate_Refuse(string telephone)
    {
        var citoyen = CitoyenValide();
        citoyen.Telephone = telephone;

        Assert.True(ErreurSur(citoyen, nameof(Citoyen.Telephone)));
    }

    [Theory]
    [InlineData("pas-un-courriel")]
    [InlineData("marie@")]
    [InlineData("@exemple.ca")]
    public void Citoyen_CourrielInvalide_Refuse(string courriel)
    {
        var citoyen = CitoyenValide();
        citoyen.Email = courriel;

        Assert.True(ErreurSur(citoyen, nameof(Citoyen.Email)));
    }

    [Fact]
    public void Citoyen_NomDe30Caracteres_Accepte_31Refuse()
    {
        var citoyen = CitoyenValide();
        citoyen.Nom = new string('a', 30);
        Assert.False(ErreurSur(citoyen, nameof(Citoyen.Nom)));

        citoyen.Nom = new string('a', 31);
        Assert.True(ErreurSur(citoyen, nameof(Citoyen.Nom)));
    }

    [Fact]
    public void Citoyen_MessagesEnFrancaisParDefaut()
    {
        var citoyen = CitoyenValide();
        citoyen.Telephone = "123";

        var message = Valider(citoyen).Single().ErrorMessage;

        Assert.False(string.IsNullOrWhiteSpace(message));
        Assert.NotEqual("CitizenTelephoneFormat", message);
    }

    [Fact]
    public void Citoyen_MessagesTraduitsEnAnglais()
    {
        var citoyen = CitoyenValide();
        citoyen.Telephone = "123";

        CultureInfo.CurrentUICulture = new CultureInfo("fr-CA");
        var francais = Valider(citoyen).Single().ErrorMessage;
        CultureInfo.CurrentUICulture = new CultureInfo("en-CA");
        var anglais = Valider(citoyen).Single().ErrorMessage;

        Assert.NotEqual(francais, anglais);
    }

    // ---------- PropositionActivite (formulaire public) ----------

    [Fact]
    public void Proposition_Valide_AucuneErreur()
    {
        Assert.Empty(Valider(Fabrique.PropositionValide()));
    }

    [Theory]
    [InlineData(nameof(PropositionActivite.Titre))]
    [InlineData(nameof(PropositionActivite.Description))]
    [InlineData(nameof(PropositionActivite.DateHeur))]
    [InlineData(nameof(PropositionActivite.Lieu))]
    [InlineData(nameof(PropositionActivite.CapaciteMax))]
    [InlineData(nameof(PropositionActivite.NomProposeur))]
    [InlineData(nameof(PropositionActivite.PrenomProposeur))]
    [InlineData(nameof(PropositionActivite.CourrielProposeur))]
    public void Proposition_ChampObligatoire(string propriete)
    {
        var proposition = Fabrique.PropositionValide();
        typeof(PropositionActivite).GetProperty(propriete)!.SetValue(proposition, null);

        Assert.True(ErreurSur(proposition, propriete));
    }

    [Fact]
    public void Proposition_TelephoneFacultatif()
    {
        var proposition = Fabrique.PropositionValide();
        proposition.TelephoneProposeur = null;

        Assert.Empty(Valider(proposition));
    }

    [Theory]
    [InlineData("8195554321")]
    [InlineData("819 555 4321")]
    public void Proposition_TelephoneMalFormate_Refuse(string telephone)
    {
        var proposition = Fabrique.PropositionValide();
        proposition.TelephoneProposeur = telephone;

        Assert.True(ErreurSur(proposition, nameof(PropositionActivite.TelephoneProposeur)));
    }

    [Fact]
    public void Proposition_ImageFacultative()
    {
        var proposition = Fabrique.PropositionValide();
        proposition.ImageRef = null;

        Assert.Empty(Valider(proposition));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Proposition_ImageVide_DevientNull(string valeur)
    {
        var proposition = Fabrique.PropositionValide();
        proposition.ImageRef = valeur;

        Assert.Null(proposition.ImageRef);
        Assert.Empty(Valider(proposition));
    }

    [Fact]
    public void Proposition_Image_EspacesRetires()
    {
        var proposition = Fabrique.PropositionValide();
        proposition.ImageRef = "  https://exemple.ca/image.png  ";

        Assert.Equal("https://exemple.ca/image.png", proposition.ImageRef);
    }

    [Theory]
    [InlineData("http://exemple.ca/image.png")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/uploads/activity-images/../../fichier.png")]
    public void Proposition_ImageNonSecurisee_Refusee(string valeur)
    {
        var proposition = Fabrique.PropositionValide();
        proposition.ImageRef = valeur;

        Assert.True(ErreurSur(proposition, nameof(PropositionActivite.ImageRef)));
    }

    [Fact]
    public void Proposition_ImageTeleversee_Valide()
    {
        var proposition = Fabrique.PropositionValide();
        proposition.ImageRef = "/uploads/activity-images/0123456789abcdef0123456789abcdef.webp";

        Assert.False(ErreurSur(proposition, nameof(PropositionActivite.ImageRef)));
    }

    [Theory]
    [InlineData("pas une url")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp//exemple.ca")]
    public void Proposition_ImageQuiNEstPasUneUrl_Refusee(string valeur)
    {
        var proposition = Fabrique.PropositionValide();
        proposition.ImageRef = valeur;

        Assert.True(ErreurSur(proposition, nameof(PropositionActivite.ImageRef)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-5, true)]
    [InlineData(1, false)]
    [InlineData(10000, false)]
    [InlineData(10001, true)]
    public void Proposition_CapaciteEntre1Et10000(int capacite, bool erreur)
    {
        var proposition = Fabrique.PropositionValide();
        proposition.CapaciteMax = capacite;

        Assert.Equal(erreur, ErreurSur(proposition, nameof(PropositionActivite.CapaciteMax)));
    }

    // Les longueurs doivent correspondre aux colonnes de la table activite
    // (AppDbContext) : sinon MySQL refuse l'acceptation de la proposition.
    [Theory]
    [InlineData(nameof(PropositionActivite.Titre), 520)]
    [InlineData(nameof(PropositionActivite.Description), 1028)]
    [InlineData(nameof(PropositionActivite.Lieu), 32)]
    [InlineData(nameof(PropositionActivite.NomProposeur), 64)]
    [InlineData(nameof(PropositionActivite.PrenomProposeur), 64)]
    public void Proposition_LongueurMaximale(string propriete, int max)
    {
        var proposition = Fabrique.PropositionValide();
        var info = typeof(PropositionActivite).GetProperty(propriete)!;

        info.SetValue(proposition, new string('a', max));
        Assert.False(ErreurSur(proposition, propriete));

        info.SetValue(proposition, new string('a', max + 1));
        Assert.True(ErreurSur(proposition, propriete));
    }

    // ---------- Activite (formulaires du personnel) ----------

    [Theory]
    [InlineData(nameof(Activite.Titre))]
    [InlineData(nameof(Activite.Description))]
    [InlineData(nameof(Activite.DateHeur))]
    [InlineData(nameof(Activite.Lieu))]
    [InlineData(nameof(Activite.CapaciteMax))]
    [InlineData(nameof(Activite.ImageRef))]
    public void Activite_ChampObligatoire(string propriete)
    {
        var activite = ActiviteValide();
        typeof(Activite).GetProperty(propriete)!.SetValue(activite, null);

        Assert.True(ErreurSur(activite, propriete));
    }

    // La colonne lieu fait 32 caracteres : le formulaire doit refuser plus long
    // au lieu de laisser MySQL lever une erreur a l'enregistrement.
    [Fact]
    [Trait("Categorie", "DefautConnu")]
    public void Activite_LieuTropLong_Refuse()
    {
        var activite = ActiviteValide();
        activite.Lieu = new string('a', 33);

        Assert.True(ErreurSur(activite, nameof(Activite.Lieu)));
    }

    // Une capacite nulle ou negative rend l'activite impossible a joindre.
    [Theory]
    [Trait("Categorie", "DefautConnu")]
    [InlineData(0)]
    [InlineData(-1)]
    public void Activite_CapaciteNonPositive_Refusee(int capacite)
    {
        var activite = ActiviteValide();
        activite.CapaciteMax = capacite;

        Assert.True(ErreurSur(activite, nameof(Activite.CapaciteMax)));
    }

    private static Activite ActiviteValide() => new()
    {
        Titre = "Yoga",
        Description = "Au parc",
        DateHeur = DateTime.Now.AddDays(3),
        Lieu = "Parc Pie-XII",
        CapaciteMax = 10,
        ImageRef = "https://exemple.ca/image.png"
    };
}
