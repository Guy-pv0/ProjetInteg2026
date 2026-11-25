namespace ProjetInteg2026.Services;

/// <summary>
/// Previent toutes les sessions ouvertes (un circuit Blazor par onglet)
/// qu'un compte vient d'etre banni ou supprime : la personne est deconnectee
/// tout de suite, sans attendre qu'elle recharge la page.
/// </summary>
public class AvisComptes
{
    public event Action<int>? CompteRetire;

    public void Retirer(int idUtilisateur)
    {
        if (CompteRetire is null)
            return;

        // Un circuit deja ferme ne doit pas faire echouer l'action de l'admin.
        foreach (var abonne in CompteRetire.GetInvocationList().Cast<Action<int>>())
        {
            try
            {
                abonne(idUtilisateur);
            }
            catch (Exception)
            {
            }
        }
    }
}
