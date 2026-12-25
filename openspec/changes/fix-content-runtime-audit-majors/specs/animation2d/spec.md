# Spec Delta

## ADDED Requirements

### Requirement: Profil de collision inconnu d'un clip

Le moteur SHALL donner le profil `Trigger` à un volume de collision qui nomme un profil inconnu, avec un seul avertissement qui nomme l'animation et le profil. Source : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`.

#### Scenario: Profil renommé dans le projet

- **WHEN** la lecture atteint une keyframe de collision dont le profil n'existe plus
- **THEN** le jeu continue, le volume est un `Trigger` et un avertissement est écrit

### Requirement: Partie sans image

Le moteur SHALL ne pas dessiner une partie visible sans sprite, sans message ; un sprite nommé mais introuvable SHALL être signalé une seule fois par animation. Source : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`.

#### Scenario: Sprite supprimé

- **WHEN** une partie désigne un sprite introuvable pendant plusieurs images
- **THEN** une seule erreur est écrite et les autres parties s'affichent

## RENAMED Requirements

- FROM: `### Requirement: Ordre des keyframes non imposé`
- TO: `### Requirement: Keyframes triées au chargement`

## MODIFIED Requirements

### Requirement: Keyframes triées au chargement

Le moteur SHALL trier au chargement, par temps croissant et sans changer l'ordre des temps égaux, les keyframes d'une piste qui sont en désordre, avec un avertissement par fichier ; les événements (par partie cible, puis temps, puis nom) et les keyframes de collision (par temps) sont aussi triés au chargement.

Source : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs`, `docs/engine/animation2d-composed-format-v1.md`

#### Scenario: Keyframes de collision désordonnées

- **WHEN** un fichier liste des `collision_keyframes` hors ordre de temps
- **THEN** elles sont triées par `time_seconds` au chargement

#### Scenario: Keyframes de piste désordonnées

- **WHEN** un fichier liste les keyframes d'une piste hors ordre de temps
- **THEN** la durée et les valeurs lues sont celles des keyframes triées, et un avertissement est écrit
