using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Options;

namespace ProjetInteg2026.Services;

/// <summary>
/// Adresse publique du site, pour les liens des courriels envoyes en tache de
/// fond (confirmation, liste d'attente, rappels), sans page ouverte.
///
/// Rappels:UrlSite seul ne suffit pas : en developpement, le profil « http »
/// n'ecoute que sur http://localhost:5062 alors que la configuration pointe sur
/// https://localhost:7087, et les liens menaient a une page introuvable.
/// On prend donc l'adresse configuree si le serveur y ecoute vraiment (ou si
/// c'est un vrai domaine, derriere un proxy), sinon une adresse ou il ecoute.
///
/// On ne se fie jamais a l'entete Host d'une requete : un visiteur pourrait
/// alors faire pointer les liens des courriels des autres vers son site.
/// </summary>
public class AdresseSite
{
    private static readonly string[] HotesLocaux = ["localhost", "127.0.0.1", "[::1]"];

    private readonly string _configuree;
    private readonly IServer? _serveur;
    private readonly IHostApplicationLifetime? _vie;

    public AdresseSite(IOptions<OptionsRappels> options, IServer? serveur = null, IHostApplicationLifetime? vie = null)
    {
        _configuree = (options.Value.UrlSite ?? "").Trim().TrimEnd('/');
        _serveur = serveur;
        _vie = vie;
    }

    /// <summary>Sans « / » final, ou vide si aucune adresse n'est connue.</summary>
    public string Url
    {
        get
        {
            var ecoutees = AdressesEcoutees();

            if (_configuree.Length > 0 && (!EstLocale(_configuree) || ecoutees.Count == 0
                || ecoutees.Contains(_configuree, StringComparer.OrdinalIgnoreCase)))
                return _configuree;

            // HTTPS d'abord : c'est le profil par defaut de Visual Studio.
            return ecoutees.FirstOrDefault(a => a.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                ?? ecoutees.FirstOrDefault()
                ?? _configuree;
        }
    }

    /// <summary>
    /// Les adresses d'ecoute ne sont connues qu'une fois le serveur demarre :
    /// les taches de fond attendent ce moment avant de construire des liens.
    /// </summary>
    public async Task AttendreDemarrageAsync(CancellationToken arret)
    {
        if (_vie is null || _vie.ApplicationStarted.IsCancellationRequested)
            return;

        var demarre = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var surDemarrage = _vie.ApplicationStarted.Register(() => demarre.TrySetResult());
        using var surArret = arret.Register(() => demarre.TrySetCanceled(arret));
        await demarre.Task;
    }

    private List<string> AdressesEcoutees()
    {
        var adresses = _serveur?.Features.Get<IServerAddressesFeature>()?.Addresses;
        if (adresses is null)
            return [];

        return adresses
            .Select(Normaliser)
            .Where(a => a is not null)
            .Select(a => a!)
            .ToList();
    }

    // « http://[::]:80 », « http://+:80 » ou « http://*:80 » : toutes les
    // interfaces. Depuis le poste, c'est localhost.
    private static string? Normaliser(string adresse)
    {
        var propre = adresse.Trim().TrimEnd('/')
            .Replace("://+:", "://localhost:")
            .Replace("://*:", "://localhost:")
            .Replace("://[::]:", "://localhost:")
            .Replace("://0.0.0.0:", "://localhost:");

        return Uri.TryCreate(propre, UriKind.Absolute, out var uri)
            ? $"{uri.Scheme}://{(uri.Host == "::1" ? "[::1]" : uri.Host)}:{uri.Port}"
            : null;
    }

    private static bool EstLocale(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && HotesLocaux.Contains(uri.Host == "::1" ? "[::1]" : uri.Host, StringComparer.OrdinalIgnoreCase);
}
