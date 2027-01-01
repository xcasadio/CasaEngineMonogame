# editor-gizmo-gestures Specification

## Purpose

Décrire ce qu'il advient d'un geste du gizmo interrompu et des descendants d'un objet déplacé dans l'éditeur.

## Requirements

### Requirement: Geste interrompu sans trace

L'éditeur SHALL remettre chaque composant à sa pose initiale, sans entrée d'historique, quand un geste du gizmo est interrompu avant son relâchement, et ne plus rien déplacer jusqu'au relâchement du bouton.

#### Scenario: Échap

- **WHEN** Échap est pressé pendant un glisser
- **THEN** la pose initiale revient, la sélection reste, et l'historique ne change pas

#### Scenario: Lancement de Play

- **WHEN** Play est lancé pendant un glisser
- **THEN** le monde copié et enregistré porte la pose initiale

#### Scenario: Commande à distance

- **WHEN** une commande à distance non en lecture seule est acceptée pendant un glisser
- **THEN** elle lit la pose initiale et le glisser est annulé

#### Scenario: Commande à distance refusée

- **WHEN** elle est refusée
- **THEN** le glisser continue

#### Scenario: Pointeur sorti d'une vue 2D

- **WHEN** le pointeur sort bouton enfoncé puis revient
- **THEN** le glisser continue ; un relâchement dehors l'annule

### Requirement: Descendants d'un objet déplacé

En aperçu d'édition, les corps des composants dérivés de `PhysicsBaseComponent` et les boîtes marquées périmées des descendants SHALL suivre tout changement de transform d'un parent, sans attendre une autre écriture sur eux. Les corps de `TileMapComponent` et d'`AnimatedSpriteComponent` ne sont pas concernés.

#### Scenario: Parent déplacé

- **WHEN** un parent est déplacé par le gizmo, l'Inspector, une annulation ou une commande à distance
- **THEN** le corps et la boîte de chaque descendant sont à leur nouvelle place
