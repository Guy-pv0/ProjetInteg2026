using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace ProjetInteg2026.Services;

/// <summary>
/// Envoie les courriels de l'application. Quand aucun serveur SMTP n'est
/// configure, le message est ecrit sur disque au lieu d'etre envoye : la
/// fonctionnalite reste testable en classe sans compte SMTP.
/// </summary>
public class ServiceCourriel
{
    private readonly OptionsCourriel _options;
    private readonly IWebHostEnvironment _environnement;
    private readonly ILogger<ServiceCourriel> _journal;

    public ServiceCourriel(
        IOptions<OptionsCourriel> options,
        IWebHostEnvironment environnement,
        ILogger<ServiceCourriel> journal)
    {
        _options = options.Value;
        _environnement = environnement;
        _journal = journal;
    }

    public bool EnvoiReel => _options.SmtpConfigure;

    public async Task EnvoyerAsync(string destinataire, string sujet, string corpsHtml)
    {
        if (!_options.SmtpConfigure)
        {
            await EcrireSurDisqueAsync(destinataire, sujet, corpsHtml);
            return;
        }

        // Gmail n'envoie qu'au nom du compte connecte (ou d'un alias verifie) :
        // sans expediteur explicite, on utilise le compte SMTP lui-meme.
        var expediteur = string.IsNullOrWhiteSpace(_options.Expediteur)
            ? _options.Utilisateur!
            : _options.Expediteur;

        using var message = new MailMessage
        {
            From = new MailAddress(expediteur, _options.NomExpediteur),
            Subject = sujet,
            Body = corpsHtml,
            IsBodyHtml = true
        };
        message.To.Add(destinataire);

        using var client = new SmtpClient(_options.Hote, _options.Port)
        {
            EnableSsl = _options.Ssl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            // Le formulaire attend l'envoi : on echoue vite si le serveur ne repond pas.
            Timeout = 15000
        };

        if (!string.IsNullOrWhiteSpace(_options.Utilisateur))
        {
            // Google affiche le mot de passe d'application en groupes
            // (« abcd efgh ijkl mnop ») : les espaces copies ne comptent pas.
            var motDePasse = _options.MotDePasse?.Replace(" ", "");

            client.UseDefaultCredentials = false;
            client.Credentials = new NetworkCredential(_options.Utilisateur, motDePasse);
        }

        await client.SendMailAsync(message);
        _journal.LogInformation("Courriel « {Sujet} » envoye a {Destinataire}", sujet, destinataire);
    }

    private async Task EcrireSurDisqueAsync(string destinataire, string sujet, string corpsHtml)
    {
        var dossier = Path.Combine(_environnement.ContentRootPath, _options.DossierDeveloppement);
        Directory.CreateDirectory(dossier);

        // Suffixe unique : deux courriels a la meme personne dans la meme
        // seconde (ex. demande de confirmation puis expiration) ne s'ecrasent pas.
        var nom = $"{DateTime.Now:yyyyMMdd-HHmmss}-{NettoyerNomFichier(destinataire)}-{Guid.NewGuid().ToString("N")[..6]}.html";
        var chemin = Path.Combine(dossier, nom);

        var contenu = $"<!-- A : {destinataire} -->\n<!-- Sujet : {sujet} -->\n{corpsHtml}";
        await File.WriteAllTextAsync(chemin, contenu);

        _journal.LogWarning(
            "Aucun serveur SMTP configure : le courriel pour {Destinataire} a ete ecrit dans {Chemin}",
            destinataire, chemin);
    }

    private static string NettoyerNomFichier(string valeur)
    {
        foreach (var interdit in Path.GetInvalidFileNameChars())
        {
            valeur = valeur.Replace(interdit, '_');
        }

        return valeur;
    }
}
