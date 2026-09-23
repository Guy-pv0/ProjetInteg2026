using System;
using System.Collections.Generic;

namespace ProjetInteg2026.Models;


public class Utilisateur
{
    public int Id { get; set; }
    public string Identifiant { get; set; } = "";
    public string MotDePasse { get; set; } = "";
    public string Role { get; set; } = "admin";
}

