using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public class EtatConnexion
{
    public Utilisateur? Utilisateur { get; private set; }

    public bool isConnected => Utilisateur is not null;
    public bool isAdmin => Utilisateur?.Role == "admin";

    public event Action? OnChange;

    public void Connecter(Utilisateur user)
    {
        Utilisateur = user;
        OnChange?.Invoke();
    }

    public void Deconnecter()
    {
        Utilisateur = null;
        OnChange?.Invoke();
    }
}