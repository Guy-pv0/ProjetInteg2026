using Microsoft.EntityFrameworkCore;
using ProjetInteg2026.Components;
using ProjetInteg2026.Models;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using ProjetInteg2026.Services;
using DnsClient;
using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
var connectionString =
    builder.Configuration.GetConnectionString("Default");

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
        options.DetailedErrors = builder.Environment.IsDevelopment());
builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseMySql(
        connectionString,
        ServerVersion.AutoDetect(connectionString)
    ));
builder.Services.AddScoped<ProtectedSessionStorage>();
// Un seul AvisComptes pour tous les circuits : bannir ou supprimer un compte
// deconnecte aussitot les onglets ouverts de cette personne.
builder.Services.AddSingleton<AvisComptes>();
builder.Services.AddScoped<EtatConnexion>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ServiceArchive>();
builder.Services.AddScoped<ServicePropositions>();
builder.Services.AddScoped<ServiceImagesActivites>();
builder.Services.AddScoped<ServiceUtilisateurs>();
builder.Services.AddHttpClient<ServiceTraduction>(client =>
    client.Timeout = TimeSpan.FromSeconds(10));

// Validation des adresses courriel et envoi des liens de confirmation.
builder.Services.Configure<OptionsCourriel>(builder.Configuration.GetSection("Courriel"));

// LookupClient est thread-safe et garde un cache DNS : un seul suffit.
builder.Services.AddSingleton<ILookupClient>(_ => new LookupClient(new LookupClientOptions
{
    Timeout = TimeSpan.FromSeconds(3),
    UseCache = true,
    Retries = 1
}));

builder.Services.AddScoped<VerificateurCourriel>();
builder.Services.AddScoped<ServiceCourriel>();

// Les liens des courriels (desinscription, mot de passe oublie) sont signes
// avec ces cles : on les garde dans le projet pour qu'un lien envoye hier
// fonctionne encore apres un redemarrage ou sur un autre poste du labo.
builder.Services.AddDataProtection()
    .SetApplicationName("ProjetInteg2026")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "cles-protection")));
builder.Services.AddSingleton<JetonsInscription>();
builder.Services.AddScoped<ServiceNotifications>();

// Rappels automatiques (J-3, J-1) aux citoyens inscrits.
builder.Services.Configure<OptionsRappels>(builder.Configuration.GetSection("Rappels"));
// Adresse des liens des courriels envoyes en tache de fond : celle ou le
// serveur ecoute vraiment (profil http ou https), pas seulement Rappels:UrlSite.
builder.Services.AddSingleton<AdresseSite>();
builder.Services.AddHostedService<ServiceRappels>();
builder.Services.AddHostedService<ServiceStatutsInscriptions>();

// Place gardee pendant le formulaire d'inscription, et liste d'attente.
builder.Services.Configure<OptionsReservations>(builder.Configuration.GetSection("Reservations"));
builder.Services.AddSingleton<ServiceReservations>();
builder.Services.AddHostedService<ServiceListeAttente>();

builder.Services.AddLocalization(options =>
    options.ResourcesPath = "Resources");

var langues = new[]
{
    new CultureInfo("fr-CA"),
    new CultureInfo("en-CA")
};

IResult DefinirCulture(string culture, HttpContext httpContext)
{
    var langue = langues.FirstOrDefault(
        candidate => string.Equals(candidate.Name, culture, StringComparison.OrdinalIgnoreCase));

    if (langue is null)
    {
        return Results.BadRequest();
    }

    httpContext.Response.Cookies.Append(
        CookieRequestCultureProvider.DefaultCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(langue)),
        new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            IsEssential = true,
            SameSite = SameSiteMode.Lax
        });

    var returnUrl = httpContext.Request.Query["returnUrl"].ToString();
    return Results.LocalRedirect(string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl);
}

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("fr-CA");
    options.SupportedCultures = langues;
    options.SupportedUICultures = langues;
});

var app = builder.Build();

app.UseRequestLocalization();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapGet("/culture/{culture}", DefinirCulture);

var repertoireImages = Path.Combine(
    app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"),
    "uploads",
    "activity-images");
Directory.CreateDirectory(repertoireImages);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(repertoireImages),
    RequestPath = ImageReference.UploadPathPrefix.TrimEnd('/'),
    OnPrepareResponse = contexte =>
        contexte.Context.Response.Headers["X-Content-Type-Options"] = "nosniff"
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

// Rend la classe Program visible au projet de tests (WebApplicationFactory).
public partial class Program { }
