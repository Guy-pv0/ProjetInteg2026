using System;
using System.Collections.Generic;

namespace ProjetInteg2026.Models;

public partial class Citoyen
{
    public int Id { get; set; }

    public string? Nom { get; set; }

    public string? Prenom { get; set; }

    public string? Email { get; set; }

    public string? Telephone { get; set; }

    public virtual ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();
}
