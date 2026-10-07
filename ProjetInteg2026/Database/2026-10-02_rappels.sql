-- Rappels automatiques avant les activites (registre des livraisons).
-- A executer une seule fois sur la base a2026_420517ri_gr2-eq2.

-- Une ligne par rappel prevu : l'index UNIQUE (idInscription, typeRappel)
-- garantit qu'un meme rappel n'est jamais envoye deux fois, meme si
-- plusieurs postes de l'equipe font tourner l'application en meme temps.
--
-- Pas de cle etrangere vers inscription : comme pour l'archive, le registre
-- garde la trace des envois meme apres l'annulation de l'inscription.
-- Le courriel est copie pour la meme raison et sert a la limite quotidienne.
CREATE TABLE rappel (
    id                    INT          NOT NULL AUTO_INCREMENT,
    idInscription         INT          NOT NULL,
    idActivite            INT          NOT NULL,
    courriel              VARCHAR(100) NOT NULL,
    typeRappel            VARCHAR(16)  NOT NULL,
    statut                VARCHAR(16)  NOT NULL,
    tentatives            INT          NOT NULL DEFAULT 0,
    jetonAnnulation       VARCHAR(64)  NOT NULL,
    dateCreation          DATETIME     NOT NULL,
    dateDerniereTentative DATETIME     NOT NULL,
    dateEnvoi             DATETIME     NULL,
    erreur                TEXT         NULL,
    PRIMARY KEY (id),
    UNIQUE INDEX inscription_type (idInscription, typeRappel),
    UNIQUE INDEX jetonAnnulation (jetonAnnulation),
    INDEX courriel_envoi (courriel, dateEnvoi)
);
