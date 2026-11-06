namespace ProjetInteg2026.Models;

/// <summary>
/// Place gardee pendant qu'un citoyen remplit le formulaire d'inscription.
/// Compte comme une place prise jusqu'a son expiration.
/// </summary>
public class ReservationPlace
{
    public int Id { get; set; }

    public int IdActivite { get; set; }

    /// <summary>Identifie la reservation du formulaire ouvert (un par onglet).</summary>
    public string Jeton { get; set; } = "";

    public DateTime DateCreation { get; set; }

    /// <summary>En UTC.</summary>
    public DateTime DateExpiration { get; set; }
}
