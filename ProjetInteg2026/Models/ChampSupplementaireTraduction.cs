namespace ProjetInteg2026.Models;

public class ChampSupplementaireTraduction
{
    public int Id { get; set; }
    public int IdChampSupplementaire { get; set; }
    public string Culture { get; set; } = "";
    public string Nom { get; set; } = "";
}
