## Purpose

Ce que l'éditeur garantit quand il compile et charge les scripts d'un projet ou d'un plugin.

## ADDED Requirements

### Requirement: Un compilateur absent donne un message
Quand `dotnet` ne peut pas être lancé, la compilation SHALL échouer avec un message, et l'éditeur MUST rester ouvert (source : `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs`).

#### Scenario: dotnet absent du PATH
- **WHEN** l'auteur lance Build Scripts ou Play sans `dotnet` dans le PATH
- **THEN** un message dit que `dotnet` n'a pas pu être lancé, et Play ne démarre pas

### Requirement: Play lance le code présent sur le disque
L'éditeur SHALL recompiler quand un fichier source a été changé, ajouté, renommé ou supprimé depuis la dernière compilation réussie.

#### Scenario: Script supprimé
- **WHEN** l'auteur supprime un fichier `.cs` puis lance Play
- **THEN** les scripts sont recompilés avant le Play

#### Scenario: Rien n'a changé
- **WHEN** aucun fichier source n'a changé
- **THEN** aucune compilation n'est lancée

### Requirement: Les anciennes compilations sont supprimées
L'éditeur SHALL supprimer ses anciens dossiers de compilation et copies d'assembly, et MUST NOT supprimer un fichier utilisé ou qu'il n'a pas créé.

#### Scenario: Dix compilations de suite
- **WHEN** l'auteur compile dix fois
- **THEN** il reste au plus deux dossiers de compilation

#### Scenario: Second éditeur ouvert
- **WHEN** un autre éditeur utilise sa copie
- **THEN** cette copie reste

### Requirement: Un nouveau projet de scripts a des fichiers valides
Les fichiers de build d'un nouveau projet SHALL être en anglais et MUST rester un XML valide quel que soit le dossier de l'éditeur (source : `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs`).

#### Scenario: Dossier avec &
- **WHEN** l'éditeur est installé dans un dossier `Jeux & outils`
- **THEN** le fichier de build se lit et contient ce chemin exact
