namespace ProjetInteg2026.Models;

public class ValeurChampSupplementaire
{
    public int Id { get; set; }

    public int IdActivite { get; set; }

    public int IdChampSupplementaire { get; set; }

    public string? ValeurTexte { get; set; }

    public decimal? ValeurNombre { get; set; }

    public DateTime? ValeurDate { get; set; }

    public bool ValeurBool { get; set; }

    public Activite? Activite { get; set; }

    public ChampSupplementaire? ChampSupplementaire { get; set; }
}