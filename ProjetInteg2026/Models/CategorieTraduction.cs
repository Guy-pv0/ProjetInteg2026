namespace ProjetInteg2026.Models;

public class CategorieTraduction
{
    public int Id { get; set; }
    public int IdCategorie { get; set; }
    public string Culture { get; set; } = "";
    public string Nom { get; set; } = "";
}
