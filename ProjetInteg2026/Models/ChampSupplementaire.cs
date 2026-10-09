using System.ComponentModel.DataAnnotations;

namespace ProjetInteg2026.Models;

public class ChampSupplementaire
{
    public int Id { get; set; }

    [Required]
    public string Nom { get; set; } = string.Empty;

    [Required]
    public string TypeChamp { get; set; } = "text";

    public int Ordre { get; set; }

    public bool EstActif { get; set; } = true;

    public virtual ICollection<ChampSupplementaireTraduction> Traductions { get; set; } = new List<ChampSupplementaireTraduction>();
}