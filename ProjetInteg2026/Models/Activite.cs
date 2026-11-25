using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;


namespace ProjetInteg2026.Models;

public partial class Activite
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le titre est obligatoire.")]    
    public string? Titre { get; set; }
    [Required(ErrorMessage = "La description est obligatoire.")]    
    public string? Description { get; set; }
    [Required(ErrorMessage = "L'heure et la date sont obligatoire.")]   
    public DateTime? DateHeur { get; set; }
    [Required(ErrorMessage = "Le lieu sont obligatoire.")]   
    public string? Lieu { get; set; }
    [Required(ErrorMessage = "La capacité maximum de l'activité est obligatoire.")]    
    public int? CapaciteMax { get; set; }
    [Required(ErrorMessage = "L'image de référence est obligatoire")]
    [ImageReference(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.ActivityImageInvalid))]
    public string? ImageRef { get; set; }

    public virtual ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();
    public virtual ICollection<ValeurChampSupplementaire> ValeursChampSupplementaire { get; set; } = new List<ValeurChampSupplementaire>();
    public virtual ICollection<Categorie> Categories { get; set; } = new List<Categorie>();
    public virtual ICollection<ActiviteTraduction> Traductions { get; set; } = new List<ActiviteTraduction>();
}
