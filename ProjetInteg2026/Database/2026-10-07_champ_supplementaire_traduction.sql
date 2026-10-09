CREATE TABLE champ_supplementaire_traduction (
    id INT PRIMARY KEY AUTO_INCREMENT,
    id_champ_supplementaire INT NOT NULL,
    culture VARCHAR(10) NOT NULL,
    nom VARCHAR(255) NULL,
    CONSTRAINT fk_champ_supplementaire_traduction_champ_supplementaire
        FOREIGN KEY (id_champ_supplementaire) REFERENCES champ_supplementaire(id)
);
