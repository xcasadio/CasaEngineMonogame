# Spec Delta

## Purpose

Fixer ce que voit l'auteur quand un projet ou une entité ne peut pas être ouvert ou créé.

## ADDED Requirements

### Requirement: Échec de création montré

L'éditeur SHALL montrer la cause d'un échec de création de projet, en Release comme en Debug. Source : `CasaEngine.EditorServices/EditorProjectAuthoringService.cs`.

#### Scenario: Dossier protégé

- **WHEN** un projet est créé dans un dossier sans droit d'écriture
- **THEN** un message donne la cause et le lanceur revient

### Requirement: Entité illisible expliquée

L'éditeur SHALL donner le fichier et la cause quand une entité ne s'ouvre pas. Source : `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs`.

#### Scenario: Fichier abîmé

- **WHEN** une entité au JSON abîmé est ouverte
- **THEN** un message donne le fichier et la cause
