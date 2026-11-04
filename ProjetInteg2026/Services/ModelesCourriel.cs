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
}
