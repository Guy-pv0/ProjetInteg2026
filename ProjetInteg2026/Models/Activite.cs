using System;
using System.Collections.Generic;

namespace ProjetInteg2026.Models;

public partial class Activite
{
    public int Id { get; set; }

        
    public string? Titre { get; set; }

    public string? Description { get; set; }

    public DateTime? DateHeur { get; set; }

    public string? Lieu { get; set; }

    public int? CapaciteMax { get; set; }

    public string? ImageRef { get; set; }

    public virtual ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();
}
