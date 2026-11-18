-- Reservation temporaire des places et liste d'attente.
-- A executer une seule fois sur la base a2026_420517ri_gr2-eq2.

-- Quand un citoyen clique sur « S'inscrire », une place lui est gardee
-- pendant quelques minutes (Reservations:MinutesReservation) le temps de
-- remplir le formulaire. Les reservations actives comptent comme des places
-- prises : deux personnes ne peuvent pas remplir le formulaire pour la
-- derniere place en meme temps.
--
-- ON DELETE CASCADE : une reservation n'a aucun sens sans son activite, et la
-- purge des activites expirees (2026-10-28) n'a pas a connaitre cette table.
CREATE TABLE reservation_place (
    id             INT         NOT NULL AUTO_INCREMENT,
    idActivite     INT         NOT NULL,
    jeton          VARCHAR(64) NOT NULL,
    dateCreation   DATETIME    NOT NULL,
    dateExpiration DATETIME    NOT NULL,
    PRIMARY KEY (id),
    UNIQUE INDEX jeton (jeton),
    INDEX activite_expiration (idActivite, dateExpiration),
    CONSTRAINT reservation_place_ibfk_1 FOREIGN KEY (idActivite)
        REFERENCES activite (id) ON DELETE CASCADE
);

-- Liste d'attente : premier arrive, premier servi. On y entre seulement en
-- soumettant le formulaire ; l'ordre est celui de la soumission
-- (dateDemande, puis id pour departager deux demandes a la meme microseconde).
-- Quand une place se libere, la premiere personne est inscrite
-- automatiquement et sa ligne est retiree.
CREATE TABLE liste_attente (
    id          INT         NOT NULL AUTO_INCREMENT,
    idActivite  INT         NOT NULL,
    idCitoyen   INT         NOT NULL,
    dateDemande DATETIME(6) NOT NULL,
    PRIMARY KEY (id),
    UNIQUE INDEX activite_citoyen (idActivite, idCitoyen),
    INDEX activite_ordre (idActivite, dateDemande, id),
    CONSTRAINT liste_attente_ibfk_1 FOREIGN KEY (idActivite)
        REFERENCES activite (id) ON DELETE CASCADE,
    CONSTRAINT liste_attente_ibfk_2 FOREIGN KEY (idCitoyen)
        REFERENCES citoyen (id) ON DELETE CASCADE
);
