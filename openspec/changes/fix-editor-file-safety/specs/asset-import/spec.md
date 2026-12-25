# Spec Delta

## Purpose

Garantir qu'un import n'écrase aucun fichier déjà présent.

## ADDED Requirements

### Requirement: Import Tiled sans écrasement

L'import d'une carte Tiled SHALL donner un nom numéroté à un `.tileset` ou un `.tileMap` dont le nom est pris par un contenu différent, et réutiliser l'asset présent quand le contenu est identique, identifiant et nom exclus. Source : `CasaEngine.EditorServices/EditorAssetImportService.cs`.

#### Scenario: Deux cartes avec un jeu de même nom

- **WHEN** une seconde carte du même dossier apporte un jeu `terrain` au contenu différent
- **THEN** le `terrain.tileset` présent ne change pas et le nouveau porte un nom numéroté

#### Scenario: Même contenu importé deux fois

- **WHEN** le contenu à écrire est identique à celui du fichier présent
- **THEN** l'asset présent est réutilisé et aucun fichier n'est ajouté

### Requirement: Import de modèle sans écrasement

L'import d'un modèle SHALL appliquer la même règle à ses images intégrées et à son `.staticModel`. Source : `CasaEngine.EditorServices/EditorAssetImportService.cs`.

#### Scenario: Deux modèles de même nom

- **WHEN** `hero.glb` est importé à côté des fichiers créés par `hero.gltf`
- **THEN** l'image et le `.staticModel` présents ne changent pas
