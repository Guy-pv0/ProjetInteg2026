namespace ProjetInteg2026.Models;

/// <summary>Une action faite par un administrateur, gardee pour l'historique.</summary>
public class Archive
{
    public int Id { get; set; }
    public DateTime DateAction { get; set; }

    // Copies de l'utilisateur au moment de l'action : la ligne reste lisible
    // meme si le compte est supprime par la suite.
    public int? IdUtilisateur { get; set; }
    public string? Identifiant { get; set; }

    // "Création", "Modification" ou "Suppression".
    public string Action { get; set; } = "";

    // "Activité", "Inscription", ...
    public string TypeEntite { get; set; } = "";
    public int? IdEntite { get; set; }

    // JSON : l'objet complet pour une creation ou une suppression,
    // les valeurs avant/apres pour une modification.
    public string? Details { get; set; }
}
