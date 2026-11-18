namespace ProjetInteg2026.Models;

/// <summary>
/// Demande en liste d'attente pour une activite complete. Premier arrive,
/// premier servi : l'ordre est DateDemande puis Id.
/// </summary>
public class ListeAttente
{
    public int Id { get; set; }

    public int IdActivite { get; set; }

    public int IdCitoyen { get; set; }

    /// <summary>Moment de la soumission du formulaire, en UTC.</summary>
    public DateTime DateDemande { get; set; }

    public virtual Activite IdActiviteNavigation { get; set; } = null!;

    public virtual Citoyen IdCitoyenNavigation { get; set; } = null!;
}
