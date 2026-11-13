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

    public JetonsInscription(IDataProtectionProvider fournisseur)
    {
        _protecteur = fournisseur.CreateProtector("ProjetInteg2026.AnnulerInscription");
    }

    // Base64 « URL » : passe tel quel dans le lien du courriel.
    public string Creer(int idInscription) =>
        _protecteur.Protect(idInscription.ToString(CultureInfo.InvariantCulture));

    /// <summary>Id de l'inscription, ou null si le jeton est invalide ou falsifie.</summary>
    public int? Lire(string? jeton)
    {
        if (string.IsNullOrWhiteSpace(jeton))
            return null;

        try
        {
            return int.TryParse(_protecteur.Unprotect(jeton), CultureInfo.InvariantCulture, out var id) ? id : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
