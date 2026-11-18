namespace ProjetInteg2026.Services;

/// <summary>Section « Reservations » de appsettings.json.</summary>
public class OptionsReservations
{
    /// <summary>Temps accorde pour remplir le formulaire une fois « S'inscrire » clique.</summary>
    public int MinutesReservation { get; set; } = 60;

    /// <summary>
    /// Temps accorde pour cliquer sur le lien du courriel de confirmation
    /// (inscription sans etre connecte, ou place obtenue depuis la liste
    /// d'attente sans compte valide). Passe ce delai, la place va a la
    /// personne suivante.
    /// </summary>
    public int MinutesConfirmation { get; set; } = 60;

    /// <summary>Frequence a laquelle les reservations expirees liberent leur place pour la liste d'attente.</summary>
    public int IntervalleSecondes { get; set; } = 30;
}
