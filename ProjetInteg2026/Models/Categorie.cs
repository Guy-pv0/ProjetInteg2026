using System.Collections.Generic;

namespace ProjetInteg2026.Models;

public partial class Categorie
{
    public int Id { get; set; }

    public string? Nom { get; set; }

    public virtual ICollection<Activite> Activites { get; set; } = new List<Activite>();

    public virtual ICollection<CategorieTraduction> Traductions { get; set; } = new List<CategorieTraduction>();
}