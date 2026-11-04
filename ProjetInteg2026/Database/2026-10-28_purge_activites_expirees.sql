-- Purge quotidienne des activites passees depuis plus de 30 jours.
-- A executer une seule fois sur la base a2026_420517ri_gr2-eq2.

-- Un simple DELETE FROM activite echouait : inscription, activite_categorie,
-- activite_traduction et valeur_champ_supplementaire ont des cles etrangeres
-- vers activite sans ON DELETE CASCADE. Un seul enfant suffit a faire
-- echouer tout le DELETE, et un evenement echoue sans rien afficher.
-- On supprime donc les enfants d'abord, dans une transaction.
--
-- rappel, archive et proposition_activite n'ont pas de cle etrangere vers
-- activite : leurs lignes restent comme historique.

DROP EVENT IF EXISTS purge_activites_expirees;

DELIMITER //

CREATE EVENT purge_activites_expirees
    ON SCHEDULE EVERY 1 DAY
    STARTS '2026-09-12 03:00:00'
    ENABLE
    DO
BEGIN
    -- Calculee une seule fois : toutes les tables visent les memes activites.
    DECLARE limite DATETIME DEFAULT NOW() - INTERVAL 30 DAY;

    -- En cas d'erreur, on annule tout et on relance l'erreur pour qu'elle
    -- apparaisse dans le journal d'erreurs de MySQL.
    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    START TRANSACTION;

    DELETE FROM inscription
     WHERE id_activite IN (SELECT id FROM activite WHERE dateHeur < limite);

    DELETE FROM activite_categorie
     WHERE activiteId IN (SELECT id FROM activite WHERE dateHeur < limite);

    DELETE FROM activite_traduction
     WHERE id_activite IN (SELECT id FROM activite WHERE dateHeur < limite);

    DELETE FROM valeur_champ_supplementaire
     WHERE idActivite IN (SELECT id FROM activite WHERE dateHeur < limite);

    DELETE FROM activite
     WHERE dateHeur < limite;

    COMMIT;
END //

DELIMITER ;
