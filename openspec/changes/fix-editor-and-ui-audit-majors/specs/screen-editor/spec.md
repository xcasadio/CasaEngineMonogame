# Spec Delta

## Purpose

Mettre la spec de l'aperçu en accord avec ADR-0277, et fixer l'export PNG et le message d'un écran illisible.

## MODIFIED Requirements

### Requirement: Aperçu runtime

L'éditeur SHALL construire l'aperçu en sérialisant le document et en le chargeant par `XAMLParser.LoadRootWindow`, en enveloppant la racine dans un `Window` de 1280x720 par défaut si elle n'en est pas un, et SHALL proposer les présélections de résolution 1280x720, 1920x1080, 375x667 et 768x1024 ; à l'ouverture, l'aperçu part du champ `preview_resolution` du descripteur, et un choix fait dans l'aperçu n'est pas écrit dans le fichier.

Source : `docs/decisions/0277-the-screen-preview-shows-a-screen-at-the-chosen-window-size-and-design-scale.md`, `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewBuilder.cs`, `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`

#### Scenario: Racine qui n'est pas un Window

- **WHEN** la racine du document n'est pas un `Window`
- **THEN** l'aperçu l'enveloppe dans un `Window` de 1280x720

#### Scenario: Résolution du descripteur

- **WHEN** un écran dont `preview_resolution` vaut 1920x1080 est ouvert
- **THEN** l'aperçu s'affiche en 1920x1080

## ADDED Requirements

### Requirement: Export PNG du cadre de l'aperçu

L'export PNG SHALL contenir la partie visible du cadre de l'aperçu, avertir quand une partie est cachée, remplacer entièrement un fichier existant et journaliser un échec. Source : `GameEditor.ExportPreviewAsPng`.

#### Scenario: Cadre au milieu de la fenêtre

- **WHEN** l'auteur exporte un écran dont le cadre n'est pas dans le coin de la fenêtre
- **THEN** l'image montre l'écran et non les panneaux voisins

#### Scenario: Cadre en partie caché

- **WHEN** le zoom ou le défilement cache une partie du cadre
- **THEN** l'image contient la partie visible et un avertissement le dit

#### Scenario: Fichier existant plus long

- **WHEN** l'export remplace un fichier plus long
- **THEN** le fichier ne contient que la nouvelle image

### Requirement: Écran illisible signalé

L'éditeur SHALL avertir avec le nom du fichier et la raison quand un écran ne peut pas être ouvert. Source : `GameEditor.TryLoadUIScreenAsset`.

#### Scenario: JSON cassé

- **WHEN** l'auteur ouvre un `.uiscreen` dont le JSON est cassé
- **THEN** aucun document ne s'ouvre et le journal donne le fichier et la raison
