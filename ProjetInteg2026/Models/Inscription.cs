using System;
using System.Collections.Generic;

namespace ProjetInteg2026.Models;

public partial class Inscription
{
    public const string Confirmee = "Confirmee";
    public const string Completee = "Completee";

    public int Id { get; set; }

    public int IdActivite { get; set; }

    public int IdCitoyen { get; set; }

    public DateTime? DateInscription { get; set; }

    public string Statut { get; set; } = null!;

    public virtual Activite IdActiviteNavigation { get; set; } = null!;

    public virtual Citoyen IdCitoyenNavigation { get; set; } = null!;

}
