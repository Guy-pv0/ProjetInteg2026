using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public class ServiceStatutsInscriptions : BackgroundService
{
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly ILogger<ServiceStatutsInscriptions> _journal;

    public ServiceStatutsInscriptions(
        IDbContextFactory<AppDbContext> factory,
        ILogger<ServiceStatutsInscriptions> journal)
    {
        _factory = factory;
        _journal = journal;
    }

    protected override async Task ExecuteAsync(CancellationToken arret)
    {
        using var minuterie = new PeriodicTimer(TimeSpan.FromMinutes(1));

        do
        {
            try
            {
                await MarquerInscriptionsCompleteesAsync(arret);
            }
            catch (Exception ex) when (!arret.IsCancellationRequested)
            {
                _journal.LogError(ex, "Mise à jour des inscriptions terminées impossible");
            }
        }
        while (await minuterie.WaitForNextTickAsync(arret));
    }

    private async Task MarquerInscriptionsCompleteesAsync(CancellationToken arret)
    {
        await using var db = await _factory.CreateDbContextAsync(arret);

        var idsInscriptionsEchues = await db.Inscriptions
            .Where(i => i.Statut == Inscription.Confirmee &&
                        i.IdActiviteNavigation.DateHeur <= DateTime.Now)
            .Select(i => i.Id)
            .ToListAsync(arret);

        if (idsInscriptionsEchues.Count == 0)
        {
            return;
        }

        var nombre = await db.Inscriptions
            .Where(i => idsInscriptionsEchues.Contains(i.Id))
            .ExecuteUpdateAsync(
                modifications => modifications.SetProperty(i => i.Statut, Inscription.Completee),
                arret);

        if (nombre > 0)
        {
            _journal.LogInformation("{Nombre} inscription(s) marquée(s) comme complétée(s)", nombre);
        }
    }
}