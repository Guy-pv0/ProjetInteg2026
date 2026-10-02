namespace ProjetInteg2026.Services;

/// <summary>Section « Rappels » de appsettings.json.</summary>
public class OptionsRappels
{
    /// <summary>Faux = aucun rappel n'est envoye par ce poste.</summary>
    public bool Actif { get; set; } = true;

    /// <summary>Delais avant l'activite, en jours. Un rappel par delai.</summary>
    public int[] DelaisJours { get; set; } = [7, 1];

    /// <summary>Frequence de verification des activites a venir.</summary>
    public int IntervalleMinutes { get; set; } = 15;

    /// <summary>
    /// Fuseau des dates des activites (elles sont enregistrees en heure
    /// locale, sans fuseau). Identifiant IANA ou Windows.
    /// </summary>
    public string FuseauHoraire { get; set; } = "America/Toronto";

    /// <summary>Fenetre d'envoi : pas de courriel avant HeureDebut ni a partir de HeureFin.</summary>
    public int HeureDebut { get; set; } = 8;

    public int HeureFin { get; set; } = 21;

    /// <summary>Limite anti-harcelement : nombre maximal de rappels par adresse et par jour.</summary>
    public int MaxParJourParCourriel { get; set; } = 2;

    /// <summary>Nombre d'essais avant d'abandonner un rappel qui echoue.</summary>
    public int MaxTentatives { get; set; } = 3;

    /// <summary>Adresse publique du site, pour construire le lien d'annulation.</summary>
    public string UrlSite { get; set; } = "";
}
