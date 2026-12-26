## ADDED Requirements

### Requirement: Décalage additif de la vue

Le moteur SHALL appliquer les secousses d'une caméra à sa vue, en repère caméra, sans écrire sa transformation. Plusieurs secousses SHALL s'additionner. Sans secousse, la vue SHALL être identique au bit près à celle d'une caméra qui n'en a jamais eu.

#### Scenario: Plan qui suit une entité

- **WHEN** une secousse joue pendant qu'un CameraShot suit une entité
- **THEN** l'image tremble autour du cadrage du plan, et la position de la caméra est celle du plan seul

#### Scenario: Décor qui s'efface

- **WHEN** un décor est à la limite du masquage par la caméra pendant une secousse
- **THEN** il garde la visibilité qu'il aurait sans secousse

#### Scenario: Retour exact

- **WHEN** la secousse se termine
- **THEN** la vue est exactement celle de la caméra

### Requirement: Loi de la secousse

Le décalage SHALL être l'amplitude multipliée par une forme (`noise` ou `sine`) et par une enveloppe de montée, d'amortissement et de descente, toutes en secondes. Il SHALL dépendre seulement du temps écoulé et de `seed`, ne jamais dépasser l'amplitude sur un axe, et valoir exactement 0 à la fin.

#### Scenario: Amortissement

- **WHEN** une secousse `sine` a une demi-vie de 0,2 seconde, sans montée ni descente
- **THEN** son enveloppe est divisée par deux toutes les 0,2 seconde

#### Scenario: Reproductible

- **WHEN** la même secousse `noise` joue deux fois avec le même `seed`
- **THEN** les décalages sont identiques aux mêmes instants

### Requirement: Action CameraShake

Le moteur SHALL fournir l'action de cutscene CameraShake (`entity`, `seconds`, `position_amplitude`, `rotation_amplitude_degrees`, `frequency`, `waveform`, `seed`, `fade_in_seconds`, `half_life_seconds`, `fade_out_seconds`, `wait`). Elle SHALL bloquer jusqu'à la fin de la secousse, sauf avec `wait` à faux. Toute fin de la lecture SHALL retirer ses secousses.

#### Scenario: Lecture arrêtée

- **WHEN** la lecture est arrêtée pendant une secousse
- **THEN** l'image suivante est celle de la caméra sans secousse

#### Scenario: Sans caméra

- **WHEN** l'entité visée n'a pas de caméra perspective
- **THEN** la lecture échoue avec une erreur qui nomme l'entité

#### Scenario: Aucune amplitude

- **WHEN** les deux amplitudes sont nulles
- **THEN** la validation produit une erreur

### Requirement: Secousse lancée par le jeu

Le moteur SHALL permettre au code du jeu de lancer et d'arrêter une secousse avec les mêmes réglages, au temps du monde. Une poignée périmée SHALL être sans effet.

#### Scenario: Monde en pause

- **WHEN** le temps du monde est arrêté pendant une secousse
- **THEN** le décalage est tenu, puis reprend

### Requirement: Horloge et rendu de la secousse

Une secousse de cutscene SHALL suivre l'horloge de la lecture. Sur une horloge de rendu, son décalage SHALL être dessiné interpolé entre les deux derniers pas. Le moteur ne SHALL rien allouer par pas ni par dessin.

#### Scenario: Pas retenu

- **WHEN** le jeu retient l'horloge du directeur
- **THEN** le décalage ne change plus une fois le dernier pas dessiné

### Requirement: Édition de la secousse

L'éditeur SHALL permettre d'ajouter, de régler, d'annuler, d'enregistrer et de prévisualiser l'action CameraShake.

#### Scenario: Aperçu

- **WHEN** l'aperçu joue une cutscene avec une secousse
- **THEN** l'image de l'aperçu tremble, et la caméra du monde ouvert dans l'éditeur ne change pas
