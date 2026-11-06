ALTER TABLE utilisateur
    MODIFY COLUMN role ENUM('admin', 'citoyen', 'moderateur', 'gestionnaire') NOT NULL DEFAULT 'admin';