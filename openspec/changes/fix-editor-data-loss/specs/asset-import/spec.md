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
