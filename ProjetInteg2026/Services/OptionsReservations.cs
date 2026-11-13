namespace ProjetInteg2026.Services;

/// <summary>Section « Reservations » de appsettings.json.</summary>
public class OptionsReservations
{
    /// <summary>Temps accorde pour remplir le formulaire une fois « S'inscrire » clique.</summary>
    public int MinutesReservation { get; set; } = 60;

    /// <summary>Frequence a laquelle les reservations expirees liberent leur place pour la liste d'attente.</summary>
    public int IntervalleSecondes { get; set; } = 30;
}
