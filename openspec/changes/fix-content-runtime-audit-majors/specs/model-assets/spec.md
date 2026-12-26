# Spec Delta

## Purpose

Fixer l'indépendance des modèles qui partagent un fichier 3D, et le traitement des modèles et animations aux données fausses.

## ADDED Requirements

### Requirement: Modèles indépendants sur une même géométrie

Deux `.model` qui désignent le même fichier 3D SHALL garder chacun son squelette, ses animations et les événements qu'il ajoute, quel que soit l'ordre de chargement ; seule la géométrie est partagée. Source : `SkinnedMesh`, `RiggedModel`.

#### Scenario: Deux modèles chargés

- **WHEN** un modèle avec animations séparées et un modèle sans animations séparées partagent un fichier 3D
- **THEN** le premier a ses animations séparées et le second celles du fichier 3D, dans les deux ordres de chargement

#### Scenario: Un modèle libéré

- **WHEN** l'un des deux modèles est libéré
- **THEN** les animations et les sons de l'autre ne changent pas

### Requirement: Limite d'articulations nommée

Le moteur SHALL refuser un modèle skinné qui dépasse la limite d'articulations, 127, avec un message qui donne le fichier, le nombre reçu et la limite. Source : `GltfRiggedModelReader`.

#### Scenario: Modèle trop grand

- **WHEN** un fichier 3D a 128 articulations
- **THEN** le chargement échoue avec ce message

### Requirement: Maillage statique faux non dessiné

Le moteur SHALL contrôler au chargement les indices et les plages d'un maillage statique ; un maillage faux SHALL être signalé une fois par son nom et n'être jamais dessiné, sans empêcher le reste du modèle. Source : `StaticModelMesh`.

#### Scenario: Indice hors limites

- **WHEN** un maillage désigne un sommet qui n'existe pas
- **THEN** une erreur le nomme, les autres maillages s'affichent et aucune exception ne sort du dessin

### Requirement: Clé d'animation sans valeur

Le moteur SHALL ignorer une clé d'animation squelettique sans `value`, et signaler par un avertissement les valeurs absentes ou inconnues d'un clip, d'un squelette ou d'un profil de retargeting. Source : `AnimationClipAsset`, `SkeletonAsset`, `RetargetProfileAsset`.

#### Scenario: Échelle sans valeur

- **WHEN** une clé d'échelle n'a pas de `value`
- **THEN** elle est ignorée, le membre garde sa taille et un avertissement nomme le fichier
