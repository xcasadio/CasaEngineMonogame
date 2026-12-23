# Particle texture filter

## Purpose

Décrire le choix du filtrage de la texture d'une particule.

## ADDED Requirements

### Requirement: Filtrage par émetteur

Un émetteur de particules SHALL porter un filtrage de texture, `Linear` ou `Point`, `Linear` par défaut. Le filtrage SHALL s'appliquer aux particules de cet émetteur seulement.

#### Scenario: Particule nette

- **WHEN** une texture de quelques pixels est agrandie avec `Point`
- **THEN** chaque pixel de la texture donne un bloc de couleur unie

#### Scenario: Deux émetteurs

- **WHEN** un effet a un émetteur `Point` et un émetteur `Linear` de même texture
- **THEN** chacun garde son filtrage

#### Scenario: Valeur par défaut

- **WHEN** aucun filtrage n'est donné
- **THEN** l'effet est dessiné comme avant ce changement

#### Scenario: Émetteur de maillages

- **WHEN** un émetteur en mode `Mesh` demande `Point`
- **THEN** la configuration est refusée avec un message qui explique que le filtrage vient du modèle

### Requirement: Format et édition

La clé SHALL être `texture_filter`, écrite seulement quand la valeur diffère de `Linear`, dans un fichier de version 8. Une valeur inconnue, ou la clé dans un fichier de version plus basse, SHALL être refusée avec son chemin. Le réglage SHALL être modifiable et annulable dans l'éditeur de particules.

#### Scenario: Effet existant

- **WHEN** on charge puis enregistre un effet sans cette clé
- **THEN** sa version et son contenu ne changent pas
