# Spec Delta

## ADDED Requirements

### Requirement: Action PlaySpriteAnimation

Le moteur SHALL fournir PlaySpriteAnimation, qui joue l'animation nommée `animation`, simple ou directionnelle, sur le sprite animé de l'entité `entity` : son composant racine s'il est un AnimatedSpriteComponent, sinon le premier de ses composants de ce type. `$role` SHALL être accepté dans `entity`.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`

#### Scenario: Animation directionnelle

- **WHEN** l'action nomme une animation directionnelle de l'entité
- **THEN** elle se joue, et la caméra continue de choisir la direction affichée

#### Scenario: Animation inconnue

- **WHEN** l'entité n'a aucune animation de ce nom
- **THEN** la lecture échoue avec un message qui nomme l'entité et l'animation, et l'animation en cours reste inchangée

### Requirement: Départ, vitesse et boucle de PlaySpriteAnimation

L'animation SHALL repartir de `start_seconds` (secondes de l'animation, défaut 0, supérieur ou égal à 0) même si elle est déjà en cours, et avancer à `speed` (strictement positif, défaut 1). `loop` SHALL l'emporter sur le réglage de l'asset, qui s'applique en son absence. Une boucle SHALL partir de `start_seconds` modulo sa durée ; une animation jouée une fois SHALL partir au plus de sa fin.

Source : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`

#### Scenario: Départ et vitesse

- **WHEN** l'action porte `"start_seconds": 0.5` et `"speed": 2`, et que 0,25 seconde de jeu s'écoule
- **THEN** le temps de l'animation est de 1 seconde

#### Scenario: Asset en boucle joué une fois

- **WHEN** l'action porte `"loop": false` sur une animation que son asset déclare en boucle
- **THEN** l'animation se joue une fois et garde sa dernière image

### Requirement: Attente de PlaySpriteAnimation

Avec `wait` à `"end"` (défaut), l'action SHALL se terminer quand l'animation est finie, ou quand une autre lecture prend le composant. Avec `"none"`, elle SHALL rendre la main dans la même mise à jour. La validation SHALL refuser `loop` à true avec `wait` à `"end"`.

Source : `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`

#### Scenario: Boucle attendue

- **WHEN** l'action porte `"loop": true` et `"wait": "end"`
- **THEN** la validation produit une erreur

#### Scenario: Asset en boucle attendu

- **WHEN** l'action attend, sans `loop`, une animation que son asset déclare en boucle
- **THEN** la lecture échoue avec un message qui propose `loop` false ou `wait` `"none"`

#### Scenario: Cinématique arrêtée

- **WHEN** la cinématique est arrêtée pendant l'animation
- **THEN** l'animation continue, comme avec PlayClip

#### Scenario: Composant pris par une autre lecture

- **WHEN** le jeu lance une autre animation sur le même composant pendant l'attente
- **THEN** l'action se termine sans erreur

#### Scenario: Entité retirée pendant l'attente

- **WHEN** l'entité quitte le monde pendant l'attente
- **THEN** la lecture échoue avec un message qui nomme l'entité

### Requirement: Animations de sprite indépendantes de la cadence

À un même temps de jeu écoulé, situé hors d'une clé, l'image affichée, le nombre de tours et la teinte SHALL être les mêmes à 30, 60 et 144 mises à jour par seconde. La fin d'une attente SHALL survenir au plus une mise à jour après la fin de l'animation. L'avance SHALL n'allouer aucune mémoire.

Source : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`

#### Scenario: Trois cadences

- **WHEN** la même cinématique est jouée à 30, 60 et 144 mises à jour par seconde
- **THEN** l'image, la teinte et l'état final sont identiques

### Requirement: Animations de sprite et horloge avancée par le jeu

Un directeur avancé par le jeu SHALL refuser PlaySpriteAnimation avant de commencer, avec un message qui dit que l'animation suit le temps du monde.

Source : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`

#### Scenario: Lecture sur un directeur avancé par le jeu

- **WHEN** une cinématique qui contient PlaySpriteAnimation est lancée sur ce directeur
- **THEN** elle est refusée et aucune action ne démarre

### Requirement: Cible des actions de sprite

ShowSprite, HideSprite et MoveSprite SHALL exiger que le composant racine de l'entité soit un StaticSpriteComponent. TintSprite SHALL viser ce composant racine, sinon le sprite animé de l'entité : son composant racine, ou le premier de ses composants de ce type.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`

#### Scenario: Teinte d'un sprite animé

- **WHEN** TintSprite vise une entité dont le sprite est animé, avec `"duration": 1`
- **THEN** la couleur va linéairement de sa valeur courante à la cible en une seconde, et l'atteint exactement

### Requirement: Déroulement des actions de sprite

ShowSprite et HideSprite SHALL être instantanées et arrêter le déplacement ou la teinte en cours. MoveSprite et TintSprite SHALL démarrer un mouvement qui avance avec le temps de jeu écoulé, rendre la main dans la même mise à jour et remplacer un mouvement ou une teinte en cours.

Source : `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs`

#### Scenario: Teinte remplacée

- **WHEN** un second TintSprite vise le même sprite avant la fin du premier
- **THEN** la couleur part de la valeur atteinte vers la nouvelle cible

## MODIFIED Requirements

### Requirement: Jeu d'actions reconnues

Le moteur SHALL reconnaître les types d'action déclarés dans `CutsceneActionTypes`, identifiés par la chaîne du champ JSON `type`. Tout autre nom SHALL être traité comme un type inconnu.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Type connu

- **WHEN** un nœud d'action porte `"type": "Wait"`
- **THEN** le chargeur produit une action de type Wait

#### Scenario: Animation de sprite

- **WHEN** un nœud d'action porte `"type": "PlaySpriteAnimation"`
- **THEN** le chargeur produit une action de ce type, et non une action inconnue

### Requirement: Actions de sprite

Le moteur SHALL fournir ShowSprite (`entity`, `sprite`, `x`, `y`, `color`, `blend_mode`), HideSprite (`entity`), MoveSprite (`entity`, `x`, `y`, `speed` en unités monde par seconde, strictement positif) et TintSprite (`entity`, `color`, `duration` en secondes, supérieure ou égale à 0). Dans ShowSprite, un champ omis conserve la valeur courante du composant, et `x` et `y` SHALL être donnés ensemble.

Source : `CasaEngine/Framework/Cutscenes/ShowSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/HideSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/MoveSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/TintSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: ShowSprite avec x seul

- **WHEN** ShowSprite porte `x` sans `y`
- **THEN** la validation produit l'erreur que `x` et `y` doivent être donnés ensemble

#### Scenario: Vitesse nulle

- **WHEN** MoveSprite porte `"speed": 0`
- **THEN** la validation produit l'erreur que `MoveSprite.speed` doit être supérieur à zéro
