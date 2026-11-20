using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public class EtatConnexion : IDisposable
{
    // On ne garde que l'id dans le navigateur : jamais le mot de passe.
    private const string CleSession = "utilisateurConnecte";

    private readonly ProtectedSessionStorage _stockage;
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly AvisComptes? _avis;

    public EtatConnexion(ProtectedSessionStorage stockage, IDbContextFactory<AppDbContext> factory, AvisComptes? avis = null)
    {
        _stockage = stockage;
        _factory = factory;
        _avis = avis;

        if (_avis is not null)
            _avis.CompteRetire += SurCompteRetire;
    }

    public Utilisateur? Utilisateur { get; private set; }

    /// <summary>
    /// Vrai quand un admin vient de bannir ou supprimer le compte connecte :
    /// MainLayout recharge alors la page pour fermer la session.
    /// </summary>
    public bool CompteRetire { get; private set; }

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
                // Le compte doit encore exister, etre confirme et ne pas etre
                // banni : sinon il perd sa session.
                Utilisateur = await db.Utilisateurs
                    .FirstOrDefaultAsync(u => u.Id == resultat.Value && u.EstValide && !u.EstBanni);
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

    // Appele depuis le circuit de l'admin, pas celui-ci : on ne touche pas au
    // stockage du navigateur (JS de l'autre circuit). RestaurerAsync refusera
    // de toute facon ce compte au prochain chargement.
    private void SurCompteRetire(int idUtilisateur)
    {
        if (Utilisateur?.Id != idUtilisateur)
            return;

        Utilisateur = null;
        CompteRetire = true;
        OnChange?.Invoke();
    }

    public void Dispose()
    {
        if (_avis is not null)
            _avis.CompteRetire -= SurCompteRetire;
    }
}
