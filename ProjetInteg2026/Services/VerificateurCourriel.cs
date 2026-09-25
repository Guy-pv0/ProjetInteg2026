using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using DnsClient;

namespace ProjetInteg2026.Services;

public enum EtatCourriel
{
    Valide,
    FormatInvalide,
    DomaineSansCourriel
}

/// <summary>
/// Verifie qu'une adresse est ecrite correctement et que son domaine accepte
/// vraiment du courriel (enregistrements MX).
///
/// Aucune methode ne permet de confirmer a distance qu'une boite precise
/// existe : les serveurs repondent volontairement de la meme facon pour une
/// adresse valide et une adresse inventee, justement pour empecher la recolte
/// d'adresses. C'est le clic sur le lien de validation qui prouve que la boite
/// existe ET qu'elle appartient bien a la personne.
/// </summary>
public class VerificateurCourriel
{
    private static readonly EmailAddressAttribute Format = new();

    private readonly ILookupClient _dns;
    private readonly ILogger<VerificateurCourriel> _journal;
    private readonly bool _verifierDomaine;

    public VerificateurCourriel(
        ILookupClient dns,
        IConfiguration configuration,
        ILogger<VerificateurCourriel> journal)
    {
        _dns = dns;
        _journal = journal;
        _verifierDomaine = configuration.GetValue("Courriel:VerifierDomaine", true);
    }

    public async Task<EtatCourriel> VerifierAsync(string? adresse, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(adresse))
            return EtatCourriel.FormatInvalide;

        adresse = adresse.Trim();

        if (adresse.Length > 255 || !Format.IsValid(adresse))
            return EtatCourriel.FormatInvalide;

        // MailAddress est plus strict que l'attribut et nous donne le domaine.
        string domaine;
        try
        {
            domaine = new MailAddress(adresse).Host;
        }
        catch (FormatException)
        {
            return EtatCourriel.FormatInvalide;
        }

        // « bob@localhost » passe les deux tests precedents mais n'est pas
        // une adresse publique.
        if (!domaine.Contains('.'))
            return EtatCourriel.FormatInvalide;

        if (!_verifierDomaine)
            return EtatCourriel.Valide;

        return await DomaineAccepteDuCourrielAsync(domaine, ct);
    }

    private async Task<EtatCourriel> DomaineAccepteDuCourrielAsync(string domaine, CancellationToken ct)
    {
        try
        {
            var reponse = await _dns.QueryAsync(domaine, QueryType.MX, cancellationToken: ct);

            if (reponse.HasError)
            {
                // Le domaine n'existe pas du tout : l'adresse ne peut pas exister.
                if (reponse.Header.ResponseCode == DnsHeaderResponseCode.NotExistentDomain)
                    return EtatCourriel.DomaineSansCourriel;

                // Autre erreur DNS : on ne bloque pas une adresse peut-etre bonne.
                return EtatCourriel.Valide;
            }

            var mx = reponse.Answers.MxRecords().ToList();

            if (mx.Count > 0)
            {
                // RFC 7505 : un MX qui pointe vers « . » signifie explicitement
                // « ce domaine ne recoit aucun courriel » (ex. example.com).
                var refuseToutCourriel = mx.All(m =>
                    string.IsNullOrEmpty(m.Exchange.Value) || m.Exchange.Value == ".");

                return refuseToutCourriel
                    ? EtatCourriel.DomaineSansCourriel
                    : EtatCourriel.Valide;
            }

            // Sans MX, la RFC 5321 permet de livrer a l'adresse A du domaine.
            var secours = await _dns.QueryAsync(domaine, QueryType.A, cancellationToken: ct);

            return secours.Answers.ARecords().Any()
                ? EtatCourriel.Valide
                : EtatCourriel.DomaineSansCourriel;
        }
        catch (Exception ex)
        {
            // DNS injoignable (pare-feu de l'ecole, hors ligne) : on laisse
            // passer plutot que de refuser une adresse correcte.
            _journal.LogWarning(ex, "Verification DNS impossible pour le domaine {Domaine}", domaine);
            return EtatCourriel.Valide;
        }
    }
}
