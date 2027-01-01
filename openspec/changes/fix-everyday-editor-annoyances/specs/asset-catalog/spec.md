## ADDED Requirements

### Requirement: Un dossier déposé est importé
Un dossier déposé depuis Windows SHALL être importé fichier par fichier, comme des fichiers déposés seuls, et l'éditeur MUST dire ce qui n'a pas été importé (source : `FileOperationService.cs`).

#### Scenario: Dossier d'images
- **WHEN** l'auteur dépose un dossier qui contient trois images et un fichier texte
- **THEN** les trois images sont des assets du catalogue, et un message cite le fichier non importé

### Requirement: La recherche ignore les dossiers cachés
La recherche du Content Browser MUST NOT montrer un fichier d'un dossier caché, corbeille comprise (source : `ContentBrowserItemQuery.cs`).

#### Scenario: Fichier supprimé
- **WHEN** l'auteur supprime `hero.png` puis cherche `hero`
- **THEN** le fichier supprimé n'apparaît pas

### Requirement: Un renommage refusé dit pourquoi
Un renommage refusé SHALL montrer sa cause, et un changement de casse seul SHALL être accepté (source : `FileOperationService.cs`).

#### Scenario: Casse seule
- **WHEN** l'auteur renomme `hero.png` en `Hero.png`
- **THEN** le fichier et l'entrée du catalogue portent le nouveau nom, et l'identifiant ne change pas
