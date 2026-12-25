# Spec Delta

## Purpose

Fixer les réglages de composants que l'éditeur enregistre et que le moteur relit.

## ADDED Requirements

### Requirement: Mode de déformation enregistré

L'éditeur SHALL écrire `skinning_mode_selection` quand il diffère de `RiggedModelDefault`, et ne rien écrire sinon. Source : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`.

#### Scenario: Réglage changé

- **WHEN** un modèle animé réglé sur `DualQuaternion` est enregistré puis rechargé
- **THEN** il est toujours réglé sur `DualQuaternion`

### Requirement: Réglages de déplacement enregistrés

L'éditeur SHALL enregistrer les réglages des composants d'obstacle, de mur, d'agent et de leurs ponts, et le moteur SHALL les relire ; une clé absente garde la valeur par défaut. Source : `CasaEngine/Framework/AI/Navigation/`.

#### Scenario: Obstacle enregistré

- **WHEN** un obstacle de rayon 3 est enregistré puis rechargé
- **THEN** son rayon vaut 3

#### Scenario: Ancien fichier

- **WHEN** un fichier sans ces clés est chargé
- **THEN** les composants gardent leurs valeurs par défaut
