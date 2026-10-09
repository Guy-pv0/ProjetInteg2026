using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ProjetInteg2026.Models;

public partial class Citoyen
{
    
    public int Id { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenNameRequired))]
    [StringLength(30, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenNameLength))]
    public string? Nom { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenFirstNameRequired))]
    [StringLength(30, ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenFirstNameLength))]
    public string? Prenom { get; set; }
    
    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenEmailRequired))]
    [EmailAddress(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenEmailInvalid))]
    public string? Email { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.CitizenTelephoneRequired))]
    [RegularExpression(
        @"^\d{3}-\d{3}-\d{4}$",
        ErrorMessageResourceType = typeof(ValidationMessages),
        ErrorMessageResourceName = nameof(ValidationMessages.CitizenTelephoneFormat)
    )]    
    public string? Telephone { get; set; }

    public virtual ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();

}
