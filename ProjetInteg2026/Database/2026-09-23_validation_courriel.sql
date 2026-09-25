-- Validation du courriel a la creation de compte.
-- A executer une seule fois sur la base a2026_420517ri_gr2-eq2.

ALTER TABLE utilisateur
    ADD COLUMN courriel        VARCHAR(255) NULL     AFTER identifiant,
    ADD COLUMN estValide       TINYINT(1)   NOT NULL DEFAULT 0 AFTER role,
    ADD COLUMN jetonValidation VARCHAR(128) NULL     AFTER estValide,
    ADD COLUMN jetonExpiration DATETIME     NULL     AFTER jetonValidation;

-- Les comptes qui existaient avant cette fonctionnalite n'ont pas de courriel
-- a confirmer : on les considere valides pour ne pas bloquer les admins.
UPDATE utilisateur SET estValide = 1;

-- MySQL autorise plusieurs NULL dans un index UNIQUE : les anciens comptes
-- sans courriel cohabitent sans probleme.
ALTER TABLE utilisateur
    ADD UNIQUE INDEX courriel (courriel),
    ADD INDEX jetonValidation (jetonValidation);
