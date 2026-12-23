# Architecture

> **Status:** Partial
> **Verified against:** `531d3c42`
> **Summary:** Layered architecture of the UI screen editor: screen asset, document model, XAML parser/serializer, preview builder, editor services and MGUI panels, with the allowed and forbidden dependencies. The deferred V1 decisions are in the design notes.
> **Code:** `CasaEngine.EditorServices/ScreenEditor/`, `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine.Editor/Controls/UIScreen*Panel.cs`

Décisions : voir [ADR-0016](../../decisions/0016-ui-screen-editor-v1.md). Décisions V1 reportées : [architecture-design-notes.md](architecture-design-notes.md).

## 1. Objectif architectural

Le screen editor permet l'édition de screens MGUI dans CasaEngine sans faire des instances runtime MGUI la source de vérité.

Le principe central est le suivant :
- le **Screen Document Model** porte l'état éditable
- la **preview runtime** est reconstruite à partir du document
- la **sérialisation XAML** est le format d'échange principal avec le disque
- l'**Editor UI** et les **Editor Services** manipulent le document, jamais directement l'arbre runtime comme vérité métier

## 2. Couches

### 2.1 Screen Asset

Type : `UIScreenAsset` (`CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, projet runtime `CasaEngine`, car le runtime charge aussi cet asset).

Responsabilité :
- représenter un screen comme asset CasaEngine
- référencer le fichier source XAML et les métadonnées d'édition minimales
- s'intégrer au catalogue d'assets et au cycle open/save/reload du projet

Contenu (clés JSON lues par `UIScreenAsset.Load`) : `source_xaml_file` (`SourceXamlFile`), `theme_name` (`ThemeName`), `preview_resolution` (`PreviewResolution`, défaut 1920x1080), `resource_files` (`ResourceFiles`), `design_time_data_file` (`DesignTimeDataFile`, lu par l'éditeur seulement). Il porte aussi les champs de screen data-driven (commandes, focus, polices, modal) lus par `DataDrivenScreen` ; ils ne concernent pas l'édition, sauf `ui_animations` et `input_commands` (ADR-0321) : l'éditeur les conserve à l'enregistrement et l'aperçu peut jouer une animation déclarée.

Cette couche ne contient pas l'arbre éditable du screen, ni la logique de preview, et ne dépend pas des contrôles runtime MGUI.

### 2.2 Screen Document Model

Namespace `CasaEngine.EditorServices.ScreenEditor.DocumentModel`.

Responsabilité :
- représenter la source de vérité de l'écran en mémoire côté éditeur
- stocker la hiérarchie des nœuds, les propriétés, les ids stables et les métadonnées de design-time

Types : `UIScreenDocument` (racine `Root`, `Resources`, `FindNode`), `UIScreenNode`, `UIScreenPropertyValue`, `UIScreenBindingValue` (expression `{Binding Path}`), `UIScreenResourceEntry`, `DocumentNodeId` (record struct autour d'un `Guid`), `UIScreenDesignFlags`, `UIScreenSemanticSnapshot`.

Cette couche ne référence ni `MGElement`, ni `MGWindow`, ni une vue d'éditeur, ni le host de preview (aucun `using` MGUI dans `DocumentModel/`).

### 2.3 XAML Serializer / Parser

Namespace `CasaEngine.EditorServices.ScreenEditor.Xaml`.

Responsabilité :
- `UIScreenXamlParser` : XAML MGUI vers `UIScreenDocument` (`Parse`, `ParseFile`)
- `UIScreenXamlSerializer` : `UIScreenDocument` vers XAML (`Serialize`). Le parser conserve l'`XDocument` source et le formatage de départ dans le document, et la sérialisation corrige cet arbre en place : commentaires, déclarations de namespace et espaces non touchés sont préservés (`UIScreenXamlSourceWriter`)
- `UIScreenValidator` : validation du document (`Validate` renvoie des `UIScreenValidationError`)
- l'écriture sur disque est faite par `UIScreenDocumentFileWriter.Write` (namespace `Session`) : rejoue les octets d'origine si le document n'a pas changé sémantiquement (`UIScreenSemanticSnapshot`), sinon sérialise et remet le BOM d'origine

Cette couche ne stocke pas l'état d'édition courant ni la preview runtime.

### 2.4 Runtime Preview Adapter

Type : `UIScreenPreviewBuilder` (`Preview/`).

Responsabilité :
- `CreatePreviewMarkup` : sérialise le document et, si la racine n'est pas un `Window`, l'enveloppe dans un `Window` de preview (taille 1280x720 par défaut)
- `Build` / `BuildWithMapping` : charge ce XAML via `XAMLParser.LoadRootWindow` ; `BuildWithMapping` renvoie aussi `DocumentNodeId -> MGElement`, en nommant chaque élément `_cse_<guid N>` (`NodeIdNamePrefix`)
- avec un `UIScreenAsset`, charge le fichier de données design-time (ADR-0038) et le pose comme `WindowDataContext` ; une erreur est renvoyée par `designTimeDataError` sans lever
- en design-time (`UIDesignModeContext.IsDesignTime`), injecte un texte d'exemple (`UIScreenMockDataContext`) dans les `TextBlock`, `TextBox` et `Button` sans texte

Cette couche ne modifie pas le document et n'est pas une source de vérité secondaire. Le mapping nœud -> contrôle runtime n'est qu'un index de preview.

### 2.5 Editor Services

Namespace `CasaEngine.EditorServices.ScreenEditor`, sans contrôle UI.

- `UIScreenEditorSession` (`Session/`) : asset courant, chemin XAML, `Document`, `IsDirty`, `SelectedNodeId`, `PreviewMarkup`, `DesignTimeDataContext`, `LastErrorMessage` ; `Open`, `Reload`, `Save`, `UpdateDocument`, `SetSelection`. Elle ne produit que du texte de preview, pas de fenêtre MGUI. Dans le dépôt, seuls des tests (`CasaEngine.Tests/ScreenEditor`) l'utilisent : les panneaux de l'éditeur ne s'en servent pas (voir 2.6)
- `UIScreenSelectionService` (`Selection/`) : sélection simple et multiple (`Select`, `AddToSelection`, `RemoveFromSelection`, `ToggleSelection`, `SetMultiSelection`) et événements `SelectionChanged` / `MultiSelectionChanged`
- `UICommandStack` (`Commands/`) : enveloppe un `EditorHistoryStack` (`BeginTransaction`, `CommitTransaction`, `Execute`, `Undo`, `Redo`) ; commandes `IUIScreenCommand` : `AddNodeCommand`, `RemoveNodeCommand`, `DuplicateNodeCommand`, `PasteNodeCommand`, `MoveChildCommand`, `RenameNodeCommand`, `SetPropertyCommand`, `ApplyConstraintCommand`, `CompositeCommand`
- registres : `UIControlRegistry` (toolbox), `UIPropertyRegistry` (inspector), `UIScreenNodeFactory`, `UIScreenTemplateLibrary`, `UIScreenNodeNames`, `DesignConstraint`

### 2.6 Editor UI

Projet `CasaEngine.Editor`, `Controls/` : `UIScreenHierarchyPanel`, `UIScreenInspectorPanel`, `UIScreenPreviewPanel`, `UIScreenToolboxPanel`. `GameEditor` les relie (sélection partagée `UIScreenSelectionService`, une pile `UICommandStack` par panneau de screen, créée sur un `EditorHistoryContext` de type `UIScreen`).

Le panneau de preview porte lui-même le document courant : il charge l'asset, parse le XAML (`UIScreenXamlParser`), reconstruit la preview (`BuildWithMapping`), surveille les fichiers `.uiscreen` et XAML pour recharger, et sauvegarde par `TrySaveDocument` (`UIScreenDocumentFileWriter.Write`, mêmes garanties que `UIScreenEditorSession.Save`).

Cette couche ne persiste pas le XAML elle-même hors de `UIScreenDocumentFileWriter`, et agit sur le document par les commandes de `UICommandStack`.

## 3. Dépendances

Graphe cible :

- `Screen Asset` -> aucune dépendance vers les autres couches du screen editor
- `Screen Document Model` -> aucune dépendance vers le runtime MGUI ni l'UI
- `XAML Serializer / Parser` -> dépend de `Screen Document Model`
- `Runtime Preview Adapter` -> dépend de `Screen Document Model` et du serializer (`UIScreenPreviewBuilder` prend un `UIScreenXamlSerializer`), plus de MGUI (`MGDesktop`, `XAMLParser`)
- `Editor Services` -> dépendent de `Screen Asset`, `Screen Document Model`, parser/serializer, preview adapter
- `Editor UI` -> dépend des Editor Services

```text
Screen Asset
Screen Document Model
    ^            ^
    |            |
XAML Serializer  Runtime Preview Adapter
          ^      ^
           \    /
         Editor Services
               ^
               |
            Editor UI
```

Interdit :
- `Screen Document Model` -> runtime MGUI ou Editor UI
- `Screen Asset` -> Runtime Preview Adapter
- `Editor UI` -> contrôles runtime MGUI comme source de vérité d'édition
- `Runtime Preview Adapter` -> Editor UI

> **Unverified:** la règle « l'Editor UI n'appelle pas le serializer pour muter le document » : `UIScreenPreviewPanel` et `GameEditor` instancient `UIScreenXamlParser` / `UIScreenXamlSerializer` (chargement, sauvegarde, presse-papiers de nœuds) ; aucun outil du dépôt ne vérifie la règle.

Conséquences :
- un clic dans la preview ne modifie pas un contrôle runtime : la preview sélectionne un `DocumentNodeId`
- toute sauvegarde passe par le document puis par le serializer

## 4. Flux

### 4.1 Ouverture (panneau de preview)
1. l'utilisateur ouvre un `UIScreenAsset`
2. le XAML source est résolu et parsé en `UIScreenDocument`
3. le panneau de preview devient propriétaire du document courant
4. la preview est reconstruite (`BuildWithMapping`), hiérarchie et inspector affichent le document

### 4.2 Édition
1. l'action vient de la hiérarchie, de l'inspector ou de la preview
2. elle devient une commande exécutée sur `UICommandStack`, qui modifie le document
3. `GameEditor.RefreshScreenPanelsAfterCommand` recharge la preview complète depuis le document (`LoadDocumentDirectly`)

Exception pour l'édition d'une propriété dans l'inspector (`UIScreenInspectorPanel.PropertyModified`) : `UIScreenPreviewPanel.TryApplyPropertyUpdate` applique la valeur directement à l'`MGElement` de la preview via `MGElementPropertyApplier` (`Opacity`, `IsVisible`, `IsEnabled`, `Width`, `Height`, `Text` d'un `MGTextBlock` ou `MGTextBox`, `WrapText`, `FontSize`, `IsChecked`, `Orientation`, `SourceName`). Si la propriété ou l'élément n'est pas pris en charge, la preview est reconstruite (`RefreshPreviewOnly`). Le document reste la source de vérité dans les deux cas.

Règles d'interaction :
- un drag de preview (déplacement ou resize) produit une seule commande à la fin du drag (`UIScreenPreviewPanel.OnPreviewDragEnd` puis `GameEditor.OnScreenNodeMoveRequested` / `OnScreenNodeResizeRequested` ; le resize est un `CompositeCommand` "Resize")
- une saisie texte dans l'inspector est regroupée en une transaction (`BeginTransaction` / `CommitTransaction` dans `UIScreenInspectorPanel`)
- les autres modifications (propriété, renommage, suppression, duplication, collage) sont une commande unitaire exécutée immédiatement

### 4.3 Sauvegarde
1. le document courant est récupéré
2. `UIScreenDocumentFileWriter.Write` écrit le XAML (voir 2.3)
3. la session ou le panneau repasse en non dirty si l'écriture réussit

## 5. Règles de séparation

- Toute nouvelle feature choisit explicitement sa couche avant d'être codée.
- Une donnée qui doit survivre à open/save/reload appartient au document ou à l'asset, pas à la preview.
- Une donnée propre à l'affichage ou à l'interaction immédiate appartient à la session ou à l'UI, pas au document sérialisé.
- La preview est reconstruite intégralement après une commande, sauf le patch direct des propriétés listées en 4.2.
- Le mapping runtime -> `DocumentNodeId` sert d'index de preview, pas de source métier.
