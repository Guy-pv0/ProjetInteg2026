CREATE TABLE champ_supplementaire(
    id INT PRIMARY KEY AUTO_INCREMENT,
    nom VARCHAR(100) NOT NULL,
    typeChamp VARCHAR(50) NOT NULL,
    ordre INT NOT NULL DEFAULT 0,
    estActif BOOLEAN NOT NULL DEFAULT TRUE
);

CREATE TABLE valeur_champ_supplementaire(
    id INT PRIMARY KEY AUTO_INCREMENT,
    idActivite INT NOT NULL,
    idChampSupplementaire INT NOT NULL,
    valeurTexte TEXT NULL,
    valeurNombre DECIMAL(18, 2) NULL,
    valeurDate DATETIME NULL,
    valeurBool BOOLEAN NULL,
    FOREIGN KEY (idActivite) REFERENCES activite(id),
    FOREIGN KEY (idChampSupplementaire) REFERENCES champ_supplementaire(id)
);