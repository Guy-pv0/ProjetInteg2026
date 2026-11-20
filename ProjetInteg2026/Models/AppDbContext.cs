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

    public virtual DbSet<Archive> Archives { get; set; }

    public virtual DbSet<Categorie> Categories { get; set; }

    public virtual DbSet<Citoyen> Citoyens { get; set; }

    public virtual DbSet<Inscription> Inscriptions { get; set; }

    public virtual DbSet<ReservationPlace> ReservationsPlace { get; set; }

    public virtual DbSet<ListeAttente> ListeAttente { get; set; }

    public virtual DbSet<PropositionActivite> PropositionsActivite { get; set; }

    public virtual DbSet<Rappel> Rappels { get; set; }

    public virtual DbSet<Utilisateur> Utilisateurs { get; set; }

    public virtual DbSet<ChampSupplementaire> ChampSupplementaire { get; set; }

    public virtual DbSet<ValeurChampSupplementaire> ValeurChampSupplementaire { get; set; }

    public DbSet<ActiviteTraduction> ActiviteTraductions { get; set; }

    public DbSet<CategorieTraduction> CategorieTraductions { get; set; }

    public DbSet<ChampSupplementaireTraduction> ChampSupplementaireTraductions { get; set; }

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
                .HasColumnType("DateTime")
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

            entity.HasMany(e => e.ValeursChampSupplementaire)
                .WithOne(v => v.Activite)
                .HasForeignKey(v => v.IdActivite)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.Categories)
                .WithMany(e => e.Activites)
                .UsingEntity<Dictionary<string, object>>(
                    "activite_categorie",
                    right => right.HasOne<Categorie>()
                        .WithMany()
                        .HasForeignKey("categorieId")
                        .HasConstraintName("activite_categorie_ibfk_2"),
                    left => left.HasOne<Activite>()
                        .WithMany()
                        .HasForeignKey("activiteId")
                        .HasConstraintName("activite_categorie_ibfk_1"),
                    join =>
                    {
                        join.HasKey("activiteId", "categorieId");
                        join.ToTable("activite_categorie");
                    });
        });

        modelBuilder.Entity<Archive>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("archive");

            entity.HasIndex(e => e.DateAction, "dateAction");

            entity.HasIndex(e => new { e.TypeEntite, e.IdEntite }, "entite");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.DateAction)
                .HasColumnType("datetime")
                .HasColumnName("dateAction");
            entity.Property(e => e.IdUtilisateur).HasColumnName("idUtilisateur");
            entity.Property(e => e.Identifiant)
                .HasMaxLength(32)
                .HasColumnName("identifiant");
            entity.Property(e => e.Action)
                .HasMaxLength(32)
                .HasColumnName("action");
            entity.Property(e => e.TypeEntite)
                .HasMaxLength(32)
                .HasColumnName("typeEntite");
            entity.Property(e => e.IdEntite).HasColumnName("idEntite");
            entity.Property(e => e.Details)
                .HasColumnType("text")
                .HasColumnName("details");
        });

        modelBuilder.Entity<Categorie>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("categorie");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Nom)
                .HasMaxLength(64)
                .HasColumnName("nom");
        });

        modelBuilder.Entity<CategorieTraduction>(entity =>
        {
            entity.ToTable("categorie_traduction");
            entity.HasKey(t => t.Id);

            entity.Property(t => t.Id).HasColumnName("id");
            entity.Property(t => t.IdCategorie).HasColumnName("id_categorie");
            entity.Property(t => t.Culture)
                .HasMaxLength(10)
                .HasColumnName("culture");
            entity.Property(t => t.Nom)
                .HasMaxLength(255)
                .HasColumnName("nom");

            entity.HasOne<Categorie>()
                .WithMany(c => c.Traductions)
                .HasForeignKey(t => t.IdCategorie)
                .HasConstraintName("fk_categorie_traduction_categorie");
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

        modelBuilder.Entity<Inscription>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("inscription");

            entity.HasIndex(e => e.IdActivite, "id_activite");

            entity.HasIndex(e => e.IdCitoyen, "id_citoyen");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.DateInscription)
                .HasColumnType("datetime")
                .HasColumnName("dateInscription");
            entity.Property(e => e.IdActivite).HasColumnName("id_activite");
            entity.Property(e => e.IdCitoyen).HasColumnName("id_citoyen");
            entity.Property(e => e.Statut)
                .HasColumnType("text")
                .HasColumnName("statut");
            entity.Property(e => e.DateExpirationConfirmation)
                .HasColumnType("datetime")
                .HasColumnName("dateExpirationConfirmation");

            entity.HasOne(d => d.IdActiviteNavigation).WithMany(p => p.Inscriptions)
                .HasForeignKey(d => d.IdActivite)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("inscription_ibfk_1");

            entity.HasOne(d => d.IdCitoyenNavigation).WithMany(p => p.Inscriptions)
                .HasForeignKey(d => d.IdCitoyen)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("inscription_ibfk_2");

        });

        modelBuilder.Entity<ReservationPlace>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("reservation_place");

            entity.HasIndex(e => e.Jeton, "jeton").IsUnique();

            entity.HasIndex(e => new { e.IdActivite, e.DateExpiration }, "activite_expiration");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.IdActivite).HasColumnName("idActivite");
            entity.Property(e => e.Jeton)
                .HasMaxLength(64)
                .HasColumnName("jeton");
            entity.Property(e => e.DateCreation)
                .HasColumnType("datetime")
                .HasColumnName("dateCreation");
            entity.Property(e => e.DateExpiration)
                .HasColumnType("datetime")
                .HasColumnName("dateExpiration");

            entity.HasOne<Activite>()
                .WithMany()
                .HasForeignKey(e => e.IdActivite)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("reservation_place_ibfk_1");
        });

        modelBuilder.Entity<ListeAttente>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("liste_attente");

            entity.HasIndex(e => new { e.IdActivite, e.IdCitoyen }, "activite_citoyen").IsUnique();

            entity.HasIndex(e => new { e.IdActivite, e.DateDemande, e.Id }, "activite_ordre");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.IdActivite).HasColumnName("idActivite");
            entity.Property(e => e.IdCitoyen).HasColumnName("idCitoyen");
            entity.Property(e => e.DateDemande)
                .HasColumnType("datetime(6)")
                .HasColumnName("dateDemande");

            entity.HasOne(d => d.IdActiviteNavigation).WithMany()
                .HasForeignKey(d => d.IdActivite)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("liste_attente_ibfk_1");

            entity.HasOne(d => d.IdCitoyenNavigation).WithMany()
                .HasForeignKey(d => d.IdCitoyen)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("liste_attente_ibfk_2");
        });

        modelBuilder.Entity<PropositionActivite>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("proposition_activite");

            entity.HasIndex(e => new { e.Statut, e.DateSoumission }, "statut");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Titre)
                .HasMaxLength(520)
                .HasColumnName("titre");
            entity.Property(e => e.Description)
                .HasMaxLength(1028)
                .HasColumnName("description");
            entity.Property(e => e.DateHeur)
                .HasColumnType("datetime")
                .HasColumnName("dateHeur");
            entity.Property(e => e.Lieu)
                .HasMaxLength(32)
                .HasColumnName("lieu");
            entity.Property(e => e.CapaciteMax).HasColumnName("capaciteMax");
            entity.Property(e => e.ImageRef)
                .HasMaxLength(1028)
                .HasColumnName("imageRef");
            entity.Property(e => e.NomProposeur)
                .HasMaxLength(64)
                .HasColumnName("nomProposeur");
            entity.Property(e => e.PrenomProposeur)
                .HasMaxLength(64)
                .HasColumnName("prenomProposeur")
                // Older proposals have no first name; the form still requires it via DataAnnotations.
                .IsRequired(false);
            entity.Property(e => e.CourrielProposeur)
                .HasMaxLength(255)
                .HasColumnName("courrielProposeur");
            entity.Property(e => e.TelephoneProposeur)
                .HasMaxLength(12)
                .HasColumnName("telephoneProposeur");
            entity.Property(e => e.IdUtilisateur).HasColumnName("idUtilisateur");
            entity.Property(e => e.Statut)
                .HasMaxLength(16)
                .HasColumnName("statut");
            entity.Property(e => e.DateSoumission)
                .HasColumnType("datetime")
                .HasColumnName("dateSoumission");
            entity.Property(e => e.DateTraitement)
                .HasColumnType("datetime")
                .HasColumnName("dateTraitement");
            entity.Property(e => e.IdActiviteCreee).HasColumnName("idActiviteCreee");
        });

        modelBuilder.Entity<Rappel>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("rappel");

            entity.HasIndex(e => new { e.IdInscription, e.TypeRappel }, "inscription_type").IsUnique();

            entity.HasIndex(e => e.JetonAnnulation, "jetonAnnulation").IsUnique();

            entity.HasIndex(e => new { e.Courriel, e.DateEnvoi }, "courriel_envoi");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.IdInscription).HasColumnName("idInscription");
            entity.Property(e => e.IdActivite).HasColumnName("idActivite");
            entity.Property(e => e.Courriel)
                .HasMaxLength(100)
                .HasColumnName("courriel");
            entity.Property(e => e.TypeRappel)
                .HasMaxLength(16)
                .HasColumnName("typeRappel");
            entity.Property(e => e.Statut)
                .HasMaxLength(16)
                .HasColumnName("statut");
            entity.Property(e => e.Tentatives).HasColumnName("tentatives");
            entity.Property(e => e.JetonAnnulation)
                .HasMaxLength(64)
                .HasColumnName("jetonAnnulation");
            entity.Property(e => e.DateCreation)
                .HasColumnType("datetime")
                .HasColumnName("dateCreation");
            entity.Property(e => e.DateDerniereTentative)
                .HasColumnType("datetime")
                .HasColumnName("dateDerniereTentative");
            entity.Property(e => e.DateEnvoi)
                .HasColumnType("datetime")
                .HasColumnName("dateEnvoi");
            entity.Property(e => e.Erreur)
                .HasColumnType("text")
                .HasColumnName("erreur");
        });

        modelBuilder.Entity<Utilisateur>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("utilisateur");

            entity.HasIndex(e => e.Identifiant, "identifiant").IsUnique();

            // MySQL autorise plusieurs NULL dans un index unique : les comptes
            // sans courriel (crees avant cette fonctionnalite) restent valides.
            entity.HasIndex(e => e.Courriel, "courriel").IsUnique();

            entity.HasIndex(e => e.JetonValidation, "jetonValidation");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Identifiant)
                .HasMaxLength(32)
                .HasColumnName("identifiant");
            entity.Property(e => e.MotDePasse)
                .HasMaxLength(255)
                .HasColumnName("motDePasse");
            entity.Property(e => e.Role)
                .HasColumnType("enum('admin','citoyen','moderateur','gestionnaire')")
                .HasDefaultValue("admin")
                .HasColumnName("role");
            entity.Property(e => e.Courriel)
                .HasMaxLength(255)
                .HasColumnName("courriel");
            entity.Property(e => e.Telephone)
                .HasMaxLength(16)
                .HasColumnName("telephone");
            entity.Property(e => e.EstValide)
                .HasColumnName("estValide");
            // Database/2026-11-20_bannissement_utilisateur.sql
            entity.Property(e => e.EstBanni)
                .HasColumnName("estBanni");
            entity.Property(e => e.RaisonBannissement)
                .HasMaxLength(500)
                .HasColumnName("raisonBannissement");
            entity.Property(e => e.DateBannissement)
                .HasColumnType("datetime")
                .HasColumnName("dateBannissement");
            entity.Property(e => e.JetonValidation)
                .HasMaxLength(128)
                .HasColumnName("jetonValidation");
            entity.Property(e => e.JetonExpiration)
                .HasColumnType("datetime")
                .HasColumnName("jetonExpiration");
        });

        modelBuilder.Entity<ChampSupplementaire>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");
            entity.ToTable("champ_supplementaire");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Nom).HasMaxLength(100).HasColumnName("nom");
            entity.Property(e => e.TypeChamp).HasMaxLength(50).HasColumnName("typeChamp");
            entity.Property(e => e.Ordre).HasColumnName("ordre");
            entity.Property(e => e.EstActif).HasColumnName("estActif");
        });

        modelBuilder.Entity<ChampSupplementaireTraduction>(entity =>
        {
            entity.ToTable("champ_supplementaire_traduction");
            entity.HasKey(t => t.Id);

            entity.Property(t => t.Id).HasColumnName("id");
            entity.Property(t => t.IdChampSupplementaire).HasColumnName("id_champ_supplementaire");
            entity.Property(t => t.Culture)
                .HasMaxLength(10)
                .HasColumnName("culture");
            entity.Property(t => t.Nom)
                .HasMaxLength(255)
                .HasColumnName("nom");

            entity.HasOne<ChampSupplementaire>()
                .WithMany(c => c.Traductions)
                .HasForeignKey(t => t.IdChampSupplementaire)
                .HasConstraintName("fk_champ_supplementaire_traduction_champ_supplementaire");
        });

        modelBuilder.Entity<ValeurChampSupplementaire>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");
            entity.ToTable("valeur_champ_supplementaire");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.IdActivite).HasColumnName("idActivite");
            entity.Property(e => e.IdChampSupplementaire).HasColumnName("idChampSupplementaire");
            entity.Property(e => e.ValeurTexte).HasColumnType("text").HasColumnName("valeurTexte");
            entity.Property(e => e.ValeurNombre).HasColumnType("decimal(18,2)").HasColumnName("valeurNombre");
            entity.Property(e => e.ValeurDate).HasColumnType("datetime").HasColumnName("valeurDate");
            entity.Property(e => e.ValeurBool).HasColumnName("valeurBool");

            entity.HasOne(d => d.ChampSupplementaire)
                .WithMany()
                .HasForeignKey(d => d.IdChampSupplementaire)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ActiviteTraduction>(entity =>
            {
                entity.ToTable("activite_traduction");
                entity.HasKey(t => t.Id);

                entity.Property(t => t.Id).HasColumnName("id");
                entity.Property(t => t.IdActivite).HasColumnName("id_activite");
                entity.Property(t => t.Culture)
                    .HasMaxLength(10)
                    .HasColumnName("culture");
                entity.Property(t => t.Titre)
                    .HasMaxLength(255)
                    .HasColumnName("titre");
                entity.Property(t => t.Description)
                    .HasColumnType("text")
                    .HasColumnName("description");

                entity.HasOne<Activite>()
                    .WithMany(a => a.Traductions)
                    .HasForeignKey(t => t.IdActivite)
                    .HasConstraintName("fk_activite_traduction_activite");
            });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
