-- Propositions d'activites soumises par les citoyens (ou visiteurs non connectes).
-- A executer une seule fois sur la base a2026_420517ri_gr2-eq2.

-- Une proposition reste dans cette table tant qu'un admin ne l'a pas traitee :
-- elle n'apparait jamais sur l'accueil. A l'acceptation, une ligne est creee
-- dans activite et son id est garde dans idActiviteCreee.
--
-- Pas de cle etrangere vers utilisateur ni activite : comme l'archive, la
-- proposition garde sa trace meme si le compte ou l'activite est supprime.
CREATE TABLE proposition_activite (
    id                INT           NOT NULL AUTO_INCREMENT,
    titre             VARCHAR(520)  NOT NULL,
    description       VARCHAR(1028) NOT NULL,
    dateHeur          DATETIME      NOT NULL,
    lieu              VARCHAR(32)   NOT NULL,
    capaciteMax       INT           NOT NULL,
    imageRef          VARCHAR(1028) NULL,
    nomProposeur      VARCHAR(64)   NOT NULL,
    courrielProposeur VARCHAR(255)  NOT NULL,
    idUtilisateur     INT           NULL,
    statut            VARCHAR(16)   NOT NULL DEFAULT 'EnAttente',
    dateSoumission    DATETIME      NOT NULL,
    dateTraitement    DATETIME      NULL,
    idActiviteCreee   INT           NULL,
    PRIMARY KEY (id),
    INDEX statut (statut, dateSoumission)
);
