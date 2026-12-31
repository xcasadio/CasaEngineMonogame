## ADDED Requirements

### Requirement: PingPong joue l'aller et le retour
Une animation 2D de type PingPong SHALL jouer de la première à la dernière image puis revenir, sans s'arrêter, et le temps écoulé seul MUST en décider (source : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs` ; décision de l'auteur du 2026-12-31).

#### Scenario: Milieu du retour
- **WHEN** une animation PingPong de 1 s a joué 1,25 s
- **THEN** elle montre l'image de l'instant 0,75 s

#### Scenario: Événement
- **WHEN** l'animation porte un événement à 0,3 s et joue une période entière de 2 s
- **THEN** l'événement part deux fois, à 0,3 s puis à 1,7 s

#### Scenario: Même résultat à toute cadence
- **WHEN** la même durée est jouée en une mise à jour ou en cent
- **THEN** l'image et les événements sont les mêmes

### Requirement: Une animation est choisie par elle-même
Demander une animation SHALL la jouer même si l'animation en cours porte le même nom (source : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`).

#### Scenario: Deux animations de même nom
- **WHEN** la première joue et que le jeu demande la seconde
- **THEN** la seconde joue depuis son début
