-- Remplace 2026-11-13_inscription_provisoire.sql et la modification de
-- contrainte de 2026-10-23_inscription_statut_complete.sql.
-- A executer sur la base a2026_420517ri_gr2-eq2. Peut etre relance sans danger.

-- Les deux anciens scripts recopiaient CHECK_CLAUSE depuis information_schema.
-- MySQL y echappe les apostrophes (\'Confirmee\'), ce qui rend le ALTER genere
-- invalide (erreur 1064) : les statuts Completee et Provisoire restaient refuses.
-- La liste complete des statuts est donc ecrite directement ici.

SET @colonne_absente = (
    SELECT COUNT(*) = 0
    FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE()
      AND TABLE_NAME = 'inscription'
      AND COLUMN_NAME = 'dateExpirationConfirmation'
);

SET @sql_colonne = IF(
    @colonne_absente,
    'ALTER TABLE inscription ADD COLUMN dateExpirationConfirmation DATETIME NULL',
    'DO 0'
);

PREPARE ajouter_colonne FROM @sql_colonne;
EXECUTE ajouter_colonne;
DEALLOCATE PREPARE ajouter_colonne;

ALTER TABLE inscription
    DROP CHECK inscription_chk_1,
    ADD CONSTRAINT inscription_chk_1
        CHECK (statut IN ('Confirmee', 'Annulee', 'Completee', 'Provisoire'));

-- Le passage de fond cherche les inscriptions provisoires expirees.
SET @index_absent = (
    SELECT COUNT(*) = 0
    FROM information_schema.STATISTICS
    WHERE TABLE_SCHEMA = DATABASE()
      AND TABLE_NAME = 'inscription'
      AND INDEX_NAME = 'expiration_confirmation'
);

SET @sql_index = IF(
    @index_absent,
    'CREATE INDEX expiration_confirmation ON inscription (dateExpirationConfirmation)',
    'DO 0'
);

PREPARE ajouter_index FROM @sql_index;
EXECUTE ajouter_index;
DEALLOCATE PREPARE ajouter_index;
