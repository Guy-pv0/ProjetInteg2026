using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public class EtatConnexion
{
    // On ne garde que l'id dans le navigateur : jamais le mot de passe.
    private const string CleSession = "utilisateurConnecte";

    private readonly ProtectedSessionStorage _stockage;
    private readonly IDbContextFactory<AppDbContext> _factory;

    public EtatConnexion(ProtectedSessionStorage stockage, IDbContextFactory<AppDbContext> factory)
    {
        _stockage = stockage;
        _factory = factory;
    }

    public Utilisateur? Utilisateur { get; private set; }

    // Tant que c'est faux, on ne sait pas encore si quelqu'un est connecte.
    public bool EstRestaure { get; private set; }

    public bool isConnected => Utilisateur is not null;

    // Trois niveaux de droit hierarchiques : chaque niveau garde les droits
    // des niveaux en dessous (admin > moderateur > gestionnaire).
    //  - gestionnaire : activites (creer, modifier, supprimer, participants)
    //  - moderateur   : + propositions, champs supplementaires, categories
    //  - admin        : + creation des comptes du personnel
    public bool isAdmin => Utilisateur?.Role == "admin";
    public bool isModerateur => isAdmin || Utilisateur?.Role == "moderateur";
    public bool isMod => isModerateur;
    public bool isGestionnaire => isModerateur || Utilisateur?.Role == "gestionnaire";

    // Ou envoyer l'utilisateur apres la connexion, ou quand il ouvre une page
    // au-dessus de son niveau : le personnel sur sa page de gestion, les
    // citoyens sur l'accueil.
    public bool isPersonnel => isGestionnaire;

    public string PageDeDemarrage => isPersonnel ? $"/Admin/{Utilisateur!.Id}" : "/";

    public event Action? OnChange;

    // Relit la session du navigateur au demarrage d'un nouveau circuit :
    // rechargement de page, url tapee a la main, retour sur l'onglet.
    public async Task RestaurerAsync()
    {
        if (EstRestaure) return;

        try
        {
            var resultat = await _stockage.GetAsync<int>(CleSession);

            if (resultat.Success && resultat.Value > 0)
            {
                using var db = await _factory.CreateDbContextAsync();
                // Le compte doit encore exister ET etre confirme : un compte
                // supprime ou invalide entre-temps perd sa session.
                Utilisateur = await db.Utilisateurs
                    .FirstOrDefaultAsync(u => u.Id == resultat.Value && u.EstValide);
            }
        }
        catch (Exception)
        {
            // Stockage illisible (cle de protection changee, JS indisponible) :
            // on repart simplement deconnecte.
            Utilisateur = null;
        }

        EstRestaure = true;
        OnChange?.Invoke();
    }

    public async Task ConnecterAsync(Utilisateur user)
    {
        Utilisateur = user;
        EstRestaure = true;
        await _stockage.SetAsync(CleSession, user.Id);
        OnChange?.Invoke();
    }

    public async Task DeconnecterAsync()
    {
        Utilisateur = null;
        await _stockage.DeleteAsync(CleSession);
        OnChange?.Invoke();
    }
}
