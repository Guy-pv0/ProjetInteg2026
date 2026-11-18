namespace ProjetInteg2026.Tests.Infrastructure;

public sealed record CourrielEcrit(string Destinataire, string Sujet, string Corps);

/// <summary>
/// Sans serveur SMTP, ServiceCourriel ecrit chaque courriel dans un fichier :
/// cette classe donne un dossier temporaire au test et relit ces fichiers.
/// </summary>
public sealed class BoiteCourriels : IDisposable
{
    public const string Dossier = "courriels-test";

    public BoiteCourriels()
    {
        Racine = Path.Combine(Path.GetTempPath(), "ProjetInteg2026.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Racine);
    }

    /// <summary>A utiliser comme ContentRootPath de l'environnement.</summary>
    public string Racine { get; }

    public IReadOnlyList<CourrielEcrit> Lire()
    {
        var dossier = Path.Combine(Racine, Dossier);
        if (!Directory.Exists(dossier))
            return [];

        return Directory.GetFiles(dossier, "*.html")
            .Select(LireFichier)
            .ToList();
    }

    /// <summary>
    /// Les notifications partent en arriere-plan (Task.Run) : on attend que
    /// le nombre voulu de courriels soit ecrit.
    /// </summary>
    public async Task<IReadOnlyList<CourrielEcrit>> AttendreAsync(int nombre, int delaiMs = 5000)
    {
        var limite = DateTime.UtcNow.AddMilliseconds(delaiMs);

        while (DateTime.UtcNow < limite)
        {
            var courriels = Lire();
            if (courriels.Count >= nombre)
                return courriels;

            await Task.Delay(25);
        }

        return Lire();
    }

    private static CourrielEcrit LireFichier(string chemin)
    {
        // Le fichier peut etre encore ouvert en ecriture par la tache de fond.
        for (var essai = 0; ; essai++)
        {
            try
            {
                var lignes = File.ReadAllLines(chemin);
                var destinataire = lignes[0].Replace("<!-- A : ", "").Replace(" -->", "");
                var sujet = lignes[1].Replace("<!-- Sujet : ", "").Replace(" -->", "");
                return new CourrielEcrit(destinataire, sujet, string.Join('\n', lignes.Skip(2)));
            }
            catch (Exception) when (essai < 20)
            {
                Thread.Sleep(25);
            }
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Racine, recursive: true);
        }
        catch (IOException)
        {
            // Une tache de fond ecrit peut-etre encore : le dossier temporaire sera nettoye plus tard.
        }
    }
}
