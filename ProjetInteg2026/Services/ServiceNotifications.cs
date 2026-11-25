using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

/// <summary>
/// Courriels envoyes aux citoyens : confirmation d'inscription, avis de
/// modification d'une activite (avec un choix Oui / Non), retrait par un
/// gestionnaire et refus d'une proposition d'activite.
///
/// L'envoi se fait en arriere-plan : la page n'attend pas le serveur SMTP, et
/// un echec d'envoi n'annule jamais l'inscription ou la modification (il est
/// seulement journalise).
/// </summary>
public class ServiceNotifications
{
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly IServiceScopeFactory _scopes;
    private readonly JetonsInscription _jetons;
    private readonly NavigationManager _navigation;
    private readonly ILogger<ServiceNotifications> _journal;

    public ServiceNotifications(
        IDbContextFactory<AppDbContext> factory,
        IServiceScopeFactory scopes,
        JetonsInscription jetons,
        NavigationManager navigation,
        ILogger<ServiceNotifications> journal)
    {
        _factory = factory;
        _scopes = scopes;
        _jetons = jetons;
        _navigation = navigation;
        _journal = journal;
    }

    public async Task ConfirmerInscriptionAsync(int idInscription)
    {
        try
        {
            await using var db = await _factory.CreateDbContextAsync();

            var inscription = await db.Inscriptions
                .AsNoTracking()
                .Include(i => i.IdActiviteNavigation)
                .Include(i => i.IdCitoyenNavigation)
                .FirstOrDefaultAsync(i => i.Id == idInscription);

            if (inscription?.IdCitoyenNavigation.Email is not { } courriel)
                return;

            var activite = inscription.IdActiviteNavigation;
            var titre = activite.Titre ?? "Activité";

            EnvoyerEnArrierePlan(
            [
                (courriel,
                 ModelesCourriel.SujetConfirmationInscription(titre),
                 ModelesCourriel.ConfirmationInscription(
                     inscription.IdCitoyenNavigation.Prenom ?? "", titre, activite.DateHeur, activite.Lieu,
                     LienAnnulation(inscription.Id)))
            ]);
        }
        catch (Exception ex)
        {
            _journal.LogError(ex, "Courriel de confirmation de l'inscription {IdInscription} impossible", idInscription);
        }
    }

    /// <summary>
    /// Accuse de reception apres une annulation par le citoyen. A appeler
    /// une fois l'inscription supprimee : on recoit donc deja ses donnees.
    /// </summary>
    public void ConfirmerAnnulation(Inscription inscription)
    {
        try
        {
            if (inscription.IdCitoyenNavigation?.Email is not { } courriel || inscription.IdActiviteNavigation is not { } activite)
                return;

            var titre = activite.Titre ?? "Activité";
            var lienActivite = _navigation.ToAbsoluteUri($"/Detail/{activite.Id}").ToString();

            EnvoyerEnArrierePlan(
            [
                (courriel,
                 ModelesCourriel.SujetAnnulation(titre),
                 ModelesCourriel.Annulation(
                     inscription.IdCitoyenNavigation.Prenom ?? "", titre, activite.DateHeur, activite.Lieu, lienActivite))
            ]);
        }
        catch (Exception ex)
        {
            _journal.LogError(ex, "Courriel d'annulation de l'inscription {IdInscription} impossible", inscription.Id);
        }
    }

    /// <summary>
    /// Avise les inscrits si un champ qui les concerne a change (titre, date,
    /// lieu, description). La capacite ou l'image ne declenchent pas d'envoi.
    /// </summary>
    /// <param name="avant">Copie de l'activite avant la modification.</param>
    /// <returns>Nombre de courriels mis en file d'envoi.</returns>
    public async Task<int> NotifierModificationAsync(Activite avant, Activite apres)
    {
        var changements = new List<(string Libelle, string Avant, string Apres)>();

        if (!Equals(avant.Titre, apres.Titre))
            changements.Add(("Titre", avant.Titre ?? "", apres.Titre ?? ""));

        if (avant.DateHeur != apres.DateHeur)
            changements.Add(("Quand", ModelesCourriel.DateHeure(avant.DateHeur), ModelesCourriel.DateHeure(apres.DateHeur)));

        if (!Equals(avant.Lieu, apres.Lieu))
            changements.Add(("Lieu", Afficher(avant.Lieu), Afficher(apres.Lieu)));

        var descriptionModifiee = !Equals(avant.Description, apres.Description);

        if (changements.Count == 0 && !descriptionModifiee)
            return 0;

        try
        {
            await using var db = await _factory.CreateDbContextAsync();

            // Les inscriptions « Completee » concernent une activite deja passee.
            // Une inscription provisoire garde une place : la personne doit
            // connaitre les changements avant de confirmer.
            var inscrits = await db.Inscriptions
                .AsNoTracking()
                .Include(i => i.IdCitoyenNavigation)
                .Where(i => i.IdActivite == apres.Id
                         && (i.Statut == Inscription.Confirmee || i.Statut == Inscription.Provisoire)
                         && i.IdCitoyenNavigation.Email != null)
                .ToListAsync();

            var titre = apres.Titre ?? "Activité";
            var sujet = ModelesCourriel.SujetModification(titre);

            var courriels = inscrits
                .Select(i => (
                    i.IdCitoyenNavigation.Email!,
                    sujet,
                    ModelesCourriel.Modification(
                        i.IdCitoyenNavigation.Prenom ?? "", titre, apres.DateHeur, apres.Lieu, apres.Description,
                        changements, descriptionModifiee, LienAnnulation(i.Id),
                        // « Oui » : une place provisoire doit encore etre confirmee.
                        i.Statut == Inscription.Provisoire ? LienConfirmation(i.Id) : LienMaintien(i.Id))))
                .ToList();

            EnvoyerEnArrierePlan(courriels);
            return courriels.Count;
        }
        catch (Exception ex)
        {
            _journal.LogError(ex, "Avis de modification de l'activite {IdActivite} impossible", apres.Id);
            return 0;
        }
    }

    /// <summary>Avise le proposeur que sa proposition est refusee, avec la raison donnee par le moderateur.</summary>
    public void NotifierRefusProposition(PropositionActivite proposition, string raison)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(proposition.CourrielProposeur))
                return;

            var titre = proposition.Titre ?? "Activité";
            var lienProposer = _navigation.ToAbsoluteUri("/ProposerActivite").ToString();

            EnvoyerEnArrierePlan(
            [
                (proposition.CourrielProposeur,
                 ModelesCourriel.SujetRefusProposition(titre),
                 ModelesCourriel.RefusProposition(proposition.PrenomProposeur ?? "", titre, raison, lienProposer))
            ]);
        }
        catch (Exception ex)
        {
            _journal.LogError(ex, "Courriel de refus de la proposition {IdProposition} impossible", proposition.Id);
        }
    }

    /// <summary>
    /// Avise un participant qu'un gestionnaire l'a retire de l'activite. A
    /// appeler une fois l'inscription supprimee, avec l'activite et le citoyen charges.
    /// </summary>
    public void NotifierRetraitParticipant(Inscription inscription, string? raison)
    {
        try
        {
            if (inscription.IdCitoyenNavigation?.Email is not { } courriel || inscription.IdActiviteNavigation is not { } activite)
                return;

            var titre = activite.Titre ?? "Activité";
            var lienActivite = _navigation.ToAbsoluteUri($"/Detail/{activite.Id}").ToString();

            EnvoyerEnArrierePlan(
            [
                (courriel,
                 ModelesCourriel.SujetRetraitParticipant(titre),
                 ModelesCourriel.RetraitParticipant(
                     inscription.IdCitoyenNavigation.Prenom ?? "", titre, activite.DateHeur, activite.Lieu, raison, lienActivite))
            ]);
        }
        catch (Exception ex)
        {
            _journal.LogError(ex, "Courriel de retrait de l'inscription {IdInscription} impossible", inscription.Id);
        }
    }

    /// <summary>
    /// Avise les personnes retirees parce que la capacite a ete reduite : plus
    /// de place, mais elles sont en tete de la liste d'attente.
    /// </summary>
    /// <returns>Nombre de courriels mis en file d'envoi.</returns>
    public int NotifierRetraitFautePlaces(IReadOnlyList<RetraitFautePlaces> retraits)
    {
        try
        {
            var courriels = retraits
                .Where(r => !string.IsNullOrWhiteSpace(r.Inscription.IdCitoyenNavigation?.Email)
                         && r.Inscription.IdActiviteNavigation is not null)
                .Select(r =>
                {
                    var activite = r.Inscription.IdActiviteNavigation;
                    var titre = activite.Titre ?? "Activité";

                    return (r.Inscription.IdCitoyenNavigation.Email!,
                        ModelesCourriel.SujetRetraitFautePlaces(titre),
                        ModelesCourriel.RetraitFautePlaces(
                            r.Inscription.IdCitoyenNavigation.Prenom ?? "", titre, activite.DateHeur, activite.Lieu,
                            r.Position, _navigation.ToAbsoluteUri($"/Detail/{activite.Id}").ToString()));
                })
                .ToList();

            EnvoyerEnArrierePlan(courriels);
            return courriels.Count;
        }
        catch (Exception ex)
        {
            _journal.LogError(ex, "Avis de retrait faute de places impossibles");
            return 0;
        }
    }

    /// <summary>Courriel au titulaire d'un compte banni, debanni ou supprime par un admin.</summary>
    public void NotifierCompte(Utilisateur utilisateur, ActionCompte action, string? raison)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(utilisateur.Courriel))
                return;

            var (sujet, corps) = action switch
            {
                ActionCompte.Bannissement => (ModelesCourriel.SujetBannissement,
                    ModelesCourriel.Bannissement(utilisateur.Identifiant, raison ?? "")),
                ActionCompte.Debannissement => (ModelesCourriel.SujetDebannissement,
                    ModelesCourriel.Debannissement(utilisateur.Identifiant, _navigation.ToAbsoluteUri("/Connexion").ToString())),
                _ => (ModelesCourriel.SujetSuppressionCompte,
                    ModelesCourriel.SuppressionCompte(utilisateur.Identifiant, raison))
            };

            EnvoyerEnArrierePlan([(utilisateur.Courriel, sujet, corps)]);
        }
        catch (Exception ex)
        {
            _journal.LogError(ex, "Courriel ({Action}) au compte {IdUtilisateur} impossible", action, utilisateur.Id);
        }
    }

    private static string Afficher(string? valeur) =>
        string.IsNullOrWhiteSpace(valeur) ? "À confirmer" : valeur;

    // Construit pendant que la page est encore la : NavigationManager connait l'adresse du site.
    private string LienAnnulation(int idInscription) =>
        _navigation.ToAbsoluteUri($"/AnnulerInscription?jeton={Uri.EscapeDataString(_jetons.Creer(idInscription))}").ToString();

    // Meme jeton que l'annulation : il prouve deja que le lien vient du courriel.
    private string LienMaintien(int idInscription) =>
        _navigation.ToAbsoluteUri($"/GarderInscription?jeton={Uri.EscapeDataString(_jetons.Creer(idInscription))}").ToString();

    private string LienConfirmation(int idInscription) =>
        _navigation.ToAbsoluteUri($"/ConfirmerInscription?jeton={Uri.EscapeDataString(_jetons.CreerConfirmation(idInscription))}").ToString();

    private void EnvoyerEnArrierePlan(IReadOnlyList<(string Destinataire, string Sujet, string Corps)> courriels)
    {
        if (courriels.Count == 0)
            return;

        _ = Task.Run(async () =>
        {
            // La page (et sa portee) peut disparaitre avant la fin : on se cree la notre.
            using var portee = _scopes.CreateScope();
            var service = portee.ServiceProvider.GetRequiredService<ServiceCourriel>();

            foreach (var (destinataire, sujet, corps) in courriels)
            {
                try
                {
                    await service.EnvoyerAsync(destinataire, sujet, corps);
                }
                catch (Exception ex)
                {
                    // Un destinataire en echec ne bloque pas les suivants.
                    _journal.LogError(ex, "Envoi de « {Sujet} » a {Destinataire} impossible", sujet, destinataire);
                }
            }
        });
    }
}
