# Spec Delta

## Purpose

Dire quand le moteur libère les images et les sons dont plus personne ne se sert.

## ADDED Requirements

### Requirement: Image d'origine d'une texture avec mipmaps

Une texture avec mipmaps SHALL ne pas garder son image d'origine en mémoire quand elle est la seule à s'en servir. L'image MUST rester si un autre utilisateur la tient ou si elle était déjà chargée.

#### Scenario: Seule utilisatrice

- **WHEN** une `.texture` avec mipmaps se charge et que rien d'autre n'a chargé son image
- **THEN** l'image d'origine est libérée avant la fin du chargement, et la texture s'affiche comme avant

#### Scenario: Image partagée

- **WHEN** un sprite utilise déjà cette image
- **THEN** le sprite garde la même image, intacte

### Requirement: Sons libérés par monde

Au début d'un changement de monde, le moteur SHALL libérer chaque son chargé en entier qui n'a pas été demandé depuis le changement précédent. Un son qu'une voix joue encore, même en pause, MUST ne pas être libéré.

#### Scenario: Son d'un ancien monde

- **WHEN** un son sert dans le monde A, pas dans le monde B, et que le jeu passe de B à C
- **THEN** il est libéré, et se recharge s'il est demandé plus tard

#### Scenario: Son commun à deux mondes

- **WHEN** un son sert dans A puis dans B
- **THEN** son fichier n'est lu qu'une fois

#### Scenario: Son qui traverse les mondes

- **WHEN** une voix lancée dans A joue encore pendant les deux changements suivants
- **THEN** elle s'entend jusqu'à sa fin, sans coupure
