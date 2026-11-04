using System;
using System.Collections.Generic;

namespace ProjetInteg2026.Models;


public class Utilisateur
{
    public int Id { get; set; }
    public string Identifiant { get; set; } = "";
    public string MotDePasse { get; set; } = "";
    public string Role { get; set; } = "admin";

    // Adresse a valider. Separee de l'identifiant parce que la colonne
    // identifiant ne fait que 32 caracteres et sert aussi aux noms d'usager.
    public string? Courriel { get; set; }
    public string? Telephone { get; set; }

    // Tant que c'est faux, le compte existe mais ne peut pas se connecter.
    public bool EstValide { get; set; }

    // Jeton a usage unique envoye par courriel, efface des qu'il est utilise.
    public string? JetonValidation { get; set; }
    public DateTime? JetonExpiration { get; set; }
}
