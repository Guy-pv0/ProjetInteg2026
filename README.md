# ProjetInteg2026




Utilisation de l’IA #1 :
« Pourquoi quand j'appuie sur mon bouton pour aller à la page detail basé sur l'id temporaire jai une erreur 404 »
Réponse: Problème avec le hot reload qui fais que la page n’était pas « connue »
Fix : Restart le programme

Utilisation de l’IA #2 :
« Comment changer de page dans le c# dans blazor»
Réponse: Injecte NavigationManager

Utilisation de l’IA #3 :
« Comment utiliser les données de la base de données dans ma page razor»
Réponse: 
Exemple dans une page .cshtml
@page
@using Microsoft.EntityFrameworkCore
@using ProjetInteg2026.Models
@inject AppDbContext db

@{
    var activites = db.Activites
        .Include(a => a.Inscriptions)
        .ThenInclude(i => i.IdCitoyenNavigation)
        .ToList();
}

<h1>Activités</h1>

@foreach (var activite in activites)
{
    <h2>@activite.Titre</h2>

    <p>@activite.Description</p>

    <p>Lieu : @activite.Lieu</p>

    <h3>Citoyens inscrits</h3>

    @foreach (var inscription in activite.Inscriptions)
    {
        <p>
            @inscription.IdCitoyenNavigation.Prenom
            @inscription.IdCitoyenNavigation.Nom
        </p>
    }
}

Utilisation de l’IA #4 :
« Pourquoi le delete activité que j’utilise avec ma base de donnée blazor ne met pas à jour dynamiquement ma liste»
Réponse: 
Ajoute un « activités.remove(activite) » pour l’enlever de la liste qui est déjà charger

Utilisation de l’IA #5 :
« Pourquoi mon bouton ne se grise pas : <button class="btn btn-primary texte-courrant" @onclick = "OpenPopup" @(activite?.CapaciteMax - nombreInscriptions <= 0 ? "disabled" : "")> S'inscrire </button>
Réponse: 
Ajoute un <button class="btn btn-primary texte-courrant" @onclick="OpenPopup" disabled="@(((activite?.CapaciteMax ?? 0) - nombreInscriptions) <= 0)"> S'inscrire </button>

Utilisation de l’IA #6 :
« Pourquoi mon bouton ne se grise pas : Pourquoi lorsque je fait ma transaction pour prioriser mes données mon exception(ex) dit qu’elle n’existe pas/quelle n’est pas utiliser?
Réponse: 
Enlever le nom de la variable Ex


J’ai utilisé l’IA pour comprendre des erreurs, déboguer le projet et modifier du code déjà existant. Je ne lui ai pas demandé de créer des fonctions complètes.

# Utilisation de l’IA #7 : Débogage d’une erreur 404

« Pourquoi, quand j’appuie sur mon bouton pour aller à la page détail basée sur l’id temporaire, j’ai une erreur 404 ? »

Réponse : Le problème venait du hot reload : la page n’était pas reconnue correctement par le programme.

Fix : Redémarrer le programme.

# Utilisation de l’IA #8 : Compréhension d’une erreur de lancement

« `dotnet watch run` ne marche pas : fichier projet MSBuild introuvable dans le dossier du projet. »

Réponse : La commande était lancée depuis le dossier racine, alors que le fichier `.csproj` se trouve dans le sous-dossier `ProjetInteg2026`.

Fix : Lancer `dotnet watch run --project .\ProjetInteg2026\ProjetInteg2026.csproj`.

# Utilisation de l’IA #9 : Correction des permissions et des erreurs Razor

« Un modérateur n’a pas les mêmes permissions qu’un administrateur ou qu’un gestionnaire. Les trois ont des permissions différentes. »

Réponse : L’IA a aidé à séparer les permissions des trois rôles dans `Services/EtatConnexion.cs` et à corriger des erreurs Razor dans `Components/Pages/Admin.razor`.

Fix : Garder les rôles distincts et vérifier que le projet compile.

# Utilisation de l’IA #10 : Modification du téléversement d’images

« Dans les propositions, la création et la modification d’activités, je veux pouvoir soit fournir un lien vers une image, soit téléverser une photo sur le site. Je veux que les deux options soient sécurisées. »

Réponse : L’IA a aidé à adapter le code existant pour proposer ces deux façons d’ajouter une image, puis à ajuster l’apparence du téléversement pour qu’il s’intègre aux pages.

Résultat : Le changement portait sur les formulaires d’activités existants, pas sur la création d’une fonction complète.
