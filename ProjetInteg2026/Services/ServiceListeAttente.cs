using Microsoft.Extensions.Options;

namespace ProjetInteg2026.Services;

/// <summary>
/// Tache de fond : libere les reservations expirees (formulaire abandonne,
/// onglet ferme) et donne les places libres a la liste d'attente.
/// </summary>
public class ServiceListeAttente : BackgroundService
{
    private readonly ServiceReservations _reservations;
    private readonly OptionsReservations _options;
    private readonly ILogger<ServiceListeAttente> _journal;

    public ServiceListeAttente(
        ServiceReservations reservations,
        IOptions<OptionsReservations> options,
        ILogger<ServiceListeAttente> journal)
    {
        _reservations = reservations;
        _options = options.Value;
        _journal = journal;
    }

    protected override async Task ExecuteAsync(CancellationToken arret)
    {
        using var minuterie = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, _options.IntervalleSecondes)));

        do
        {
            try
            {
                await _reservations.TraiterAsync(arret);
            }
            catch (Exception ex) when (!arret.IsCancellationRequested)
            {
                // Base injoignable, tables absentes... on reessaie au prochain passage.
                _journal.LogError(ex, "Traitement de la liste d'attente impossible");
            }
        }
        while (await minuterie.WaitForNextTickAsync(arret));
    }
}
