using System.Net;

namespace ProjetInteg2026.Services;

/// <summary>Contenu des courriels envoyés par l'application.</summary>
public static class ModelesCourriel
{
    public const string SujetValidation = "Confirmez votre adresse courriel";

    /// <param name="lien">URL absolue de la page de confirmation.</param>
    public static string Validation(string identifiant, string lien, int heures)
    {
        // WebUtility.HtmlEncode : l'identifiant vient d'un formulaire, il ne
        // doit pas pouvoir injecter de balises dans le courriel.
        var nom = WebUtility.HtmlEncode(identifiant);
        var url = WebUtility.HtmlEncode(lien);

        return $$"""
        <!DOCTYPE html>
        <html lang="fr">
        <head><meta charset="utf-8"></head>
        <body style="margin:0;padding:24px;background:#f4f4f4;font-family:Arial,Helvetica,sans-serif;color:#222;">
          <div style="max-width:560px;margin:0 auto;background:#fff;border-radius:8px;padding:32px;">
            <h1 style="margin:0 0 16px;font-size:24px;">Activités Trois-Rivières</h1>
            <p>Bonjour {{nom}},</p>
            <p>Un compte a été créé pour vous. Cliquez sur le bouton ci-dessous pour confirmer votre adresse courriel et activer le compte.</p>
            <p style="text-align:center;margin:32px 0;">
              <a href="{{url}}" style="background:#0076D5;color:#fff;padding:14px 28px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;">
                Confirmer mon adresse
              </a>
            </p>
            <p style="font-size:13px;color:#666;">Si le bouton ne fonctionne pas, copiez ce lien dans votre navigateur :<br>
              <a href="{{url}}">{{url}}</a>
            </p>
            <p style="font-size:13px;color:#666;">Ce lien expire dans {{heures}} heures et ne peut servir qu'une seule fois.</p>
            <p style="font-size:13px;color:#666;">Si vous n'avez pas demandé ce compte, ignorez ce message.</p>
          </div>
        </body>
        </html>
        """;
    }

    private static readonly System.Globalization.CultureInfo _fr = new("fr-CA");

    public static string SujetRappel(string titre, string quand) =>
        $"Rappel : {titre} {quand}";

    /// <summary>« aujourd'hui », « demain » ou « dans N jours ».</summary>
    public static string Quand(DateTime debut, DateTime maintenant)
    {
        var jours = (debut.Date - maintenant.Date).Days;

        return jours switch
        {
            <= 0 => "aujourd'hui",
            1 => "demain",
            _ => $"dans {jours} jours"
        };
    }

    /// <param name="lienAnnulation">URL absolue de la page d'annulation.</param>
    public static string Rappel(
        string prenom, string titre, DateTime debut, string? lieu,
        string? description, string quand, string lienAnnulation)
    {
        // Les champs viennent de formulaires : on les encode tous.
        var nom = WebUtility.HtmlEncode(prenom);
        var activite = WebUtility.HtmlEncode(titre);
        var date = WebUtility.HtmlEncode(debut.ToString("dddd d MMMM yyyy", _fr));
        var heure = WebUtility.HtmlEncode(debut.ToString("HH'h'mm", _fr));
        var endroit = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(lieu) ? "À confirmer" : lieu);
        var details = WebUtility.HtmlEncode(description ?? "");
        var url = WebUtility.HtmlEncode(lienAnnulation);

        return $$"""
        <!DOCTYPE html>
        <html lang="fr">
        <head><meta charset="utf-8"></head>
        <body style="margin:0;padding:24px;background:#f4f4f4;font-family:Arial,Helvetica,sans-serif;color:#222;">
          <div style="max-width:560px;margin:0 auto;background:#fff;border-radius:8px;padding:32px;">
            <h1 style="margin:0 0 16px;font-size:24px;">Activités Trois-Rivières</h1>
            <p>Bonjour {{nom}},</p>
            <p>Petit rappel : l'activité <strong>{{activite}}</strong> à laquelle vous êtes inscrit(e) a lieu {{quand}}.</p>
            <table style="border-collapse:collapse;margin:16px 0;">
              <tr><td style="padding:4px 16px 4px 0;color:#666;">Date</td><td style="padding:4px 0;">{{date}}</td></tr>
              <tr><td style="padding:4px 16px 4px 0;color:#666;">Heure</td><td style="padding:4px 0;">{{heure}}</td></tr>
              <tr><td style="padding:4px 16px 4px 0;color:#666;">Lieu</td><td style="padding:4px 0;">{{endroit}}</td></tr>
            </table>
            <p style="white-space:pre-line;">{{details}}</p>
            <p style="margin-top:32px;">Vous ne pourrez pas venir ? Libérez votre place pour quelqu'un d'autre :</p>
            <p style="text-align:center;margin:16px 0 32px;">
              <a href="{{url}}" style="background:#c0392b;color:#fff;padding:12px 24px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;">
                Annuler mon inscription
              </a>
            </p>
            <p style="font-size:13px;color:#666;">Si le bouton ne fonctionne pas, copiez ce lien dans votre navigateur :<br>
              <a href="{{url}}">{{url}}</a>
            </p>
            <p style="font-size:13px;color:#666;">Vous recevez ce courriel parce que vous vous êtes inscrit(e) à cette activité.</p>
          </div>
        </body>
        </html>
        """;
    }

    /// <summary>« jeudi 5 novembre 2026 à 14h00 », ou « À confirmer ».</summary>
    public static string DateHeure(DateTime? debut) =>
        debut is null ? "À confirmer" : debut.Value.ToString("dddd d MMMM yyyy 'à' HH'h'mm", _fr);

    public static string SujetConfirmationInscription(string titre) =>
        $"Inscription confirmée : {titre}";

    /// <param name="lienAnnulation">URL absolue de la page d'annulation.</param>
    public static string ConfirmationInscription(
        string prenom, string titre, DateTime? debut, string? lieu, string lienAnnulation)
    {
        var nom = WebUtility.HtmlEncode(prenom);
        var activite = WebUtility.HtmlEncode(titre);

        return Gabarit($$"""
            <p>Bonjour {{nom}},</p>
            <p>Votre inscription à l'activité <strong>{{activite}}</strong> est confirmée. À bientôt !</p>
            {{TableauActivite(debut, lieu)}}
            <p>Vous recevrez un rappel par courriel quelques jours avant l'activité.</p>
            {{BoutonAnnulation(lienAnnulation, "Vos plans changent ? Vous pouvez vous désinscrire en tout temps :")}}
            """);
    }

    public static string SujetPromotionListeAttente(string titre) =>
        $"Une place s'est libérée : {titre}";

    /// <summary>Envoye quand une personne de la liste d'attente obtient une place.</summary>
    /// <param name="lienAnnulation">URL absolue de la page d'annulation.</param>
    public static string PromotionListeAttente(
        string prenom, string titre, DateTime? debut, string? lieu, string lienAnnulation)
    {
        var nom = WebUtility.HtmlEncode(prenom);
        var activite = WebUtility.HtmlEncode(titre);

        return Gabarit($$"""
            <p>Bonjour {{nom}},</p>
            <p>Bonne nouvelle ! Une place s'est libérée pour l'activité <strong>{{activite}}</strong>.
               Comme vous étiez sur la liste d'attente, vous êtes maintenant inscrit(e).</p>
            {{TableauActivite(debut, lieu)}}
            <p>Vous recevrez un rappel par courriel quelques jours avant l'activité.</p>
            {{BoutonAnnulation(lienAnnulation, "Vous ne pouvez plus y aller ? Libérez votre place pour la personne suivante :")}}
            """);
    }

    public static string SujetListeAttenteSansPlace(string titre) =>
        $"Aucune place ne s'est libérée : {titre}";

    /// <summary>
    /// Envoye quand l'activite commence alors que la personne est encore sur
    /// la liste d'attente : elle n'aura pas de place et en est retiree.
    /// </summary>
    /// <param name="urlSite">Adresse publique du site, pour voir les autres activites.</param>
    public static string ListeAttenteSansPlace(
        string prenom, string titre, DateTime? debut, string? lieu, string urlSite)
    {
        var nom = WebUtility.HtmlEncode(prenom);
        var activite = WebUtility.HtmlEncode(titre);
        var site = WebUtility.HtmlEncode(urlSite);

        return Gabarit($$"""
            <p>Bonjour {{nom}},</p>
            <p>L'activité <strong>{{activite}}</strong> a commencé et, malheureusement, aucune place
               ne s'est libérée pour vous. Vous avez été retiré(e) de la liste d'attente.</p>
            {{TableauActivite(debut, lieu)}}
            <p>Merci de votre intérêt ! D'autres activités vous attendent peut-être :
               <a href="{{site}}">{{site}}</a></p>
            """);
    }

    public static string SujetConfirmationRequise(string titre) =>
        $"Confirmez votre inscription : {titre}";

    public static string SujetPromotionAConfirmer(string titre) =>
        $"Une place s'est libérée, confirmez-la : {titre}";

    /// <summary>
    /// Envoye quand une place est gardee de facon provisoire : le citoyen doit
    /// cliquer sur le lien avant l'expiration, sinon la place va au suivant.
    /// </summary>
    /// <param name="depuisListeAttente">Vrai si la place vient de se liberer pour une personne en liste d'attente.</param>
    /// <param name="lienConfirmation">URL absolue de la page de confirmation.</param>
    public static string ConfirmationRequise(
        string prenom, string titre, DateTime? debut, string? lieu,
        string lienConfirmation, int minutes, bool depuisListeAttente)
    {
        var nom = WebUtility.HtmlEncode(prenom);
        var activite = WebUtility.HtmlEncode(titre);
        var url = WebUtility.HtmlEncode(lienConfirmation);
        var delai = WebUtility.HtmlEncode(Delai(minutes));

        var introduction = depuisListeAttente
            ? $"""
              <p>Bonne nouvelle ! Une place s'est libérée pour l'activité <strong>{activite}</strong>
                 et, comme vous étiez sur la liste d'attente, elle vous est réservée.</p>
              """
            : $"""
              <p>Merci de votre intérêt pour l'activité <strong>{activite}</strong> !
                 Une place vous est réservée temporairement.</p>
              """;

        return Gabarit($$"""
            <p>Bonjour {{nom}},</p>
            {{introduction}}
            {{TableauActivite(debut, lieu)}}
            <p><strong>Pour garder cette place, confirmez votre inscription d'ici {{delai}}.</strong>
               Sans confirmation, elle sera offerte à la personne suivante.</p>
            <p style="text-align:center;margin:32px 0;">
              <a href="{{url}}" style="background:#68B545;color:#fff;padding:14px 28px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;">
                Confirmer mon inscription
              </a>
            </p>
            <p style="font-size:13px;color:#666;">Si le bouton ne fonctionne pas, copiez ce lien dans votre navigateur :<br>
              <a href="{{url}}">{{url}}</a>
            </p>
            <p style="font-size:13px;color:#666;">Vous ne souhaitez plus participer ? Ignorez simplement ce message : la place sera libérée automatiquement.</p>
            """);
    }

    public static string SujetConfirmationExpiree(string titre) =>
        $"Inscription non confirmée : {titre}";

    /// <summary>Envoye quand une inscription provisoire n'a pas ete confirmee a temps.</summary>
    /// <param name="lienActivite">URL absolue de la page de l'activite, pour se reinscrire.</param>
    public static string ConfirmationExpiree(
        string prenom, string titre, DateTime? debut, string? lieu, string lienActivite)
    {
        var nom = WebUtility.HtmlEncode(prenom);
        var activite = WebUtility.HtmlEncode(titre);
        var url = WebUtility.HtmlEncode(lienActivite);

        return Gabarit($$"""
            <p>Bonjour {{nom}},</p>
            <p>Votre inscription à l'activité <strong>{{activite}}</strong> n'a pas été confirmée à temps.
               La place qui vous était réservée a été libérée pour une autre personne.</p>
            {{TableauActivite(debut, lieu)}}
            <p>Toujours intéressé(e) ? Vous pouvez vous inscrire de nouveau, s'il reste des places,
               ou rejoindre la liste d'attente :</p>
            <p style="text-align:center;margin:16px 0 32px;">
              <a href="{{url}}" style="background:#0076D5;color:#fff;padding:12px 24px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;">
                Voir l'activité
              </a>
            </p>
            """);
    }

    public static string SujetAnnulation(string titre) =>
        $"Inscription annulée : {titre}";

    /// <summary>Accuse de reception envoye quand le citoyen annule son inscription.</summary>
    /// <param name="lienActivite">URL absolue de la page de l'activite, pour se reinscrire.</param>
    public static string Annulation(
        string prenom, string titre, DateTime? debut, string? lieu, string lienActivite)
    {
        var nom = WebUtility.HtmlEncode(prenom);
        var activite = WebUtility.HtmlEncode(titre);
        var url = WebUtility.HtmlEncode(lienActivite);

        return Gabarit($$"""
            <p>Bonjour {{nom}},</p>
            <p>Votre inscription à l'activité <strong>{{activite}}</strong> est bien annulée.
               Merci de nous avoir prévenus : votre place a été offerte à une autre personne.</p>
            {{TableauActivite(debut, lieu)}}
            <p>Vous changez d'idée ? Vous pouvez vous inscrire de nouveau, s'il reste des places :</p>
            <p style="text-align:center;margin:16px 0 32px;">
              <a href="{{url}}" style="background:#0076D5;color:#fff;padding:12px 24px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;">
                Voir l'activité
              </a>
            </p>
            <p style="font-size:13px;color:#666;">Vous n'avez pas demandé cette annulation ? Communiquez avec nous.</p>
            """);
    }

    /// <summary>« 1 heure », « 2 heures », « 30 minutes ».</summary>
    public static string Delai(int minutes) => minutes switch
    {
        60 => "1 heure",
        _ when minutes % 60 == 0 => $"{minutes / 60} heures",
        1 => "1 minute",
        _ => $"{minutes} minutes"
    };

    public static string SujetModification(string titre) =>
        $"Changement à l'activité : {titre}";

    /// <param name="changements">Champs modifies : libelle, ancienne et nouvelle valeur.</param>
    /// <param name="lienAnnulation">URL absolue de la page d'annulation.</param>
    public static string Modification(
        string prenom, string titre, DateTime? debut, string? lieu, string? description,
        IReadOnlyList<(string Libelle, string Avant, string Apres)> changements,
        bool descriptionModifiee, string lienAnnulation)
    {
        var nom = WebUtility.HtmlEncode(prenom);
        var activite = WebUtility.HtmlEncode(titre);

        var lignes = string.Concat(changements.Select(c => $$"""
            <tr>
              <td style="padding:4px 16px 4px 0;color:#666;vertical-align:top;">{{WebUtility.HtmlEncode(c.Libelle)}}</td>
              <td style="padding:4px 0;"><span style="color:#999;text-decoration:line-through;">{{WebUtility.HtmlEncode(c.Avant)}}</span><br><strong>{{WebUtility.HtmlEncode(c.Apres)}}</strong></td>
            </tr>
            """));

        var tableau = changements.Count == 0
            ? ""
            : $"""<table style="border-collapse:collapse;margin:16px 0;">{lignes}</table>""";

        var nouvelleDescription = descriptionModifiee && !string.IsNullOrWhiteSpace(description)
            ? $"""
              <p>La description a été mise à jour :</p>
              <p style="white-space:pre-line;border-left:3px solid #68B545;padding-left:12px;">{WebUtility.HtmlEncode(description)}</p>
              """
            : "";

        return Gabarit($$"""
            <p>Bonjour {{nom}},</p>
            <p>L'activité <strong>{{activite}}</strong> à laquelle vous êtes inscrit(e) a été modifiée. Votre place est toujours réservée.</p>
            {{tableau}}
            {{nouvelleDescription}}
            <p style="margin-top:24px;">Voici les informations à jour :</p>
            {{TableauActivite(debut, lieu)}}
            {{BoutonAnnulation(lienAnnulation, "Ces changements ne vous conviennent plus ? Libérez votre place pour quelqu'un d'autre :")}}
            """);
    }

    public const string SujetReinitialisation = "Réinitialisez votre mot de passe";

    /// <param name="lien">URL absolue de la page de reinitialisation.</param>
    public static string Reinitialisation(string identifiant, string lien, int minutes)
    {
        var nom = WebUtility.HtmlEncode(identifiant);
        var url = WebUtility.HtmlEncode(lien);

        return Gabarit($$"""
            <p>Bonjour {{nom}},</p>
            <p>Nous avons reçu une demande pour changer le mot de passe de votre compte. Cliquez sur le bouton ci-dessous pour en choisir un nouveau.</p>
            <p style="text-align:center;margin:32px 0;">
              <a href="{{url}}" style="background:#68B545;color:#fff;padding:14px 28px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;">
                Choisir un nouveau mot de passe
              </a>
            </p>
            <p style="font-size:13px;color:#666;">Si le bouton ne fonctionne pas, copiez ce lien dans votre navigateur :<br>
              <a href="{{url}}">{{url}}</a>
            </p>
            <p style="font-size:13px;color:#666;">Ce lien expire dans {{minutes}} minutes et ne peut servir qu'une seule fois.</p>
            <p style="font-size:13px;color:#666;">Si vous n'avez rien demandé, ignorez ce message : votre mot de passe actuel reste valide.</p>
            """);
    }

    private static string TableauActivite(DateTime? debut, string? lieu)
    {
        var date = WebUtility.HtmlEncode(DateHeure(debut));
        var endroit = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(lieu) ? "À confirmer" : lieu);

        return $$"""
            <table style="border-collapse:collapse;margin:16px 0;">
              <tr><td style="padding:4px 16px 4px 0;color:#666;">Quand</td><td style="padding:4px 0;">{{date}}</td></tr>
              <tr><td style="padding:4px 16px 4px 0;color:#666;">Lieu</td><td style="padding:4px 0;">{{endroit}}</td></tr>
            </table>
            """;
    }

    private static string BoutonAnnulation(string lienAnnulation, string invitation)
    {
        var url = WebUtility.HtmlEncode(lienAnnulation);

        return $$"""
            <p style="margin-top:32px;">{{WebUtility.HtmlEncode(invitation)}}</p>
            <p style="text-align:center;margin:16px 0 32px;">
              <a href="{{url}}" style="background:#c0392b;color:#fff;padding:12px 24px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;">
                Annuler mon inscription
              </a>
            </p>
            <p style="font-size:13px;color:#666;">Si le bouton ne fonctionne pas, copiez ce lien dans votre navigateur :<br>
              <a href="{{url}}">{{url}}</a>
            </p>
            <p style="font-size:13px;color:#666;">Vous recevez ce courriel parce que vous vous êtes inscrit(e) à cette activité.</p>
            """;
    }

    /// <summary>Entete et cadre communs aux nouveaux courriels.</summary>
    private static string Gabarit(string contenu) => $$"""
        <!DOCTYPE html>
        <html lang="fr">
        <head><meta charset="utf-8"></head>
        <body style="margin:0;padding:24px;background:#f4f4f4;font-family:Arial,Helvetica,sans-serif;color:#222;">
          <div style="max-width:560px;margin:0 auto;background:#fff;border-radius:8px;padding:32px;">
            <h1 style="margin:0 0 16px;font-size:24px;">Activités Trois-Rivières</h1>
            {{contenu}}
          </div>
        </body>
        </html>
        """;
}
