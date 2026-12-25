# Spec Delta

## Purpose

Fixer ce que fait le moteur devant une donnée absente, fausse ou hors limites.

## ADDED Requirements

### Requirement: Clé nommée

Une valeur absente ou fausse SHALL être signalée avec sa clé et son objet ; elle est refusée si l'objet n'a pas de sens sans elle, sinon remplacée par la valeur par défaut avec un avertissement. Source : `CasaEngine/Core/Serialization/JsonHelper.cs`.

#### Scenario: Clé facultative absente

- **WHEN** un monde n'a pas `script_class_name`
- **THEN** il se charge sans script et un avertissement nomme la clé

#### Scenario: Identifiant absent

- **WHEN** une texture n'a pas `texture_asset_id`
- **THEN** elle est refusée avec une erreur qui nomme la clé

### Requirement: Valeur hors limites signalée

Un réglage de caméra, d'ombre, de couleur ou d'environnement hors limites SHALL être corrigé comme avant, avec un avertissement au chargement. Source : `CasaEngine/Framework/Rendering/Shadows/ShadowSettings.cs`.

#### Scenario: Zoom nul

- **WHEN** une caméra 2D est chargée avec un zoom de 0
- **THEN** le zoom prend sa valeur minimale et un avertissement nomme la clé

### Requirement: Catalogue abîmé expliqué

Le catalogue SHALL refuser un identifiant partagé par deux assets différents et un `asset_infos` qui n'est pas une liste, en nommant le fichier ; deux entrées égales n'en font qu'une, avec un avertissement. Source : `CasaEngine/Framework/Assets/AssetCatalog.cs`.

#### Scenario: Identifiant partagé

- **WHEN** deux assets différents portent le même identifiant
- **THEN** l'erreur nomme le fichier et les deux assets
