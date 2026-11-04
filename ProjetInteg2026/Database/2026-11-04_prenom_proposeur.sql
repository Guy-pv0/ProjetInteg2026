-- Ajoute le prenom des proposeurs sans modifier les propositions existantes.
ALTER TABLE proposition_activite
    ADD COLUMN prenomProposeur VARCHAR(64) NULL AFTER nomProposeur;