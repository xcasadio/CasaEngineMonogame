# Spec Delta

## Purpose

Fixer ce que fait le Content Browser quand une opération échoue, et sur quel élément un geste agit.

## ADDED Requirements

### Requirement: Déplacement et copie entiers

Un déplacement ou une copie de plusieurs éléments SHALL être fait en entier ou défait en entier, sans supprimer un fichier qui existait avant. Source : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs`.

#### Scenario: Un fichier verrouillé

- **WHEN** un élément du groupe ne peut pas être déplacé
- **THEN** les autres reviennent à leur place, le catalogue ne change pas et un message nomme l'élément

### Requirement: Menu de la ligne pointée

En vue Details, le clic droit SHALL ouvrir le menu de la ligne sous le pointeur, ou celui du dossier hors d'une ligne. Source : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs`.

#### Scenario: Une autre ligne est choisie

- **WHEN** la ligne A est choisie et le clic droit porte sur la ligne B
- **THEN** B devient la ligne choisie et le menu agit sur B

### Requirement: Racine protégée du clavier

La touche Suppr SHALL être sans effet sur le dossier racine du projet. Source : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs`.

#### Scenario: Suppr sur la racine

- **WHEN** la racine est choisie dans l'arbre et Suppr est pressée
- **THEN** aucune question n'est posée et aucun fichier n'est touché

### Requirement: Vignette retirée non affichée

Une vignette retirée du cache SHALL cesser d'être affichée avant la libération de son image. Source : `CasaEngine.Editor/ContentBrowser/Services/ThumbnailCache.cs`.

#### Scenario: Limite du cache dépassée

- **WHEN** une nouvelle vignette fait sortir la plus ancienne
- **THEN** l'élément de l'ancienne montre son icône, puis redemande sa vignette quand il est affiché

### Requirement: Fichier illisible signalé une fois

Le Content Browser SHALL écrire un seul avertissement, avec le chemin, pour un fichier ou un dossier qu'il ne peut pas lire. Source : `CasaEngine.Editor/ContentBrowser/Services/`.

#### Scenario: Image abîmée

- **WHEN** la vignette d'une image abîmée est demandée plusieurs fois
- **THEN** un seul avertissement nomme le fichier
