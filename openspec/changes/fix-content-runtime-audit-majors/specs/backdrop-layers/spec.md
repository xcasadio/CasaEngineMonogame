# Spec Delta

## Purpose

Fixer le comportement des couches de fond quand une image ou la configuration manque.

## ADDED Requirements

### Requirement: Image de couche absente

Le moteur SHALL sauter la couche ou la cellule de fond dont l'image ne se charge pas, avec un avertissement qui nomme la couche, l'image et la cause, sans lever d'exception. Source : `ScrollingLayerComponent`, `CellularLayerComponent`.

#### Scenario: Image supprimée du projet

- **WHEN** une couche désigne une image absente du catalogue
- **THEN** le jeu continue, les autres couches s'affichent et un seul avertissement est écrit

### Requirement: Couches défilantes sans configuration

Le moteur SHALL ne pas avancer ni dessiner les couches défilantes tant que la taille de leur canevas n'est pas positive, avec un seul avertissement. Source : `ScrollingLayerService`.

#### Scenario: Configuration oubliée

- **WHEN** un jeu pose des couches sans appeler `SetConfiguration`
- **THEN** aucune exception ne sort de la mise à jour et un avertissement est écrit

#### Scenario: Configuration donnée ensuite

- **WHEN** la configuration arrive après les couches
- **THEN** les couches avancent et s'affichent à partir de là
