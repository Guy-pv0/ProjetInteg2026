CREATE TABLE activite_traduction (
    id INT PRIMARY KEY AUTO_INCREMENT,
    id_activite INT NOT NULL,
    culture VARCHAR(10) NOT NULL,
    titre VARCHAR(255) NULL,
    description TEXT NULL,
    CONSTRAINT fk_activite_traduction_activite
        FOREIGN KEY (id_activite) REFERENCES activite(id)
);