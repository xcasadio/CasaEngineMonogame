# Architecture Entry Points

> **Status:** Implemented
> **Verified against:** `531d3c42`
> **Summary:** Map of the existing code the UI screen editor sits on: asset catalog and project session, serialization patterns, panels and view hosts, the MGUI XAML parser, and the CasaEngine runtime UI.
> **Code:** `CasaEngine.EditorServices/`, `CasaEngine.Editor/Controls/`, `CasaEngine/Framework/UI/`, `MGUI/MGUI.Core/UI/XAML/`

Les couches du screen editor lui-même sont décrites dans [architecture.md](architecture.md). Ce document liste le code environnant que le screen editor utilise ou dont il s'inspire.

## 1. Vue d'ensemble

Le screen editor s'insère entre deux ensembles :
- la chaîne d'authoring CasaEngine pour les assets, les sessions de projet et les vues d'éditeur
- la pile runtime MGUI pour le parsing XAML, l'instanciation des contrôles et l'affichage

Séparation des responsabilités : le document d'édition est la source de vérité, la preview est reconstruite depuis lui, le XAML reste le format de persistance.

## 2. Asset et projet côté CasaEngine

### Registre d'assets
- `CasaEngine/Framework/Assets/AssetCatalog.cs` : registre global des `AssetInfo` (consulté par `GameEditor.TryLoadUIScreenAsset` via `AssetCatalog.GetByFileName` pour retrouver nom, id et fichier de l'asset screen)
- `CasaEngine/Framework/Assets/AssetInfo.cs` : métadonnées d'asset (identifiant, nom, fichier, type)
- `CasaEngine.EditorServices/EditorAssetCatalogService.cs` : façade d'édition sur le catalogue ; événements statiques `AssetAdded`, `AssetRemoved`, `AssetRenamed`, `AssetCleared`
- `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs` : l'asset screen lui-même (clés JSON dans [architecture.md](architecture.md) §2.1). Enregistré auprès du chargeur d'assets dans `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs` (`AssetLoader<UIScreenAsset>`). Extension `.uiscreen` (`Constants.FileNameExtensions.UIScreen`)

### Session de projet
- `CasaEngine.EditorServices/EditorProjectAuthoringService.cs` : `LoadProject`, `ClearProject`, `CreateProject`, `SaveProject`
- `CasaEngine.EditorServices/EditorProjectSession.cs` : chemin du projet courant (`CurrentProjectFilePath`), `Load`, `Save`
- `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs` : configuration projet

## 3. Sérialisation d'assets

- `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` : dispatcher polymorphe `TrySerialize()` vers les serializers d'assets ; `SaveUIScreenAsset` écrit l'enveloppe `UIScreenAsset` (`source_xaml_file`, `theme_name`, `preview_resolution`, `resource_files`, et les champs optionnels `design_time_data_file`, `is_modal`, `default_focus`, ... quand ils sont renseignés)
- `CasaEngine.EditorServices/EditorAssetWriterService.cs` : écriture d'asset sur disque (`SaveAsset`, `SaveDocument`)
- `CasaEngine.EditorServices/EditorJsonSaveHelper.cs` : helpers de sérialisation de valeurs (`SaveObjectBase`, `SaveAssetInfo`, `Rectangle`, `Point`, `Size`)
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` : sérialisation récursive d'un arbre authoring (entités), pattern voisin de l'arbre `UIScreenDocument` / `UIScreenNode`

Le XAML du screen n'est pas écrit par ces classes mais par `UIScreenDocumentFileWriter` (voir [architecture.md](architecture.md) §2.3).

## 4. Hôtes de vues

Le panneau de preview du screen editor (`UIScreenPreviewPanel`) ne passe ni par une `RenderView` ni par `ViewManager` : il construit une fenêtre MGUI dans le `MGDesktop` de la fenêtre principale de l'éditeur (`_window.GetDesktop()`). Les types suivants servent aux viewports 3D et au runtime, pas à la preview de screen :

- `CasaEngine/Framework/Rendering/RenderView.cs`, `ViewManager.cs` (registre des vues : `CreateView`, `Add`, `Remove`, `SetActive`, ...), `IViewHost.cs` (contrat d'hôte de vue)
- `CasaEngine.Editor/Controls/WorldViewportPanel.cs` : hôte MGUI d'une vue de monde et de ses overlays
- `CasaEngine.Editor/Runtime/EditorViewContext.cs` : état par vue (`ViewId`, `RenderView`, `World`, `Camera`, `Surface`, `Gizmo`, `Grid`, ...)

## 5. Panneaux de l'éditeur

Panneaux du screen editor (`CasaEngine.Editor/Controls/`) : `UIScreenPreviewPanel`, `UIScreenHierarchyPanel`, `UIScreenInspectorPanel`, `UIScreenToolboxPanel`.

- `CasaEngine.Editor/GameEditor.cs` : ouverture d'un asset screen (`TryOpenUIScreenAsset`, routé pour les extensions `.uiscreen` et `.screen` par `AssetDocumentRoute`), création des panneaux, sélection partagée, piles d'historique par screen, sauvegarde
- `CasaEngine.Editor/Controls/ContentBrowserPanel.cs` : navigation par dossiers ; événements `FileSelected`, `FileOpened`, `FileDeleted`, `FileRenamed`, `FileMoved`, `SelectionChanged`
- `CasaEngine.Editor/Controls/EntitiesPanel.cs` : arbre hiérarchique du monde, pattern comparable à `UIScreenHierarchyPanel`
- `CasaEngine.Editor/EditorDocumentKind.cs` (`UIScreen`) et `CasaEngine.Editor/Workspaces/EditorPanelIds.cs` (`UIScreenDocumentPrefix`) : identité d'un document screen dans l'éditeur

## 6. Parsing XAML et runtime MGUI (sous-module `MGUI/`)

- `MGUI/MGUI.Core/UI/XAML/XAMLParser.cs` : parser XAML vers objets runtime ; `LoadRootWindow(MGDesktop, string | XamlDocumentSource, ...)` est ce qu'appelle `UIScreenPreviewBuilder` ; `LoadPreview`, `ParseWindowDefinition`, `ParseElementDefinition`
- `MGUI/MGUI.Core/UI/XAML/XamlDocumentSource.cs` : source de document XAML (`FromString`, `FromFile`, `FromStream`)
- `MGUI/MGUI.Core/Tooling/UIToolingService.cs` : expose `LoadPreview()` autour du parser ; le screen editor ne l'utilise pas pour sa preview (`GameEditor` n'appelle que `GetStableDiagnosticId`)
- `MGUI/MGUI.Core/UI/MGXAMLDesigner.cs` : designer MGUI existant ; non utilisé par le screen editor CasaEngine (aucune référence hors MGUI)
- `MGUI/MGUI.Core/UI/XAML/Controls.cs`, `ThemeDefinitionLoader.cs`, `ControlTemplateLoader.cs` : définitions XAML, chargement de thèmes et de templates
- `MGUI/MGUI.Core/UI/DataBinding/XamlBindableBase.cs` (classe `XAMLBindableBase`) : base des objets qui supportent les bindings XAML
- `MGUI/MGUI.Core/UI/MGResources.cs` : ressources, dont `LoadThemesFromXaml`

## 7. Runtime UI CasaEngine

- `CasaEngine/Framework/UI/UIRoot.cs` : racine runtime MGUI par vue (`Desktop`, `ScreenStack`, `PushScreen`, `PopScreen`, `RemoveScreen`)
- `CasaEngine/Framework/UI/ScreenStack.cs` : pile de screens (couches, modal)
- `CasaEngine/Framework/UI/IUIScreen.cs` : contrat runtime des screens
- `CasaEngine/Framework/UI/GameScreenManager.cs` : gestionnaire de transitions et de factories de screens
- `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs` : `Load(MGDesktop, UIScreenAsset, assetFilePath)` et `Load(MGDesktop, XamlDocumentSource, themeName)`, chargement runtime d'un screen XAML
- `CasaEngine/Framework/UI/XamlUIScreenBase.cs`, `UIScreenBase.cs`, `DataDrivenScreen.cs` : bases de screens runtime construits depuis un asset

## 8. Où vit le code du screen editor

- `CasaEngine` (runtime) : `UIScreenAsset`, `UIScreenLoader` ; rien de l'édition du document
- `CasaEngine.EditorServices/ScreenEditor/` : document, parser/serializer, session, commandes, sélection, preview builder, registres
- `CasaEngine.Editor` : panneaux, `GameEditor`
