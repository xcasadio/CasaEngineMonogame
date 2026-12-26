# Spec Delta

## Purpose

Fixer le comportement d'un effet de particules invalide ou dont une texture manque.

## ADDED Requirements

### Requirement: Effet invalide sans arrêt du monde

Le moteur SHALL valider un effet au chargement et écrire une fois ses problèmes avec le fichier ; un effet venu d'un asset qui ne peut pas être construit SHALL n'être pas affiché, sans empêcher le chargement du monde. Source : `ParticleEffectAssetLoader`, `ParticleSystemComponent`.

#### Scenario: Aucune particule autorisée

- **WHEN** un émetteur a `max_particles` à zéro
- **THEN** le monde se charge sans cet effet et une erreur donne le fichier

#### Scenario: Effet incomplet mais utilisable

- **WHEN** la validation trouve un problème qui n'empêche pas l'effet de fonctionner
- **THEN** l'effet se charge comme avant, avec un avertissement

### Requirement: Texture de particule absente

Le moteur SHALL signaler une seule fois une texture de particule qui ne se charge pas, et dessiner la texture de secours. Source : `ParticleRendererComponent`.

#### Scenario: Texture supprimée

- **WHEN** un effet utilise une texture absente pendant plusieurs images
- **THEN** un seul avertissement donne son identifiant
