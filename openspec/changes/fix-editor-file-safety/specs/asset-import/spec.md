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

### Requirement: Un import de modèle animé ne récrit aucun fichier d'un autre contenu

L'import d'un modèle animé SHALL donner un nom numéroté à la géométrie convertie et au `.model` dont le nom est pris par un contenu différent, et réutiliser le fichier présent quand le contenu est identique.

#### Scenario: Un rig converti à côté d'un .glb du même nom de base

- **WHEN** `Soldier.dae` est importé dans un dossier qui tient un `Soldier.glb` et un `Soldier.model`
- **THEN** ces deux fichiers ne changent pas et les nouveaux s'appellent `Soldier_2.glb` et `Soldier_2.model`

#### Scenario: Le même rig importé de nouveau

- **WHEN** la même source est importée une seconde fois
- **THEN** aucun fichier n'est ajouté
