# Spec Delta

## Purpose

Décrire les fichiers que l'éditeur crée en important une ressource externe dans le projet : ici, le nom d'une image et de l'asset `.texture` qui la désigne.

## ADDED Requirements

### Requirement: Asset texture propre à chaque image importée

L'éditeur SHALL choisir, à l'import d'une image, un nom dont le fichier `.texture` n'existe pas encore ou désigne déjà cette image. Il SHALL ne jamais réécrire le `.texture` d'une autre image.

Source : `CasaEngine.EditorServices/EditorAssetImportService.cs` (`CreateUniqueImportedFileName`)

#### Scenario: Même nom de base, autre extension

- **WHEN** le dossier contient `wood.png` et son `wood.texture`, et l'utilisateur importe `wood.jpg`
- **THEN** `wood.texture` ne change pas, et la nouvelle image a son propre `.texture`

#### Scenario: Deux images du même import

- **WHEN** un modèle importé apporte `wood.png` et `wood.jpg`
- **THEN** chacune a son propre `.texture`

### Requirement: Image identique déjà importée

L'éditeur SHALL réutiliser, à l'import d'une image venue d'ailleurs, une image du dossier cible de même contenu, sous son nom ou sous sa suite numérotée, avec le `.texture` qui la désigne, sans créer de fichier. La règle vaut pour l'import d'une carte, d'un modèle et d'une image seule. Si le contenu diffère, il SHALL prendre un nouveau nom et ne rien écraser.

#### Scenario: Réimport d'une image identique

- **WHEN** l'utilisateur importe de nouveau une image dont le contenu n'a pas changé
- **THEN** aucun fichier n'est ajouté et le `.texture` existant n'est pas réécrit

#### Scenario: Image seule déjà présente

- **WHEN** l'utilisateur choisit dans Import File une image dont le dossier cible tient déjà le contenu
- **THEN** rien n'est copié, un message nomme l'image réutilisée, et une annulation de l'import la laisse en place

#### Scenario: Contenu différent importé deux fois

- **WHEN** l'image source a changé et l'utilisateur l'importe deux fois
- **THEN** la première fois crée une copie numérotée et son `.texture`, la seconde ne crée rien, et les fichiers précédents sont intacts
