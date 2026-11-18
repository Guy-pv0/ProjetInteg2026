using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public sealed class ServiceTraduction
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ServiceTraduction> _logger;
    private readonly ServiceArchive _archive;
    private bool _configurationManquanteSignalee;

    public ServiceTraduction(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<ServiceTraduction> logger,
        ServiceArchive archive)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
        _archive = archive;
    }

    public async Task<string?> TraduireTexteAsync(
        string? texte,
        string cultureCible,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(texte))
            return texte;

        string langueCible = cultureCible.Split('-')[0];
        if (langueCible.Equals("fr", StringComparison.OrdinalIgnoreCase))
            return texte;

        string? cle = _configuration["Traduction:Azure:Cle"];
        if (string.IsNullOrWhiteSpace(cle))
        {
            if (!_configurationManquanteSignalee)
            {
                _logger.LogWarning("Traduction automatique inactive : la clé Traduction:Azure:Cle n'est pas configurée.");
                _configurationManquanteSignalee = true;
            }

            return null;
        }

        string endpoint = _configuration["Traduction:Azure:Endpoint"]
            ?? "https://api.cognitive.microsofttranslator.com";
        string uri = $"{endpoint.TrimEnd('/')}/translate?api-version=3.0&from=fr&to={Uri.EscapeDataString(langueCible)}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, uri);
            request.Headers.Add("Ocp-Apim-Subscription-Key", cle);

            string? region = _configuration["Traduction:Azure:Region"];
            if (!string.IsNullOrWhiteSpace(region))
                request.Headers.Add("Ocp-Apim-Subscription-Region", region);

            request.Content = JsonContent.Create(new[] { new { Text = texte } });

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Le service de traduction a répondu avec le statut {StatusCode}.", response.StatusCode);
                return null;
            }

            using JsonDocument document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);

            return document.RootElement[0]
                .GetProperty("translations")[0]
                .GetProperty("text")
                .GetString();
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "Le service de traduction est inaccessible.");
            return null;
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Le service de traduction a dépassé le délai maximal.");
            return null;
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "La réponse du service de traduction est invalide.");
            return null;
        }
    }

    public async Task<string> ObtenirTitreActiviteAsync(
        AppDbContext db,
        Activite activite,
        string culture,
        CancellationToken cancellationToken = default)
    {
        string langue = culture.Split('-')[0];
        if (langue.Equals("fr", StringComparison.OrdinalIgnoreCase))
            return activite.Titre ?? string.Empty;

        var traduction = activite.Traductions.FirstOrDefault(t =>
            t.Culture.Equals(culture, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(traduction?.Titre))
            return traduction.Titre;

        string? titreTraduit = await TraduireTexteAsync(
            activite.Titre,
            culture,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(titreTraduit))
            return activite.Titre ?? string.Empty;

        var traductionAvant = traduction is null ? null : new
        {
            traduction.Culture,
            traduction.Titre,
            traduction.Description
        };

        if (traduction == null)
        {
            traduction = new ActiviteTraduction
            {
                IdActivite = activite.Id,
                Culture = culture
            };
            db.ActiviteTraductions.Add(traduction);
            activite.Traductions.Add(traduction);
        }

        traduction.Titre = titreTraduit;
        var traductionApres = new
        {
            traduction.Culture,
            traduction.Titre,
            traduction.Description
        };
        _archive.Ajouter(
            db,
            ServiceArchive.Modification,
            ServiceArchive.TypeActivite,
            activite.Id,
            new { Traduction = new { avant = traductionAvant, apres = traductionApres } },
            ServiceArchive.ActeurTraductionAutomatique,
            actionAutomatique: true);
        await db.SaveChangesAsync(cancellationToken);
        return titreTraduit;
    }

    public async Task<string> ObtenirDescriptionActiviteAsync(
        AppDbContext db,
        Activite activite,
        string culture,
        CancellationToken cancellationToken = default)
    {
        string langue = culture.Split('-')[0];
        if (langue.Equals("fr", StringComparison.OrdinalIgnoreCase))
            return activite.Description ?? string.Empty;

        var traduction = activite.Traductions.FirstOrDefault(t =>
            t.Culture.Equals(culture, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(traduction?.Description))
            return traduction.Description;

        string? descriptionTraduite = await TraduireTexteAsync(
            activite.Description,
            culture,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(descriptionTraduite))
            return activite.Description ?? string.Empty;

        var traductionAvant = traduction is null ? null : new
        {
            traduction.Culture,
            traduction.Titre,
            traduction.Description
        };

        if (traduction == null)
        {
            traduction = new ActiviteTraduction
            {
                IdActivite = activite.Id,
                Culture = culture,
                Titre = activite.Titre ?? string.Empty
            };
            db.ActiviteTraductions.Add(traduction);
            activite.Traductions.Add(traduction);
        }

        traduction.Description = descriptionTraduite;
        var traductionApres = new
        {
            traduction.Culture,
            traduction.Titre,
            traduction.Description
        };
        _archive.Ajouter(
            db,
            ServiceArchive.Modification,
            ServiceArchive.TypeActivite,
            activite.Id,
            new { Traduction = new { avant = traductionAvant, apres = traductionApres } },
            ServiceArchive.ActeurTraductionAutomatique,
            actionAutomatique: true);
        await db.SaveChangesAsync(cancellationToken);
        return descriptionTraduite;
    }
}
