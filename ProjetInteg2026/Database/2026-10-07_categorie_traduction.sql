CREATE TABLE categorie_traduction (
    id INT PRIMARY KEY AUTO_INCREMENT,
    id_categorie INT NOT NULL,
    culture VARCHAR(10) NOT NULL,
    nom VARCHAR(255) NULL,
    CONSTRAINT fk_categorie_traduction_categorie
        FOREIGN KEY (id_categorie) REFERENCES categorie(id)
);
