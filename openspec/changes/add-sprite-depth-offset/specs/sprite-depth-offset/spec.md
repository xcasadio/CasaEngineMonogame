# Sprite depth offset

## Purpose

Décrire le réglage qui rapproche un sprite de la caméra pour le seul test de profondeur.

## ADDED Requirements

### Requirement: Décalage de profondeur

`AnimatedSpriteComponent` et `StaticSpriteComponent` SHALL porter un décalage de profondeur en unités du monde, 0 par défaut. Dans les modes `World`, `FaceCamera` et `FaceCameraUpright`, le sprite SHALL être comparé aux autres objets comme s'il était plus proche de la caméra de cette distance.

#### Scenario: Bas de l'image sous le sol

- **WHEN** un sprite face à la caméra descend sous un sol plat et que son décalage couvre l'écart
- **THEN** l'image est dessinée en entier

#### Scenario: Objet plus proche que le décalage

- **WHEN** un cube est devant le sprite, à une distance plus grande que le décalage
- **THEN** le cube cache toujours le sprite

#### Scenario: Objet dans le décalage

- **WHEN** un cube est devant le sprite, à une distance plus petite que le décalage
- **THEN** le sprite est dessiné devant le cube

#### Scenario: Mode Planar

- **WHEN** un sprite animé en mode `Planar` a un décalage non nul
- **THEN** il est dessiné comme avec un décalage nul

### Requirement: Image et pose inchangées

Le décalage ne SHALL changer ni l'image du sprite à l'écran, ni la transformation du composant, ni ses collisions, ni son ordre de tri, ni ses limites de visibilité.

#### Scenario: Même image

- **WHEN** on dessine le même sprite seul, avec et sans décalage
- **THEN** les pixels sont identiques, près et loin de l'origine du monde

#### Scenario: Valeur nulle

- **WHEN** le décalage vaut 0
- **THEN** le renderer reçoit exactement les mêmes entrées qu'avant ce changement

### Requirement: Projections et plan proche

Le décalage SHALL fonctionner en perspective et en orthographique. Il SHALL être réduit quand il ferait passer une partie du sprite devant le plan proche de la caméra.

#### Scenario: Projection orthographique

- **WHEN** la caméra est orthographique
- **THEN** le sprite avance de la distance demandée et son image ne change pas

#### Scenario: Sprite près de la caméra

- **WHEN** le décalage est plus grand que la place entre le sprite et le plan proche
- **THEN** le sprite reste entier à l'écran

#### Scenario: Deux vues

- **WHEN** deux caméras dessinent le même sprite dans la même image
- **THEN** le décalage est appliqué vers chacune d'elles

### Requirement: Parties d'un sprite animé

Toutes les parties d'un sprite animé SHALL avancer ensemble, et leur ordre SHALL rester celui de l'animation.

#### Scenario: Parties superposées

- **WHEN** un sprite animé de deux parties a un décalage non nul et que la caméra fait un tour complet
- **THEN** la partie de plus grand `DrawOrder` reste devant à tous les angles

### Requirement: Format et inspecteur

Le décalage SHALL être lu et écrit sous la clé `depth_offset`, et n'être écrit que s'il diffère de 0. Une valeur négative, infinie ou non numérique SHALL faire échouer le chargement avec une `InvalidDataException` qui nomme la clé et la valeur. L'inspecteur SHALL permettre de le régler, avec annulation.

#### Scenario: Aller-retour

- **WHEN** on enregistre puis recharge un sprite dont le décalage vaut 12,5
- **THEN** le décalage est conservé

#### Scenario: Fichier existant

- **WHEN** on charge puis enregistre un sprite sans la clé `depth_offset`
- **THEN** le décalage vaut 0 et la clé n'est pas ajoutée

#### Scenario: Valeur refusée

- **WHEN** `depth_offset` vaut `-1`
- **THEN** le chargement échoue avec un message qui cite `depth_offset` et `-1`

#### Scenario: Annulation

- **WHEN** l'utilisateur change le décalage dans l'inspecteur, puis annule
- **THEN** la valeur d'avant revient
