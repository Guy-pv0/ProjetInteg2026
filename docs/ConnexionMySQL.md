# Connexion MySQL – application Blazor (ProjetInteg2026)

**Constat de départ :** aucune branche (`Guy`, `main`, `WebDev`, `Kim`, `xavier`) ne contenait de code de connexion à une base de données : aucun package NuGet, aucune chaîne de connexion. Tout a été ajouté à partir de zéro sur la branche `Guy`.

**Solution retenue :** le pilote **MySqlConnector** (pilote MySQL recommandé pour .NET, compatible MySQL 8 et MariaDB) + une page de diagnostic `/TestBd` qui affiche soit « connexion réussie », soit l'erreur exacte.

---

## 1. Changements faits (quoi, où, pourquoi)

| Fichier | Changement | Pourquoi |
|---|---|---|
| `ProjetInteg2026/ProjetInteg2026.csproj` | Ajout du package `MySqlConnector.DependencyInjection` 2.6.2 et d'un `UserSecretsId` | Le package installe le pilote MySQL et permet de l'enregistrer en une ligne dans `Program.cs`. Le `UserSecretsId` permet de garder le mot de passe hors de git (voir § 2). |
| `ProjetInteg2026/appsettings.Development.json` | Ajout de `ConnectionStrings:MySql` | C'est ici que l'app lit l'adresse du serveur, la BD, l'usager et le mot de passe. **À adapter** (voir § 2). |
| `ProjetInteg2026/Program.cs` | `using MySqlConnector;`, lecture de la chaîne, `AddMySqlDataSource(...)`, `AddScoped<BdService>()` | Enregistre la « source de connexions » (avec pool) et le service BD dans l'injection de dépendances. Si la chaîne est absente, l'app s'arrête au démarrage avec un message clair au lieu de planter plus tard. |
| `ProjetInteg2026/Services/BdService.cs` (**nouveau**) | Service avec `ObtenirInfoAsync()` | Exemple minimal : ouvrir une connexion, exécuter des requêtes, fermer. À réutiliser pour les vraies pages (Accueil, Détail, Connexion). |
| `ProjetInteg2026/Components/Pages/TestBd.razor` (**nouveau**) | Page `/TestBd` | Teste la connexion à chaque chargement et affiche version du serveur, BD courante, tables, ou le message d'erreur complet. |
| `.gitignore` (**nouveau**) + `bin/` et `obj/` retirés de git | 112 fichiers de compilation ne sont plus suivis | Ces fichiers sont régénérés à chaque `dotnet build`; suivis dans git, ils changent à chaque build et créent des conflits inutiles dans les PR. Ils restent sur votre disque; rien à faire de votre côté. |
| `JournalAI.docx` | Ajout de « Utilisation de l'IA #2 » | Journal d'utilisation de l'IA du projet. |

Rien d'autre n'a été modifié (pages existantes, layout, CSS intacts).

---

## 2. Configurer VOTRE connexion (à faire une fois)

Ouvrir `ProjetInteg2026/appsettings.Development.json` et remplacer les valeurs :

```json
"ConnectionStrings": {
  "MySql": "Server=localhost;Port=3306;Database=NOM_DE_VOTRE_BD;User ID=root;Password=VOTRE_MOT_DE_PASSE;"
}
```

| Clé | Valeur à mettre |
|---|---|
| `Server` / `Port` | Où roule MySQL. Installation locale (MySQL Installer, XAMPP, WAMP, Workbench) : `localhost` et `3306`. |
| `Database` | Nom exact de votre BD (dans MySQL : `SHOW DATABASES;`). |
| `User ID` / `Password` | Votre compte MySQL (souvent `root`). |

**Option recommandée (mot de passe hors de git)** – dans un terminal, dossier `ProjetInteg2026` :

```bash
dotnet user-secrets set "ConnectionStrings:MySql" "Server=localhost;Port=3306;Database=ma_bd;User ID=root;Password=secret;"
```

La valeur du user-secret a priorité sur celle de `appsettings.Development.json`, et elle reste sur votre PC seulement.

---

## 3. Vérifier que ça marche

```bash
cd ProjetInteg2026
dotnet run
```

Ouvrir **http://localhost:5062/TestBd** (ou le port affiché dans le terminal).

- Vert = connecté (version du serveur, nom de la BD, liste des tables).
- Rouge = le message d'erreur exact est affiché; voir § 4.

---

## 4. Erreurs fréquentes et solutions

| Message affiché | Cause | Solution |
|---|---|---|
| `Unable to connect to any of the specified MySQL hosts` | MySQL n'est pas démarré, ou mauvais `Server`/`Port` | Démarrer le service MySQL (Services Windows, XAMPP, etc.). Vérifier le port (3306 par défaut). |
| `Access denied for user 'x'@'localhost'` | Mauvais usager ou mot de passe | Tester le compte dans MySQL Workbench ou `mysql -u x -p`. |
| `Unknown database 'x'` | Le nom de BD n'existe pas | `SHOW DATABASES;` puis corriger `Database=`. |
| `Chaîne de connexion « ConnectionStrings:MySql » introuvable` | Clé absente de `appsettings.Development.json`, ou app lancée hors du mode Development | Ajouter la clé (§ 2). Lancer avec `dotnet run` (profil `http`/`https` de `launchSettings.json`). |
| `Connections using insecure transport are prohibited` | Le serveur exige SSL | Ajouter `SslMode=Required;` à la fin de la chaîne. |
| `The handshake failed ...` / erreur de certificat | Certificat auto-signé du serveur local | Ajouter `SslMode=None;` (développement local seulement). |
| `Authentication method 'caching_sha2_password' not supported` | Vieux pilote `MySql.Data` avec MySQL 8 | N'arrive pas avec MySqlConnector. Si `MySql.Data` a été ajouté avant, le retirer du `.csproj`. |
| `NU1101` / `Unable to find package MySqlConnector...` | Restauration NuGet bloquée | `dotnet restore` avec accès à nuget.org (réseau, VPN, antivirus). |

---

## 5. Utiliser la BD dans une page (prochaine étape)

Ajouter une méthode dans `Services/BdService.cs` (toujours avec des paramètres `@nom`, jamais de concaténation de chaîne) :

```csharp
public async Task<int> CompterPlacesAsync(int idActivite)
{
    await using var connexion = await sourceDonnees.OpenConnectionAsync();
    await using var cmd = new MySqlCommand(
        "SELECT places_restantes FROM activite WHERE id = @id", connexion);
    cmd.Parameters.AddWithValue("@id", idActivite);
    return Convert.ToInt32(await cmd.ExecuteScalarAsync());
}
```

Puis dans une page Razor (ex. `Detail.razor`) :

```razor
@inject ProjetInteg2026.Services.BdService Bd

@code {
    private int places;
    protected override async Task OnInitializedAsync() => places = await Bd.CompterPlacesAsync(id);
}
```

Si le cours demande un ORM : ajouter `Pomelo.EntityFrameworkCore.MySql` (Entity Framework Core). Il utilise MySqlConnector en dessous, donc la chaîne de connexion actuelle reste valide.

---

## 6. Journal de ce que l'IA a exécuté

Tout a été exécuté dans un conteneur Linux (Ubuntu 24.04) de Claude Code, **pas sur votre ordinateur**. Aucune modification n'a été faite ailleurs que sur la branche `Guy`.

| # | Commande | Résultat |
|---|---|---|
| 1 | `git status`, `git log`, `git grep -i mysql` sur toutes les branches | Aucun code MySQL nulle part. Branche `Guy` propre, à jour avec `origin/Guy`. |
| 2 | `apt-get install mysql-server` | MySQL 8.0.46 installé et démarré (pour tester). |
| 3 | `apt-get install dotnet-sdk-9.0` | Introuvable (le SDK .NET 9 n'est plus distribué : fin de support en mai 2026). Le SDK .NET 10 a été installé à la place; il compile un projet `net9.0` sans changement. Sur votre PC, le SDK 9 déjà installé continue de fonctionner. |
| 4 | `mysql` : création de la BD `projetinteg2026`, de l'usager `projet` (authentification `caching_sha2_password`, le défaut de MySQL 8) et de la table `activite` (2 lignes) | OK. |
| 5 | `git rm -r --cached ProjetInteg2026/bin ProjetInteg2026/obj` | 112 fichiers retirés du suivi git (toujours présents sur disque). |
| 6 | `dotnet build ProjetInteg2026/ProjetInteg2026.csproj` | 1re tentative : erreur CS1061, `AddMySqlDataSource` introuvable. Correction : ajout de `using MySqlConnector;` dans `Program.cs`. 2e tentative : **réussi, 0 erreur, 0 avertissement**. |
| 7 | `dotnet run` puis `curl http://localhost:5062/TestBd` avec la bonne chaîne | Page verte : « Connexion réussie », version 8.0.46, BD `projetinteg2026`, table `activite`. |
| 8 | Même test avec un mauvais mot de passe | Page rouge : `MySqlException : Access denied for user 'projet'@'localhost' (using password: YES)`. |
| 9 | Même test avec MySQL injoignable (port 3307) | Page rouge : `MySqlException : Unable to connect to any of the specified MySQL hosts.` |
| 10 | `git commit` (2 commits : 1. `.gitignore` + retrait de bin/obj, 2. connexion MySQL + docs) puis `git push -u origin Guy` | Poussé sur la branche `Guy` seulement. |
