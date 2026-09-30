-- Journal des actions des administrateurs (creation, modification, suppression).
-- A executer une seule fois sur la base a2026_420517ri_gr2-eq2.

-- Pas de cle etrangere vers utilisateur ni activite : l'archive doit garder
-- la trace d'une action meme apres la suppression du compte ou de l'activite.
-- L'identifiant est copie pour la meme raison.
CREATE TABLE archive (
    id            INT          NOT NULL AUTO_INCREMENT,
    dateAction    DATETIME     NOT NULL,
    idUtilisateur INT          NULL,
    identifiant   VARCHAR(32)  NULL,
    action        VARCHAR(32)  NOT NULL,
    typeEntite    VARCHAR(32)  NOT NULL,
    idEntite      INT          NULL,
    details       TEXT         NULL,
    PRIMARY KEY (id),
    INDEX dateAction (dateAction),
    INDEX entite (typeEntite, idEntite)
);
