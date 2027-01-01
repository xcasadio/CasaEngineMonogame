# animation2d Specification

## Purpose

Décrire le format `.anim2d` des animations 2D composées (parties, pistes, événements, keyframes de collision) et leur échantillonnage au runtime. Ce document décrit le comportement existant de `CasaEngine/Framework/Assets/Animations` et de `AnimatedSpriteComponent`.

## Requirements

### Requirement: Structure d'un clip

Le moteur SHALL lire un clip `.anim2d` comme un objet JSON portant `id`, `name`, `animation_type`, `event_track_name`, et les tableaux optionnels `parts`, `tracks`, `events` et `collision_keyframes` ; un tableau absent donne une liste vide, et `animation_type` vaut `Once` par défaut (nom d'énumération insensible à la casse).

Source : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Clip sans tableaux

- **WHEN** un fichier ne contient que `id` et `name`
- **THEN** le clip se charge avec `animation_type` `Once` et aucune partie, piste, événement ni keyframe de collision

### Requirement: Parties du clip

Le moteur SHALL lire pour chaque partie `id`, `name`, `default_sprite_id` (GUID), `default_position` (`{x, y}`), `default_rotation` (radians), `default_draw_order` (entier), `default_visible` (défaut true), `default_flip_x` et `default_flip_y` (défaut false) ; les parties restent dans l'ordre du fichier.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dPartData.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Partie minimale

- **WHEN** une partie ne déclare que `id` et `name`
- **THEN** elle est visible, à la position nulle, sans retournement et sans sprite par défaut

### Requirement: Propriétés animables d'une piste

Le moteur SHALL accepter pour le champ `property` d'une piste exactement les valeurs `Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`, `FlipY`, `Rotation` et `Corners` (défaut `Sprite`), et SHALL ne proposer aucune piste d'échelle ; la piste désigne sa partie par `target_part_id`.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs`

#### Scenario: Recherche d'une piste d'échelle

- **WHEN** on cherche une valeur d'échelle parmi les propriétés de piste
- **THEN** aucune n'existe dans l'énumération

### Requirement: Keyframes par propriété

Le moteur SHALL lire les keyframes de chaque piste dans un tableau propre à la propriété, chaque élément portant `time_seconds` (secondes) et `value` : `sprite_keyframes` (GUID), `position_keyframes` (`{x, y}`), `visible_keyframes` (booléen), `draw_order_keyframes` (entier), `flip_keyframes` (booléen, partagé par FlipX et FlipY), `rotation_keyframes` (flottant) et `corner_keyframes`.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Piste de position

- **WHEN** une piste `Position` porte `position_keyframes` avec `{ "time_seconds": 0.5, "value": { "x": 4, "y": 0 } }`
- **THEN** la partie ciblée est à la position (4, 0) à partir de 0,5 s

### Requirement: Interpolation par palier uniquement

Le moteur SHALL n'accepter que le mode d'interpolation `Step` (valeur par défaut) : à l'échantillonnage, la dernière keyframe dont le temps est inférieur ou égal au temps courant s'applique, aucune ne s'applique avant la première, et une piste dont l'interpolation n'est pas `Step` lève une `NotSupportedException`.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs`, `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:220`

#### Scenario: Entre deux keyframes

- **WHEN** une piste Position a des keyframes à 0 s et 0,5 s et le temps est 0,3 s
- **THEN** la valeur de la keyframe à 0 s s'applique sans mélange

#### Scenario: Avant la première keyframe

- **WHEN** le temps est inférieur à la première keyframe d'une piste
- **THEN** la piste ne change rien et la partie garde sa valeur par défaut

### Requirement: Ordre des keyframes non imposé

Le moteur SHALL supposer que les keyframes d'une piste sont en ordre croissant de temps, sans les trier au chargement ; seuls les événements (par partie cible, puis temps, puis nom) et les keyframes de collision (par temps) sont triés au chargement.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Keyframes de collision désordonnées

- **WHEN** un fichier liste des `collision_keyframes` hors ordre de temps
- **THEN** elles sont triées par `time_seconds` au chargement

### Requirement: Piste de coins

Le moteur SHALL dessiner une partie dont la piste `Corners` est active comme un quadrilatère libre : une keyframe porte `enabled`, `top_left`, `top_right`, `bottom_left`, `bottom_right` (décalages en pixels, y vers le haut, depuis la position de la partie) et `source_offset` (entiers) ; une keyframe désactivée ou l'absence de keyframe rend la partie comme un rectangle, et la rotation et les retournements de la partie sont ignorés pour un quadrilatère.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs`, `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Keyframe désactivée

- **WHEN** la dernière keyframe applicable porte `"enabled": false`
- **THEN** la partie est dessinée comme un rectangle

### Requirement: Événements du clip

Le moteur SHALL lire pour chaque événement `time_seconds`, `event_name`, `sprite_asset_id` (optionnel) et `target_part_id` (optionnel), et SHALL, lors de la lecture normale, déclencher un événement quand `début < time_seconds <= fin` de l'intervalle de temps parcouru ; un déplacement par `Seek` ne déclenche aucun événement.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Événement exactement à la fin de l'intervalle

- **WHEN** un événement est à 0,25 s et la mise à jour avance le temps de 0,2 s à 0,25 s
- **THEN** l'événement est déclenché

#### Scenario: Seek

- **WHEN** le temps est repositionné par `Seek`
- **THEN** aucun événement n'est déclenché

### Requirement: Événement à 0 s

Le moteur SHALL déclencher un événement placé à 0 s une fois à la première mise à jour après le lancement ou le relancement de l'animation, et une fois à chaque retour au début d'une boucle. `Seek`, même vers 0, et un départ déplacé par `Seek` ne le déclenchent pas.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs`

#### Scenario: Événement à 0 s d'une boucle

- **WHEN** une boucle de 0,5 s qui porte un événement à 0 s est mise à jour de 0,25 s, puis de 0,25 s, puis de 0,1 s
- **THEN** l'événement est déclenché à la première et à la deuxième mise à jour, et pas à la troisième

#### Scenario: Départ décalé

- **WHEN** une animation qui porte un événement à 0 s est lancée à 0,1 s puis mise à jour
- **THEN** l'événement n'est pas déclenché

### Requirement: Compatibilité de l'événement restart

Le moteur SHALL, lors du chargement, ne pas conserver un événement nommé `restart` dans la liste des événements et SHALL, si le fichier n'a pas de champ `animation_type`, fixer le type d'animation à `Loop` dès qu'un tel événement est présent.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs:293`, `CasaEngine/Framework/Assets/Animations/Animation2dEventNames.cs`

#### Scenario: Ancien fichier avec restart

- **WHEN** un fichier sans `animation_type` contient un événement `restart`
- **THEN** le clip est de type `Loop` et l'événement n'apparaît pas dans les événements

### Requirement: Keyframes de collision

Le moteur SHALL lire des `collision_keyframes` portant `time_seconds` et `fixtures`, l'ensemble de fixtures d'une keyframe restant actif jusqu'à la keyframe suivante, aucun ensemble n'étant actif avant la première.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dCollisionKeyframeData.cs`, `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs`

#### Scenario: Temps avant la première keyframe

- **WHEN** le temps courant est inférieur à la première keyframe de collision
- **THEN** l'index de keyframe de collision courant est -1 et aucun ensemble n'est actif

### Requirement: Durée du clip

Le moteur SHALL calculer la durée d'un clip comme le plus grand `time_seconds` parmi les keyframes de toutes les pistes, les événements et les keyframes de collision.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs`

#### Scenario: Durée portée par un événement

- **WHEN** le dernier événement est à 1,5 s et aucune keyframe ne dépasse 1 s
- **THEN** la durée du clip est 1,5 s

### Requirement: Lecture Once et Loop

Le moteur SHALL, pour un clip `Loop`, boucler le temps modulo la durée sans jamais se déclarer terminé, un temps tombant exactement sur la durée repassant aussitôt à 0 ; pour un clip non `Loop`, il SHALL borner le temps à la durée et se déclarer terminé à ce moment, un clip de durée inférieure ou égale à 0 étant terminé immédiatement.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Clip Once arrivé à sa fin

- **WHEN** le temps d'un clip `Once` atteint sa durée
- **THEN** le clip est terminé et reste échantillonné à sa durée

#### Scenario: Clip Loop

- **WHEN** le temps d'un clip `Loop` dépasse sa durée
- **THEN** le temps reboucle et le clip n'est jamais terminé

### Requirement: Ordre de dessin des parties

Le moteur SHALL appliquer à chaque échantillon les valeurs par défaut de toutes les parties puis les valeurs de chaque piste dont la partie cible existe (une piste ciblant une partie inconnue est ignorée sans erreur), puis trier les parties à dessiner par `DrawOrder` croissant, l'ordre d'origine des parties départageant les égalités.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs`, `CasaEngine/Framework/Assets/Animations/Animation2dCompositionRuntimeState.cs`

#### Scenario: Même ordre de dessin

- **WHEN** deux parties ont le même `DrawOrder`
- **THEN** la partie déclarée en premier est dessinée en premier

### Requirement: Valeurs par défaut des noms de pistes

Le moteur SHALL, après chargement, remplacer un `lane_id` vide d'une piste par son `target_part_id` et un `name` de piste vide par `Track N` (N à partir de 1), et un `event_track_name` vide par `Track N+1` avec N le plus grand du nombre de parties et du nombre de voies.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Piste sans nom

- **WHEN** la première piste n'a pas de `name`
- **THEN** son nom devient `Track 1`

### Requirement: Cibles inconnues non rejetées au chargement

Le moteur SHALL ne pas rejeter au chargement une piste ou un événement dont `target_part_id` ne correspond à aucune partie ; la détection est une requête séparée que l'appelant peut invoquer.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs`

#### Scenario: Piste vers une partie absente

- **WHEN** une piste vise un `target_part_id` qui n'existe pas
- **THEN** le chargement réussit et la piste n'a aucun effet à l'échantillonnage

### Requirement: Échec de chargement du fichier

Le moteur SHALL, quand le chargement d'un fichier `.anim2d` lève une exception, la journaliser et renvoyer un asset nul.

Source : `docs/engine/animation2d-composed-format-v1.md`, `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs`

#### Scenario: JSON invalide

- **WHEN** le fichier n'est pas un JSON valide
- **THEN** l'asset renvoyé est nul et l'exception est journalisée

### Requirement: Horloge logique par ticks

Le composant `AnimatedSpriteComponent` SHALL, par défaut, déclencher `AnimationFinished` et `AnimationLooped` depuis sa mise à jour en temps réel ; après `SetLogicalTickRate(ticksPerSecond)` avec une valeur supérieure à 0, seul `AdvanceLogicalTicks(ticks)` les déclenche, au tick exact, la durée en ticks valant 0 si la durée est inférieure ou égale à 0, sinon `max(1, durée × cadence)` arrondi à l'entier le plus proche. `AdvanceLogicalTicks` SHALL lever `InvalidOperationException` si la cadence est 0 et `ArgumentOutOfRangeException` pour un nombre négatif.

Source : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Cadence nulle

- **WHEN** `AdvanceLogicalTicks` est appelé avec la cadence logique à 0
- **THEN** une `InvalidOperationException` est levée

#### Scenario: Clip Once en ticks

- **WHEN** la cadence logique est active et le clip `Once` dure D ticks
- **THEN** `AnimationFinished` est déclenché au D-ième `AdvanceLogicalTicks` après la réinitialisation

### Requirement: Son d'un événement conservé

Le moteur SHALL lire la clé optionnelle `sound` d'un événement de `.anim2d`, au même format que l'événement d'un clip à squelette, et la réécrire à l'identique à la sauvegarde ; dans ce changement, elle SHALL rester sans effet sur la lecture 2D : l'événement est déclenché comme un événement sans son, et aucun son n'est joué.

Source : `CasaEngine/Framework/Assets/Animations/AnimationEventAssetJsonSerializer.cs`, `CasaEngine/Framework/Assets/Animations/Animation2dData.cs:298`

#### Scenario: Son conservé sans être joué

- **WHEN** un `.anim2d` dont un événement porte une clé `sound` est chargé, joué puis sauvegardé
- **THEN** l'événement est déclenché sans qu'aucun son ne soit joué, et le fichier réécrit porte la même clé `sound`

#### Scenario: Événement sans son

- **WHEN** un `.anim2d` existant, sans clé `sound`, est chargé puis sauvegardé
- **THEN** le fichier réécrit est identique à celui d'avant ce changement
