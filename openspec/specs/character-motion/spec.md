# character-motion Specification

## Purpose

Ce que garantit un déplacement demandé à un personnage : surface permise, axes du monde et mode rendu à la fin.

## Requirements

### Requirement: Le root motion reste sur le walk mesh
Sur un walk mesh, un déplacement par root motion MUST rester sur la surface et SHALL glisser le long d'un bord comme la marche (source : `CharacterControllerComponent.WalkMesh.cs` ; décision de l'auteur du 2026-12-31).

#### Scenario: Clip qui pousse vers un mur
- **WHEN** un clip avance de 5 unités vers un bord situé à 2 unités
- **THEN** le personnage s'arrête ou glisse au bord, et son triangle courant est celui sous ses pieds

#### Scenario: Grand déplacement en une fois
- **WHEN** une seule mise à jour demande un déplacement qui franchit plusieurs triangles
- **THEN** le résultat est celui de plusieurs petits déplacements

### Requirement: Les déplacements suivent l'axe vertical du monde
Le dash, les déplacements pilotés, le steering et la vitesse d'animation SHALL utiliser le plan horizontal du monde, que Y ou Z soit vers le haut.

#### Scenario: Monde où Z est vers le haut
- **WHEN** un personnage reçoit une destination qui diffère en X et en Y
- **THEN** il l'atteint, et sa hauteur n'entre pas dans la direction

### Requirement: Le mode du personnage est rendu
À la fin d'un déplacement, d'une navigation ou d'une suite d'ordres qui se remplacent, le personnage SHALL retrouver le mode qu'il avait avant le premier, sauf si le jeu en a posé un pendant un ordre (`SetControlMode`, `Possess`, `UnPossess`) : ce mode SHALL alors être rendu, et un ordre du moteur MUST NOT l'écraser à sa fin.

#### Scenario: Deux ordres de suite
- **WHEN** le joueur contrôle le personnage, qu'un ordre démarre, puis qu'un second le remplace et se termine
- **THEN** le joueur reprend la main

#### Scenario: Navigation et `MoveTo` ensemble
- **WHEN** le joueur contrôle le personnage, qu'une navigation puis un `MoveTo` démarrent, et qu'ils finissent dans un ordre quelconque
- **THEN** le dernier rend la main au joueur

#### Scenario: Mode posé par le jeu pendant un ordre
- **WHEN** le jeu pose `Disabled` ou `AI`, ou prend ou rend la possession, pendant un `MoveTo` ou une navigation
- **THEN** c'est ce mode qui reste à la fin du dernier ordre

### Requirement: Un dash impossible est refusé
Sur un walk mesh, une demande de dash SHALL être refusée et MUST NOT être gardée pour plus tard.

#### Scenario: Sortie du walk mesh
- **WHEN** un dash est demandé sur un walk mesh puis que le personnage quitte ce mode
- **THEN** la demande a répondu non, et aucun dash ne part
