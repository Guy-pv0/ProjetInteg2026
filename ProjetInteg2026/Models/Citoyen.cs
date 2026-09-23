using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ProjetInteg2026.Models;

public partial class Citoyen
{
    
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(30, ErrorMessage = "Le nom ne peut pas dépasser 30 caractères.")]
    public string? Nom { get; set; }

    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [StringLength(30, ErrorMessage = "Le prénom ne peut pas dépasser 30 caractères.")]
    public string? Prenom { get; set; }
    
    [Required(ErrorMessage = "L'adresse courriel est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'adresse courriel n'est pas valide.")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Le numéro de téléphone est obligatoire.")]
    [RegularExpression(
        @"^\d{3}-\d{3}-\d{4}$",
        ErrorMessage = "Le numéro de téléphone doit avoir le format 999-999-9999."
    )]    
    public string? Telephone { get; set; }

    public virtual ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();

}
