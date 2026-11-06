using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Tests.Infrastructure;

/// <summary>
/// Base SQLite en memoire, creee a neuf pour chaque test. Tous les contextes
/// partagent la meme connexion ouverte : la base vit tant que l'objet vit.
/// Sert aussi de fabrique, comme AddDbContextFactory dans Program.cs.
/// </summary>
public sealed class BaseDonneesTest : IDbContextFactory<AppDbContext>, IDisposable
{
    private readonly SqliteConnection _connexion;
    private readonly DbContextOptions<AppDbContext> _options;

    public BaseDonneesTest()
    {
        _connexion = new SqliteConnection("DataSource=:memory:");
        _connexion.Open();

        // Les cles etrangeres doivent bloquer comme dans MySQL.
        using (var commande = _connexion.CreateCommand())
        {
            commande.CommandText = "PRAGMA foreign_keys = ON;";
            commande.ExecuteNonQuery();
        }

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connexion)
            .Options;

        using var db = CreateDbContext();
        db.Database.EnsureCreated();
    }

    public AppDbContext CreateDbContext() => new AppDbContextSqlite(_options);

    public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(CreateDbContext());

    public void Dispose() => _connexion.Dispose();
}

/// <summary>
/// AppDbContext.OnConfiguring appelle toujours UseMySql : on le neutralise, et
/// on retire les types propres a MySQL (enum, collation) que SQLite refuse.
/// </summary>
public class AppDbContextSqlite : AppDbContext
{
    public AppDbContextSqlite(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Model.RemoveAnnotation(RelationalAnnotationNames.Collation);

        foreach (var entite in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var propriete in entite.GetProperties())
            {
                propriete.SetColumnType(null);
            }
        }
    }
}
