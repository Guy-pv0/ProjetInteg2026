-- Bannissement des comptes par un admin (page Admin > Utilisateurs).
-- Seul le compte est bloque : aucune adresse IP n'est conservee.
-- A executer sur la base a2026_420517ri_gr2-eq2. Peut etre relance sans danger.
--
-- IMPORTANT : sans ces colonnes, l'application ne peut plus lire la table
-- utilisateur (connexion impossible). Executer avant de lancer cette version.

SET @sql = IF(
    (SELECT COUNT(*) FROM information_schema.COLUMNS
     WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'utilisateur' AND COLUMN_NAME = 'estBanni') = 0,
    'ALTER TABLE utilisateur ADD COLUMN estBanni TINYINT(1) NOT NULL DEFAULT 0',
    'DO 0'
);
PREPARE etape FROM @sql;
EXECUTE etape;
DEALLOCATE PREPARE etape;

SET @sql = IF(
    (SELECT COUNT(*) FROM information_schema.COLUMNS
     WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'utilisateur' AND COLUMN_NAME = 'raisonBannissement') = 0,
    'ALTER TABLE utilisateur ADD COLUMN raisonBannissement VARCHAR(500) NULL',
    'DO 0'
);
PREPARE etape FROM @sql;
EXECUTE etape;
DEALLOCATE PREPARE etape;

SET @sql = IF(
    (SELECT COUNT(*) FROM information_schema.COLUMNS
     WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'utilisateur' AND COLUMN_NAME = 'dateBannissement') = 0,
    'ALTER TABLE utilisateur ADD COLUMN dateBannissement DATETIME NULL',
    'DO 0'
);
PREPARE etape FROM @sql;
EXECUTE etape;
DEALLOCATE PREPARE etape;
