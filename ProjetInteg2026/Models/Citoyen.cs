using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ProjetInteg2026.Models;

public partial class Citoyen
{
    
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(20, ErrorMessage = "Le nom ne peut pas dépasser 20 caractères.")]
    public string? Nom { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(20, ErrorMessage = "Le nom ne peut pas dépasser 20 caractères.")]
    public string? Prenom { get; set; }
    
    [Required(ErrorMessage = "L'adresse courriel est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'adresse courriel n'est pas valide.")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Le numéro de téléphone est obligatoire.")]
    [Phone(ErrorMessage = "Le numéro de téléphone n'est pas valide.")]
    public string? Telephone { get; set; }

    public virtual ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();
    public string? Telephone { get; set; }

    public virtual ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();
}
