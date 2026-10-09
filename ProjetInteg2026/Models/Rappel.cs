namespace ProjetInteg2026.Models;

/// <summary>
/// Registre des rappels envoyes avant une activite. Une ligne par
/// (inscription, type de rappel) : sert a la fois de verrou contre les
/// doublons et d'historique des livraisons.
/// </summary>
public class Rappel
{
    public const string EnCours = "EnCours";
    public const string Envoye = "Envoye";
    public const string Echec = "Echec";

    public int Id { get; set; }

    public int IdInscription { get; set; }

    public int IdActivite { get; set; }

    public string Courriel { get; set; } = "";

    /// <summary>« J-7 », « J-1 », ... selon le delai configure.</summary>
    public string TypeRappel { get; set; } = "";

    public string Statut { get; set; } = EnCours;

    public int Tentatives { get; set; }

    /// <summary>Jeton a usage unique du lien « Annuler mon inscription ».</summary>
    public string JetonAnnulation { get; set; } = "";

    public DateTime DateCreation { get; set; }

    public DateTime DateDerniereTentative { get; set; }

    public DateTime? DateEnvoi { get; set; }

    public string? Erreur { get; set; }
}
