# Spec Delta

## Purpose

Décrire l'asset `.transformtrack` : une suite de clés de position, de rotation et d'échelle, en secondes, son chargement et la pose qu'il donne à un instant.

## ADDED Requirements

### Requirement: Format d'une piste de transformation

Un fichier `.transformtrack` SHALL porter `version` (1) et au moins un des canaux `position`, `rotation` et `scale`. La durée de la piste SHALL être le plus grand temps de clé.

Source : décision du design, à enregistrer dans l'ADR-0424

#### Scenario: Canal absent

- **WHEN** un fichier ne porte que `position`
- **THEN** la piste se charge et déclare n'avoir ni rotation ni échelle

#### Scenario: Canaux de longueurs différentes

- **WHEN** la dernière clé de position est à 2 secondes et celle de rotation à 5
- **THEN** la durée est de 5 secondes et la position garde sa dernière valeur après 2 secondes

### Requirement: Clés d'un canal

Un canal SHALL porter `keys`, une liste non vide de lignes `[temps, x, y, z]`, ou `[temps, x, y, z, w]` pour un quaternion de rotation, chacune suivie facultativement de `"linear"` (défaut) ou `"step"`. Les temps SHALL être en secondes, finis, supérieurs ou égaux à 0 et strictement croissants dans leur canal.

Source : décision du design, à enregistrer dans l'ADR-0424

#### Scenario: Interpolation omise

- **WHEN** une ligne de position porte quatre nombres seulement
- **THEN** la clé est `linear`

### Requirement: Erreurs de chargement d'une piste

Le chargeur SHALL refuser une piste mal formée par une erreur qui nomme l'asset, le canal, le rang de la clé et la raison : version inconnue, aucun canal, canal vide, ligne de mauvaise longueur, nombre non fini, temps non croissant, quaternion nul, interpolation inconnue. Un quaternion non nul SHALL être normalisé.

Source : même contrat que `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs`

#### Scenario: Temps en double

- **WHEN** deux clés de position portent le même temps
- **THEN** le chargement échoue et le message nomme l'asset, `position` et le rang de la seconde clé

### Requirement: Échantillonnage d'une piste

À un instant donné, chaque canal SHALL donner la valeur de sa première clé avant celle-ci, de sa dernière clé après celle-ci et, entre deux clés, la valeur interpolée selon la clé de gauche : `linear` en ligne droite pour la position et l'échelle et par l'arc le plus court pour la rotation, `step` en gardant la valeur de gauche.

Source : décision du design, à enregistrer dans l'ADR-0424

#### Scenario: Saut entre deux clés

- **WHEN** une clé `step` à 1 seconde vaut (0,0,0) et la suivante à 2 secondes vaut (10,0,0)
- **THEN** la position est (0,0,0) à 1,9 seconde et (10,0,0) à 2 secondes

### Requirement: Précision et coût d'une piste

Un instant à moins d'une microseconde d'une clé SHALL donner la valeur de cette clé. L'échantillonnage SHALL n'allouer aucune mémoire, et son coût SHALL ne pas croître linéairement avec le nombre de clés.

Source : `CasaEngine/Framework/Effects/EffectTrack.cs` pour la tolérance

#### Scenario: Longue piste

- **WHEN** une piste a 10 000 clés par canal
- **THEN** l'échantillonner à un instant quelconque n'alloue rien et ne parcourt pas toutes les clés
