using MySqlConnector;

namespace ProjetInteg2026.Services;

/// <summary>Résultat du test de connexion : version du serveur, BD courante et liste des tables.</summary>
public record InfoBd(string VersionServeur, string? BaseDeDonnees, IReadOnlyList<string> Tables);

/// <summary>
/// Service d'accès à la base de données MySQL.
/// Règle : on ouvre une connexion par opération (via MySqlDataSource, qui gère le pool)
/// et on la ferme automatiquement grâce à « await using ».
/// </summary>
public class BdService(MySqlDataSource sourceDonnees)
{
    /// <summary>Ouvre une connexion et retourne la version du serveur, la BD courante et ses tables.</summary>
    public async Task<InfoBd> ObtenirInfoAsync()
    {
        await using var connexion = await sourceDonnees.OpenConnectionAsync();

        await using var cmdVersion = new MySqlCommand("SELECT VERSION()", connexion);
        var version = (await cmdVersion.ExecuteScalarAsync())?.ToString() ?? "inconnue";

        // DATABASE() retourne NULL si aucune BD n'est sélectionnée dans la chaîne de connexion.
        await using var cmdBd = new MySqlCommand("SELECT DATABASE()", connexion);
        var bd = await cmdBd.ExecuteScalarAsync() as string;

        var tables = new List<string>();
        await using var cmdTables = new MySqlCommand("SHOW TABLES", connexion);
        await using var lecteur = await cmdTables.ExecuteReaderAsync();
        while (await lecteur.ReadAsync())
        {
            tables.Add(lecteur.GetString(0));
        }

        return new InfoBd(version, bd, tables);
    }
}
