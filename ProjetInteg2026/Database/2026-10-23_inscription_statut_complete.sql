-- Autorise le statut Completee tout en conservant les valeurs deja permises.
-- A executer une seule fois sur la base du projet.

SET @clause_actuelle = (
    SELECT CHECK_CLAUSE
    FROM information_schema.CHECK_CONSTRAINTS
    WHERE CONSTRAINT_SCHEMA = DATABASE()
      AND CONSTRAINT_NAME = 'inscription_chk_1'
);

SET @clause_completee = CONCAT(
    '(',
    @clause_actuelle,
    ') OR (`statut` = ''Completee'')'
);

SET @sql_modification = CONCAT(
    'ALTER TABLE `inscription` DROP CHECK `inscription_chk_1`, ',
    'ADD CONSTRAINT `inscription_chk_1` CHECK ',
    @clause_completee
);

PREPARE modifier_contrainte FROM @sql_modification;
EXECUTE modifier_contrainte;
DEALLOCATE PREPARE modifier_contrainte;
