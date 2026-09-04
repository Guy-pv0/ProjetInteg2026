using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Pomelo.EntityFrameworkCore.MySql.Scaffolding.Internal;

namespace ProjetInteg2026.Models;

public partial class AppDbContext : DbContext
{
    public AppDbContext()
    {
    }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Activite> Activites { get; set; }

    public virtual DbSet<Citoyen> Citoyens { get; set; }

    public virtual DbSet<Efmigrationshistory> Efmigrationshistories { get; set; }

    public virtual DbSet<Inscription> Inscriptions { get; set; }

    public virtual DbSet<Product> Products { get; set; }

    public virtual DbSet<Utilisateur> Utilisateurs { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseMySql("name=ConnectionStrings:Default", Microsoft.EntityFrameworkCore.ServerVersion.Parse("8.0.40-mysql"));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .UseCollation("utf8mb4_0900_ai_ci")
            .HasCharSet("utf8mb4");

        modelBuilder.Entity<Activite>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("activite");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CapaciteMax).HasColumnName("capaciteMax");
            entity.Property(e => e.DateHeur)
                .HasColumnType("text")
                .HasColumnName("dateHeur");
            entity.Property(e => e.Description)
                .HasMaxLength(1028)
                .HasColumnName("description");
            entity.Property(e => e.ImageRef)
                .HasMaxLength(1028)
                .HasColumnName("imageRef");
            entity.Property(e => e.Lieu)
                .HasMaxLength(32)
                .HasColumnName("lieu");
            entity.Property(e => e.Titre)
                .HasMaxLength(520)
                .HasColumnName("titre");
        });

        modelBuilder.Entity<Citoyen>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("citoyen");

            entity.HasIndex(e => e.Email, "email").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Email)
                .HasMaxLength(100)
                .HasColumnName("email");
            entity.Property(e => e.Nom)
                .HasMaxLength(32)
                .HasColumnName("nom");
            entity.Property(e => e.Prenom)
                .HasMaxLength(32)
                .HasColumnName("prenom");
        });

        modelBuilder.Entity<Efmigrationshistory>(entity =>
        {
            entity.HasKey(e => e.MigrationId).HasName("PRIMARY");

            entity.ToTable("__efmigrationshistory");

            entity.Property(e => e.MigrationId).HasMaxLength(150);
            entity.Property(e => e.ProductVersion).HasMaxLength(32);
        });

        modelBuilder.Entity<Inscription>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("inscription");

            entity.HasIndex(e => e.IdActivite, "id_activite");

            entity.HasIndex(e => e.IdCitoyen, "id_citoyen");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.DateInscription)
                .HasColumnType("text")
                .HasColumnName("dateInscription");
            entity.Property(e => e.IdActivite).HasColumnName("id_activite");
            entity.Property(e => e.IdCitoyen).HasColumnName("id_citoyen");
            entity.Property(e => e.Statut)
                .HasColumnType("text")
                .HasColumnName("statut");

            entity.HasOne(d => d.IdActiviteNavigation).WithMany(p => p.Inscriptions)
                .HasForeignKey(d => d.IdActivite)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("inscription_ibfk_1");

            entity.HasOne(d => d.IdCitoyenNavigation).WithMany(p => p.Inscriptions)
                .HasForeignKey(d => d.IdCitoyen)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("inscription_ibfk_2");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("products");
        });

        modelBuilder.Entity<Utilisateur>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("utilisateur");

            entity.HasIndex(e => e.Identifiant, "identifiant").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Identifiant)
                .HasMaxLength(32)
                .HasColumnName("identifiant");
            entity.Property(e => e.MotDePasse)
                .HasMaxLength(2056)
                .HasColumnName("motDePasse");
            entity.Property(e => e.Role)
                .HasMaxLength(24)
                .HasColumnName("role");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
