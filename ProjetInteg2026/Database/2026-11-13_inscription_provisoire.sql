-- Inscription provisoire en attente de confirmation par courriel.
-- A executer une seule fois sur la base a2026_420517ri_gr2-eq2.

-- Un citoyen qui s'inscrit sans etre connecte (ou qui obtient une place
-- depuis la liste d'attente sans compte valide) recoit un courriel avec un
-- lien de confirmation. En attendant, son inscription est « Provisoire » :
-- elle garde la place pendant Reservations:MinutesConfirmation minutes.
-- Passe ce delai, elle est supprimee et la place va a la liste d'attente.

ALTER TABLE inscription
    ADD COLUMN dateExpirationConfirmation DATETIME NULL;

-- Autorise le statut Provisoire en conservant les valeurs deja permises
-- (meme technique que 2026-10-23_inscription_statut_complete.sql).
SET @clause_actuelle = (
    SELECT CHECK_CLAUSE
    FROM information_schema.CHECK_CONSTRAINTS
    WHERE CONSTRAINT_SCHEMA = DATABASE()
      AND CONSTRAINT_NAME = 'inscription_chk_1'
);

SET @clause_provisoire = CONCAT(
    '(',
    @clause_actuelle,
    ') OR (`statut` = ''Provisoire'')'
);

SET @sql_modification = CONCAT(
    'ALTER TABLE `inscription` DROP CHECK `inscription_chk_1`, ',
    'ADD CONSTRAINT `inscription_chk_1` CHECK ',
    @clause_provisoire
);

PREPARE modifier_contrainte FROM @sql_modification;
EXECUTE modifier_contrainte;
DEALLOCATE PREPARE modifier_contrainte;

-- Le passage de fond cherche les inscriptions provisoires expirees.
CREATE INDEX expiration_confirmation ON inscription (dateExpirationConfirmation);
