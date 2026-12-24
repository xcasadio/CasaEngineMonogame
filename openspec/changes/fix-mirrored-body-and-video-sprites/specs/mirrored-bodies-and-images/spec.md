## ADDED Requirements

### Requirement: Corps en miroir d'un sprite animé
Les volumes d'un sprite animé dont l'échelle est négative sur X ou Y SHALL être en miroir comme son image, avec une taille égale à la valeur absolue de l'échelle, sans exception.

#### Scenario: Miroir posé en jeu
- **WHEN** un sprite animé passe à une échelle X négative puis revient
- **THEN** ses volumes passent en miroir puis reviennent, sans nouveau corps au retour

### Requirement: Corps en miroir d'un composant de collision
Un composant de collision à échelle propre négative SHALL avoir le corps de sa fixture mise en miroir, avec une taille égale à la valeur absolue de l'échelle.

#### Scenario: Échelle X négative
- **WHEN** un composant à échelle X négative entre dans le monde
- **THEN** la position et l'angle de sa fixture sont en miroir

### Requirement: Taille nulle sans exception
Un sprite animé, un composant de collision ou une carte de tuiles dont un axe de l'échelle est nul SHALL ne lever aucune exception et ne créer aucun corps jusqu'à ce que les trois axes soient non nuls.

#### Scenario: Créé à échelle nulle puis agrandi
- **WHEN** l'objet entre dans le monde à échelle nulle puis reçoit une échelle non nulle
- **THEN** il n'a aucun corps avant et les a après la mise à jour suivante

### Requirement: Sprite vidéo en miroir dessiné
Un sprite vidéo dont `Scale.X * Scale.Y` est négatif SHALL être dessiné.

#### Scenario: Échelle X négative
- **WHEN** un sprite vidéo porte une échelle X négative
- **THEN** son image est visible, en miroir

### Requirement: Partie tournée en miroir
L'image d'une animation composée sous un seul miroir SHALL être l'image en miroir de l'image ordinaire, parties tournées comprises.

#### Scenario: Partie tournée et échelle X négative
- **WHEN** une animation dont une partie est tournée est dessinée avec une échelle X négative
- **THEN** l'image est le miroir horizontal de l'image ordinaire
