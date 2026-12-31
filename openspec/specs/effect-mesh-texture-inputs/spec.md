# effect-mesh-texture-inputs Specification

## Purpose

Définir les entrées de texture d'un maillage d'effet : décalage animé des coordonnées, défilement et texture fournie à l'exécution.

## Requirements

### Requirement: Décalage de texture animé

Un élément `mesh` SHALL accepter une piste `uv_offset` de clés `{ "x", "y" }`, ajoutée aux coordonnées de texture de chaque sommet, en tailles de texture. La piste SHALL suivre l'horloge de l'effet et accepter `interpolation`, `scale_by`, `min` et `max`.

Source : ADR-0414

#### Scenario: Défilement constant

- **WHEN** la piste va de (0, 0) à 0 s à (2, 0) à 1 s, en `linear`
- **THEN** le décalage vaut (1, 0) à 0,5 s, à toute cadence

#### Scenario: Pause

- **WHEN** l'horloge du jeu cesse d'avancer
- **THEN** la texture s'arrête, même si le monde continue

### Requirement: Défilement au dessin

Sur une horloge de rendu, une piste `linear` ou `ease` MUST être interpolée entre les deux derniers pas ; une piste `step` MUST être dessinée par pas.

Source : ADR-0414, ADR-0378

#### Scenario: Image entre deux pas

- **WHEN** le décalage vaut 0,2 puis 0,4 aux deux derniers pas et que l'alpha vaut 0,5
- **THEN** l'image est dessinée avec un décalage de 0,3

### Requirement: Texture fournie à l'exécution

`StaticModelEffectDraw` SHALL exposer `TextureOverride`, nulle par défaut. Une texture posée MUST remplacer la texture de base de tous les emplacements du modèle dès le dessin suivant. Le moteur MUST NOT libérer cette texture.

Source : ADR-0414

#### Scenario: Texture posée

- **WHEN** une texture est posée sur un modèle à deux emplacements
- **THEN** les deux sont dessinés avec elle, au même `uv_offset`

#### Scenario: Retour au modèle

- **WHEN** la propriété redevient nulle, ou que la texture a été libérée
- **THEN** le modèle est dessiné avec sa propre texture

### Requirement: Format et coût du décalage de texture

Un asset avec `uv_offset` SHALL prendre la version 12. `uv_offset` avec un `flipbook`, hors d'un `mesh` ou dans une version plus ancienne SHALL être refusé avec son chemin. Un pas et un dessin MUST n'allouer aucune mémoire.

Source : ADR-0414

#### Scenario: Flipbook et décalage

- **WHEN** un `mesh` porte un `flipbook` et une piste `uv_offset`
- **THEN** la validation donne une erreur sur la piste
