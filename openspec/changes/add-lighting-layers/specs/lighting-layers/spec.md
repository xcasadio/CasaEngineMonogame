## ADDED Requirements

### Requirement: Couches d'éclairage

Une lumière et un modèle, statique ou à squelette, SHALL avoir chacun un masque de couches d'éclairage. Une lumière SHALL éclairer un modèle seulement quand leurs masques ont au moins une couche commune. Le masque par défaut SHALL être la première couche des deux côtés.

Source : ADR-0608

#### Scenario: Couches séparées

- **WHEN** deux modèles voisins sont sur les couches 1 et 2, et deux lumières sur les couches 1 et 2
- **THEN** chaque modèle est éclairé par la seule lumière de sa couche

#### Scenario: Modèle sur deux couches

- **WHEN** un modèle est sur les couches 1 et 2
- **THEN** il reçoit les deux lumières

#### Scenario: Aucune couche

- **WHEN** le masque d'un modèle est vide
- **THEN** il ne reçoit que l'ambiant

#### Scenario: Parties d'un modèle statique

- **WHEN** un composant de modèle statique change de masque
- **THEN** toutes ses parties suivent ce masque

### Requirement: Plafond de lumières par masque et par vue

Le moteur SHALL choisir, pour chaque masque et dans chaque vue, jusqu'à 8 lumières de chaque type parmi celles qui l'atteignent. Les règles de choix SHALL rester l'ordre du monde pour les directionnelles et le score pour les ponctuelles et les spots.

Source : ADR-0608

#### Scenario: Plus de huit directionnelles

- **WHEN** quatre modèles sur quatre couches ont chacun trois lumières directionnelles
- **THEN** chaque modèle reçoit ses trois lumières

#### Scenario: Deux modèles au même masque

- **WHEN** deux modèles éloignés ont le même masque et que plus de 8 lumières ponctuelles l'atteignent
- **THEN** les deux sont éclairés par les 8 mêmes lumières, les mieux classées pour la caméra

#### Scenario: Deux vues

- **WHEN** deux vues montrent le même monde depuis deux caméras éloignées
- **THEN** chaque vue choisit ses lumières, sans changer celles de l'autre

### Requirement: Ambiant propre au modèle

Un modèle SHALL pouvoir remplacer l'ambiant du monde par une couleur. Ce remplacement SHALL couvrir la couleur plate, son intensité et la lumière diffuse de la carte d'environnement. Il MUST NOT changer les reflets ni les autres modèles.

Source : ADR-0608

#### Scenario: Ambiant noir

- **WHEN** un modèle remplace l'ambiant par du noir et qu'aucune lumière ne l'atteint
- **THEN** il est noir, sauf son émission et ses reflets, et son voisin garde l'ambiant du monde

#### Scenario: Carte d'environnement

- **WHEN** le monde a une carte d'environnement et que le modèle a son ambiant propre
- **THEN** sa lumière diffuse ambiante est la couleur du modèle et ses reflets sont ceux de la carte

#### Scenario: Modèle suivant

- **WHEN** un modèle sans ambiant propre est dessiné juste après un modèle qui en a un
- **THEN** il reçoit l'ambiant du monde

### Requirement: Coût de l'ambiant propre

Un changement d'ambiant entre deux modèles de mêmes shader et lumières MUST NOT renvoyer les lumières, l'ombre ni l'environnement au shader.

Source : ADR-0608

#### Scenario: Dix ambiants

- **WHEN** dix modèles de même shader et de même masque ont dix ambiants propres
- **THEN** les lumières sont envoyées une seule fois

### Requirement: Ombres et couches

Un modèle que la lumière à ombre n'atteint pas MUST NOT recevoir son ombre. Les couches MUST NOT changer les modèles qui projettent une ombre.

Source : ADR-0608

#### Scenario: Personnage hors de la couche du soleil

- **WHEN** un personnage n'est pas sur la couche du soleil et que le sol y est
- **THEN** l'ombre du personnage se voit au sol, et aucune ombre du soleil ne se voit sur le personnage

### Requirement: Compatibilité

Un monde sans masque ni ambiant propre MUST donner la même image, au bit près, et le même fichier une fois réenregistré. Une lumière ajoutée par du code qui ne donne pas de masque SHALL être sur la couche par défaut.

Source : ADR-0608

#### Scenario: Monde existant

- **WHEN** un monde écrit avant ce changement est ouvert, dessiné et enregistré
- **THEN** son image et son fichier sont identiques

#### Scenario: Plus de huit directionnelles et une ombre

- **WHEN** un monde existant a plus de 8 directionnelles et que la première à projeter une ombre est au-delà du huitième rang
- **THEN** l'image est identique, et la carte d'ombre de cette lumière est calculée

#### Scenario: Lumière créée par un plugin

- **WHEN** un plugin ajoute une lumière sans masque
- **THEN** elle éclaire les modèles de la couche par défaut

### Requirement: Réglage dans l'inspecteur

L'inspecteur SHALL montrer les couches d'une lumière et d'un modèle comme des cases à cocher, et l'ambiant propre comme une case et une couleur. Chaque modification SHALL pouvoir être annulée et rétablie. Un réglage montré dans l'inspecteur MUST être enregistré avec le monde.

Source : ADR-0608

#### Scenario: Cocher une couche

- **WHEN** l'auteur coche la couche 2 d'un modèle, puis annule
- **THEN** la vue montre d'abord la lumière de la couche 2 sur le modèle, puis l'état d'avant

#### Scenario: Enregistrer un réglage

- **WHEN** l'auteur règle les couches et l'ambiant d'un modèle, enregistre et rouvre le monde
- **THEN** les deux réglages sont conservés
