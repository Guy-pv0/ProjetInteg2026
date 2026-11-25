using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using ProjetInteg2026.Models;
using ProjetInteg2026.Services;

namespace ProjetInteg2026.Tests.Infrastructure;

/// <summary>Donnees et services prets a l'emploi pour les tests.</summary>
public static class Fabrique
{
    public const string MotDePasse = "Secret123!";

    private static readonly PasswordHasher<Utilisateur> Hacheur = new();

    public static IOptions<OptionsCourriel> OptionsCourriel(Action<OptionsCourriel>? configurer = null)
    {
        // Hote vide : aucun envoi SMTP, les courriels vont sur disque.
        var options = new OptionsCourriel { Hote = "", DossierDeveloppement = BoiteCourriels.Dossier };
        configurer?.Invoke(options);
        return Options.Create(options);
    }

    public static async Task<EtatConnexion> EtatAsync(
        IDbContextFactory<AppDbContext> factory, Utilisateur? connecte = null, FauxJSRuntime? js = null,
        IDataProtectionProvider? protection = null)
    {
        var stockage = new ProtectedSessionStorage(js ?? new FauxJSRuntime(), protection ?? new EphemeralDataProtectionProvider());
        var etat = new EtatConnexion(stockage, factory);

        if (connecte is not null)
            await etat.ConnecterAsync(connecte);

        return etat;
    }

    public static async Task<Utilisateur> AjouterUtilisateurAsync(
        IDbContextFactory<AppDbContext> factory,
        string role = "citoyen",
        string? identifiant = null,
        string? courriel = null,
        bool estValide = true,
        string motDePasse = MotDePasse)
    {
        identifiant ??= $"{role}-{Guid.NewGuid():N}"[..20];

        var user = new Utilisateur
        {
            Identifiant = identifiant,
            Courriel = courriel ?? $"{identifiant}@exemple.ca",
            Role = role,
            EstValide = estValide,
            Telephone = role == "citoyen" ? "819-555-1234" : null
        };
        user.MotDePasse = Hacheur.HashPassword(user, motDePasse);

        await using var db = await factory.CreateDbContextAsync();
        db.Utilisateurs.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<Activite> AjouterActiviteAsync(
        IDbContextFactory<AppDbContext> factory,
        string titre = "Atelier de poterie",
        DateTime? dateHeur = null,
        int capacite = 10,
        string lieu = "Parc Pie-XII",
        string description = "Initiation au tour.",
        params Categorie[] categories)
    {
        await using var db = await factory.CreateDbContextAsync();

        var activite = new Activite
        {
            Titre = titre,
            Description = description,
            DateHeur = dateHeur ?? DateTime.Now.AddDays(10),
            Lieu = lieu,
            CapaciteMax = capacite,
            ImageRef = "https://picsum.photos/seed/test/800/600"
        };

        foreach (var categorie in categories)
        {
            db.Attach(categorie);
            activite.Categories.Add(categorie);
        }

        db.Activites.Add(activite);
        await db.SaveChangesAsync();
        return activite;
    }

    public static async Task<Categorie> AjouterCategorieAsync(IDbContextFactory<AppDbContext> factory, string nom)
    {
        await using var db = await factory.CreateDbContextAsync();
        var categorie = new Categorie { Nom = nom };
        db.Categories.Add(categorie);
        await db.SaveChangesAsync();
        return categorie;
    }

    public static async Task<Citoyen> AjouterCitoyenAsync(
        IDbContextFactory<AppDbContext> factory,
        string prenom = "Marie",
        string nom = "Tremblay",
        string? courriel = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var citoyen = new Citoyen
        {
            Prenom = prenom,
            Nom = nom,
            Email = courriel ?? $"{prenom}.{Guid.NewGuid():N}@exemple.ca".ToLowerInvariant(),
            Telephone = "819-555-0000"
        };
        db.Citoyens.Add(citoyen);
        await db.SaveChangesAsync();
        return citoyen;
    }

    public static async Task<Inscription> InscrireAsync(
        IDbContextFactory<AppDbContext> factory,
        Activite activite,
        Citoyen citoyen,
        string statut = Inscription.Confirmee,
        DateTime? dateInscriptionUtc = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var inscription = new Inscription
        {
            IdActivite = activite.Id,
            IdCitoyen = citoyen.Id,
            Statut = statut,
            DateInscription = dateInscriptionUtc ?? DateTime.UtcNow.AddDays(-30)
        };
        db.Inscriptions.Add(inscription);
        await db.SaveChangesAsync();
        return inscription;
    }

    public static PropositionActivite PropositionValide(string titre = "Corvee de nettoyage") => new()
    {
        Titre = titre,
        Description = "On ramasse les dechets au bord de la riviere.",
        DateHeur = DateTime.Now.AddDays(15),
        Lieu = "Berges du Saint-Maurice",
        CapaciteMax = 25,
        PrenomProposeur = "Julie",
        NomProposeur = "Gagnon",
        CourrielProposeur = "julie@exemple.ca",
        TelephoneProposeur = "819-555-4321"
    };

    public static async Task<PropositionActivite> AjouterPropositionAsync(
        IDbContextFactory<AppDbContext> factory,
        string titre = "Corvee de nettoyage",
        string statut = PropositionActivite.EnAttente,
        DateTime? dateSoumission = null)
    {
        var proposition = PropositionValide(titre);
        proposition.Statut = statut;
        proposition.DateSoumission = dateSoumission ?? DateTime.Now;

        await using var db = await factory.CreateDbContextAsync();
        db.PropositionsActivite.Add(proposition);
        await db.SaveChangesAsync();
        return proposition;
    }

    /// <summary>Conteneur minimal pour les taches de fond qui se creent une portee.</summary>
    public static ServiceProvider ConteneurCourriel(string racine, Action<OptionsCourriel>? configurer = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IWebHostEnvironment>(new FauxEnvironnement(racine));
        services.AddSingleton(OptionsCourriel(configurer));
        services.AddScoped<ServiceCourriel>();
        return services.BuildServiceProvider();
    }
}

public static class FabriqueNotifications
{
    /// <summary>ServiceNotifications dont les courriels sont ecrits dans le conteneur donne.</summary>
    public static ServiceNotifications Creer(
        IDbContextFactory<AppDbContext> factory, IServiceProvider conteneur, JetonsInscription jetons) =>
        new(factory,
            conteneur.GetRequiredService<IServiceScopeFactory>(),
            jetons,
            new NavigationManagerTest(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ServiceNotifications>.Instance);
}

public sealed class FauxEnvironnement : IWebHostEnvironment
{
    public FauxEnvironnement(string racine, string nom = "Testing")
    {
        ContentRootPath = racine;
        WebRootPath = racine;
        EnvironmentName = nom;
    }

    public string ApplicationName { get; set; } = "ProjetInteg2026";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string ContentRootPath { get; set; }
    public string EnvironmentName { get; set; }
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; }
}

/// <summary>NavigationManager hors d'un circuit Blazor, pour ServiceNotifications.</summary>
public sealed class NavigationManagerTest : NavigationManager
{
    public const string Base = "https://site.test/";

    public NavigationManagerTest() => Initialize(Base, Base);

    protected override void NavigateToCore(string uri, bool forceLoad) => Uri = ToAbsoluteUri(uri).ToString();
}
