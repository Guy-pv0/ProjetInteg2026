using System.ComponentModel.DataAnnotations;

namespace ProjetInteg2026.Models;

/// <summary>
/// Activite proposee par un citoyen ou un visiteur. Elle n'est visible que
/// des admins tant qu'elle n'a pas ete acceptee.
/// </summary>
public class PropositionActivite
{
    public const string EnAttente = "EnAttente";
    public const string Acceptee = "Acceptee";
    public const string Refusee = "Refusee";

    public int Id { get; set; }

    // Longueurs alignees sur la table activite : une proposition acceptee
    // doit pouvoir y etre copiee telle quelle.
    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalTitleRequired))]
    [StringLength(520, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalTitleLength))]
    public string? Titre { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalDescriptionRequired))]
    [StringLength(1028, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalDescriptionLength))]
    public string? Description { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalDateRequired))]
    public DateTime? DateHeur { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalLocationRequired))]
    [StringLength(32, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalLocationLength))]
    public string? Lieu { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalCapacityRequired))]
    [Range(1, 10000, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalCapacityRange))]
    public int? CapaciteMax { get; set; }

    // Facultative : une image par defaut est choisie a l'acceptation. Un champ
    // vide devient null, sinon [Url] refuserait la chaine vide.
    [StringLength(1028, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalImageInvalid))]
    [ImageReference(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalImageInvalid))]
    public string? ImageRef
    {
        get => _imageRef;
        set => _imageRef = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
    private string? _imageRef;

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalNameRequired))]
    [StringLength(64, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalNameLength))]
    public string? NomProposeur { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalNameRequired))]
    [StringLength(64, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ProposalNameLength))]
    public string? PrenomProposeur { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenEmailRequired))]
    [EmailAddress(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenEmailInvalid))]
    [StringLength(255, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenEmailInvalid))]
    public string? CourrielProposeur { get; set; }

    [RegularExpression(
        @"^\d{3}-\d{3}-\d{4}$",
        ErrorMessageResourceType = typeof(ValidationMessages),
        ErrorMessageResourceName = nameof(ValidationMessages.CitizenTelephoneFormat))]
    public string? TelephoneProposeur { get; set; }

    // Compte connecte au moment de la soumission, null pour un visiteur.
    public int? IdUtilisateur { get; set; }

    public string Statut { get; set; } = EnAttente;

    public DateTime DateSoumission { get; set; }

    public DateTime? DateTraitement { get; set; }

    public int? IdActiviteCreee { get; set; }
}
