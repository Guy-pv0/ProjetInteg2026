-- Trois niveaux de droit pour le personnel : admin > moderateur > gestionnaire.
-- Les comptes existants gardent leur role. A executer une seule fois sur la base du projet.

ALTER TABLE utilisateur
    MODIFY COLUMN role ENUM('admin', 'moderateur', 'gestionnaire', 'citoyen') NOT NULL DEFAULT 'admin';
