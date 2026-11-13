using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace ProjetInteg2026.Services;

/// <summary>
/// Jeton du lien « Annuler mon inscription » des courriels de confirmation
/// et de modification. C'est l'id de l'inscription chiffre et signe : rien a
/// stocker en base, et le lien ne sert plus a rien des que l'inscription est
/// supprimee.
/// </summary>
public class JetonsInscription
{
    private readonly IDataProtector _protecteur;

    // Autre « purpose » : un lien d'annulation ne peut pas servir a confirmer, et inversement.
    private readonly IDataProtector _protecteurConfirmation;

    public JetonsInscription(IDataProtectionProvider fournisseur)
    {
        _protecteur = fournisseur.CreateProtector("ProjetInteg2026.AnnulerInscription");
        _protecteurConfirmation = fournisseur.CreateProtector("ProjetInteg2026.ConfirmerInscription");
    }

    // Base64 « URL » : passe tel quel dans le lien du courriel.
    public string Creer(int idInscription) => Proteger(_protecteur, idInscription);

    /// <summary>Id de l'inscription, ou null si le jeton est invalide ou falsifie.</summary>
    public int? Lire(string? jeton) => Lire(_protecteur, jeton);

    /// <summary>
    /// Jeton du lien « Confirmer mon inscription ». Le delai est verifie en
    /// base (DateExpirationConfirmation), pas dans le jeton.
    /// </summary>
    public string CreerConfirmation(int idInscription) => Proteger(_protecteurConfirmation, idInscription);

    public int? LireConfirmation(string? jeton) => Lire(_protecteurConfirmation, jeton);

    private static string Proteger(IDataProtector protecteur, int idInscription) =>
        protecteur.Protect(idInscription.ToString(CultureInfo.InvariantCulture));

    private static int? Lire(IDataProtector protecteur, string? jeton)
    {
        if (string.IsNullOrWhiteSpace(jeton))
            return null;

        try
        {
            return int.TryParse(protecteur.Unprotect(jeton), CultureInfo.InvariantCulture, out var id) ? id : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
