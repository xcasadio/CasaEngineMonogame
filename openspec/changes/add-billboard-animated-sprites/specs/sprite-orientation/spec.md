## Purpose

Décrire comment un sprite statique ou animé s'oriente dans un monde 3D : dans le plan, avec son entité, ou face à la caméra.

## ADDED Requirements

### Requirement: Mode d'orientation

`AnimatedSpriteComponent` SHALL porter un mode d'orientation parmi `Planar`, `World`, `FaceCamera` et `FaceCameraUpright`, `World` par défaut. `StaticSpriteComponent` SHALL porter le même réglage, `World` par défaut, sans accepter `Planar`.

Source : comportements actuels dans `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:519`, ADR-0151 et ADR-0484.

#### Scenario: Fichier sans la clé

- **WHEN** on charge un sprite statique ou animé sans clé `orientation_mode`
- **THEN** son mode est `World` : l'image suit la position, l'orientation et l'échelle de son entité

#### Scenario: Mode Planar demandé

- **WHEN** un sprite animé porte `"orientation_mode": "Planar"` et que son entité tourne
- **THEN** l'image reste dans le plan xy du monde, sans tourner

#### Scenario: Changement en cours de jeu

- **WHEN** le code change le mode d'un sprite visible
- **THEN** l'image suivante utilise le nouveau mode, sans relancer l'animation

### Requirement: Format du mode d'orientation

Le mode SHALL être lu et écrit sous la clé `orientation_mode`, par son nom exact. Il SHALL n'être écrit que s'il diffère de la valeur par défaut du composant. Une valeur inconnue, ou `Planar` sur un sprite statique, SHALL faire échouer le chargement avec une `InvalidDataException` qui nomme la clé et la valeur.

#### Scenario: Aller-retour

- **WHEN** on enregistre puis recharge un sprite animé en mode `FaceCameraUpright`
- **THEN** le mode est conservé

#### Scenario: Valeur par défaut

- **WHEN** on enregistre un sprite statique ou animé dont le mode est `World`
- **THEN** le fichier ne contient pas la clé `orientation_mode`

#### Scenario: Valeur inconnue

- **WHEN** `orientation_mode` vaut `"Billboard"`
- **THEN** le chargement échoue avec un message qui cite `orientation_mode` et `Billboard`

### Requirement: Mode World d'un sprite animé

En mode `World`, un sprite animé SHALL être dessiné avec la position, l'orientation et l'échelle de son composant, parents compris. Une face vue de dos ne SHALL pas être dessinée, comme pour un sprite statique.

#### Scenario: Entité tournée

- **WHEN** l'entité tourne de 45° autour de l'axe vertical
- **THEN** toutes les parties de l'animation sont dessinées dans le plan tourné de 45°

#### Scenario: Sprite retourné

- **WHEN** l'image est retournée par `SpriteEffect` et que l'entité tourne
- **THEN** chaque partie reste retournée et tourne avec l'entité

### Requirement: Mode FaceCamera

En mode `FaceCamera`, le plan du sprite SHALL être parallèle au plan de l'écran, et le haut du sprite SHALL suivre le haut de la caméra. La position et l'échelle du composant, parents compris, SHALL être conservées ; son orientation SHALL être ignorée.

#### Scenario: Caméra quelconque

- **WHEN** la caméra regarde le sprite d'en haut, avec un roulis
- **THEN** le sprite apparaît de face, droit à l'écran, sans déformation autre que la perspective de distance

### Requirement: Mode FaceCameraUpright

En mode `FaceCameraUpright`, le sprite SHALL tourner autour de l'axe vertical du monde seulement, et son haut SHALL rester sur cet axe. Quand la caméra regarde exactement selon cet axe, le sprite SHALL utiliser le haut de la caméra pour choisir son angle, sans valeur invalide.

#### Scenario: Caméra inclinée

- **WHEN** la caméra regarde le sprite avec une inclinaison de 30°
- **THEN** le sprite reste vertical dans le monde et tourne vers la caméra en horizontal

#### Scenario: Caméra à la verticale

- **WHEN** la caméra regarde droit vers le bas
- **THEN** les coins dessinés sont tous des nombres finis

#### Scenario: Caméra très plongeante

- **WHEN** la caméra regarde presque droit vers le bas et que le sprite se tient en bas de l'image, donc vu de dos
- **THEN** le sprite reste dessiné : dans les deux modes face à la caméra, aucune face n'est éliminée

### Requirement: Orientation calculée par vue

L'orientation face à la caméra SHALL être calculée pour chaque vue dessinée, avec la caméra de cette vue. Elle ne SHALL modifier ni la transformation du composant, ni l'état du jeu, et ne SHALL faire aucune allocation.

#### Scenario: Deux vues

- **WHEN** deux caméras dessinent le même sprite dans la même image
- **THEN** chacune le voit de face

#### Scenario: Logique du jeu

- **WHEN** la caméra tourne autour d'une entité en mode `FaceCamera`
- **THEN** la position, l'orientation et les collisions de l'entité ne changent pas

### Requirement: Parties dans le plan du sprite

Dans les modes `World`, `FaceCamera` et `FaceCameraUpright`, chaque partie SHALL garder dans le plan du sprite sa position, sa rotation, ses retournements et ses coins. L'ordre de dessin des parties SHALL rester celui de l'animation, quel que soit l'angle de la caméra.

#### Scenario: Parties superposées

- **WHEN** deux parties opaques se recouvrent et que la caméra fait un tour complet
- **THEN** la partie de plus grand `DrawOrder` reste devant à tous les angles, sans scintillement

#### Scenario: Partie avec coins

- **WHEN** une partie utilise une piste de coins
- **THEN** ses quatre coins sont dessinés dans le plan du sprite

### Requirement: Profondeur et visibilité

Un sprite opaque ou découpé face à la caméra SHALL masquer les objets 3D situés derrière lui et être masqué par ceux situés devant. Ses limites SHALL contenir le sprite pour toute orientation de caméra.

#### Scenario: Objet 3D devant

- **WHEN** un cube est entre la caméra et une moitié du sprite
- **THEN** cette moitié est cachée par le cube

#### Scenario: Bord de l'écran

- **WHEN** une partie du sprite est encore visible au bord de l'écran
- **THEN** le sprite est dessiné

### Requirement: Réglage dans l'éditeur

L'inspecteur SHALL permettre de choisir le mode d'orientation, avec annulation et rétablissement. La vue du monde SHALL montrer l'effet avec sa propre caméra.

#### Scenario: Changement dans l'inspecteur

- **WHEN** l'utilisateur choisit `FaceCamera`, puis annule
- **THEN** le sprite se tourne vers la caméra de la vue, puis retrouve son orientation d'avant
