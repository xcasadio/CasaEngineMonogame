# Spec Delta

## ADDED Requirements

### Requirement: Égalité entre un Wait suivi d'actions et un At

Le moteur SHALL démarrer et terminer chaque action d'un At de `s` secondes à la même mise à jour que si ces actions suivaient un Wait de `s` secondes à la même place, sur le directeur du monde comme sur une horloge pilotée par le jeu. La fin de la cutscene SHALL aussi tomber à la même mise à jour.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`

#### Scenario: Wait en tête d'une branche

- **WHEN** une branche d'un Parallel contient Wait 0,5 s, A, B, et une autre cutscene la même branche avec At 0,5 s [A, B]
- **THEN** A et B démarrent et se terminent aux mêmes numéros de mise à jour dans les deux

#### Scenario: Wait au milieu d'une séquence

- **WHEN** une action dont la durée n'est pas connue d'avance précède Wait 0,5 s puis A
- **THEN** A démarre à la même mise à jour avec At 0,5 s [A]

#### Scenario: Wait dans une boucle

- **WHEN** un Repeat de trois tours contient A, Wait 0,5 s, B, Wait 0,2 s
- **THEN** remplacer le premier Wait par At 0,5 s [B] garde les mêmes numéros de mise à jour à chaque tour

#### Scenario: Plusieurs Wait de suite

- **WHEN** Wait a, Wait b, A devient At a [At b [A]]
- **THEN** A démarre à la même mise à jour, y compris quand les durées ne tombent pas sur une mise à jour entière
