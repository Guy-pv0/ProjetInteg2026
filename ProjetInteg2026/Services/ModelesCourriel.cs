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
              <a href="{{url}}" style="background:#68B545;color:#fff;padding:14px 28px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;">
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
}
