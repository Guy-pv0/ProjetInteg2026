namespace ProjetInteg2026.Services;

/// <summary>
/// Section « Courriel » de appsettings.json. Le mot de passe SMTP ne doit pas
/// etre commite : utiliser « dotnet user-secrets » ou une variable
/// d'environnement (Courriel__MotDePasse).
/// </summary>
public class OptionsCourriel
{
    /// <summary>Serveur SMTP. Vide = mode developpement (aucun envoi reel).</summary>
    public string? Hote { get; set; }

    public int Port { get; set; } = 587;

    public bool Ssl { get; set; } = true;

    public string? Utilisateur { get; set; }

    public string? MotDePasse { get; set; }

    /// <summary>
    /// Adresse « De : ». Vide = l'adresse du compte SMTP (obligatoire avec
    /// Gmail, qui refuse d'envoyer au nom d'un autre domaine).
    /// </summary>
    public string? Expediteur { get; set; }

    public string NomExpediteur { get; set; } = "Activites Trois-Rivieres";

    /// <summary>Ou deposer les courriels quand aucun serveur SMTP n'est configure.</summary>
    public string DossierDeveloppement { get; set; } = "courriels-dev";

    /// <summary>Duree de validite du lien de validation.</summary>
    public int HeuresValiditeJeton { get; set; } = 24;

    /// <summary>Duree de validite du lien « mot de passe oublie ».</summary>
    public int MinutesValiditeReinitialisation { get; set; } = 60;

    public bool SmtpConfigure => !string.IsNullOrWhiteSpace(Hote);
}
