-- Ajoute le telephone de contact sans modifier les propositions existantes.
ALTER TABLE proposition_activite
    ADD COLUMN telephoneProposeur VARCHAR(12) NULL AFTER courrielProposeur;