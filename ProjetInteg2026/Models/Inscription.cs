using System;
using System.Collections.Generic;

namespace ProjetInteg2026.Models;

public partial class Inscription
{
    public const string Confirmee = "Confirmee";
    public const string Completee = "Completee";

    /// <summary>
    /// Place gardee en attendant que le citoyen clique sur le lien du courriel.
    /// Compte comme une place prise ; supprimee si elle n'est pas confirmee
    /// avant DateExpirationConfirmation.
    /// </summary>
    public const string Provisoire = "Provisoire";

    public int Id { get; set; }

    public int IdActivite { get; set; }

    public int IdCitoyen { get; set; }

    public DateTime? DateInscription { get; set; }

    public string Statut { get; set; } = null!;

    /// <summary>En UTC. Seulement pour une inscription Provisoire, sinon null.</summary>
    public DateTime? DateExpirationConfirmation { get; set; }

    public virtual Activite IdActiviteNavigation { get; set; } = null!;

    public virtual Citoyen IdCitoyenNavigation { get; set; } = null!;

}
