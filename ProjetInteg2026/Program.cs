using MySqlConnector;
using ProjetInteg2026.Components;
using ProjetInteg2026.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// --- Base de données MySQL ---
// La chaîne de connexion est lue dans appsettings.Development.json (ou dans les user-secrets),
// sous la clé "ConnectionStrings:MySql". Si elle est absente, on arrête tout de suite avec un message clair.
var chaineConnexion = builder.Configuration.GetConnectionString("MySql")
    ?? throw new InvalidOperationException(
        "Chaîne de connexion « ConnectionStrings:MySql » introuvable. Ajoutez-la dans appsettings.Development.json.");

// MySqlDataSource = fabrique de connexions (avec pool). Un seul pour toute l'application.
builder.Services.AddMySqlDataSource(chaineConnexion);

// Service maison qui exécute les requêtes SQL (voir Services/BdService.cs).
builder.Services.AddScoped<BdService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();


app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
