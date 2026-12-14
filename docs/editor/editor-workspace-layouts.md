# Panels contextuels dans CasaEngine.Editor

> **Status:** Implemented
> **Verified against:** `6d3557a9`
> **Summary:** The fixed MGUI editor shell (menu bar, status bar, dock host, one persisted layout per project) whose Hierarchy, Inspector and Toolbox panels change their content with the active document, and how a document opens in it.
> **Code:** `EditorShellLayoutBuilder`, `EditorContextService`, `ContextualDockPanelHost`, `ContextualPanelDefinition`, `ContextualToolPanelRegistry`, `EditorDocumentKind`

## Résumé

`CasaEngine.Editor` n'utilise pas de layout spécial par type d'éditeur. Le shell MGUI est stable :
- barre de menus
- status bar
- `MGDockHost`
- un seul layout persisté par projet

Les panneaux dockables principaux sont sémantiques (ids dans `EditorPanelIds`) :
- `Hierarchy`
- `Inspector`
- `Toolbox`
- `Content Browser`
- `Output / Logs`

Le contenu de `Hierarchy`, `Inspector` et `Toolbox` change selon le document actif, mais leur emplacement dans le shell ne change pas.

## Layout shell par défaut

`EditorShellLayoutBuilder.CreateDefaultLayout` construit :
- gauche : `Hierarchy` et `Toolbox` (onglets, `Hierarchy` actif)
- centre : zone document
- droite : `Inspector`
- bas : `Content Browser` et `Output / Logs` (onglets, `Content Browser` actif)

Le document `World Viewport` est le document ouvert par défaut dans la zone centrale.

## Contexte global

Le shell s'appuie sur un `EditorContextService` qui projette :
- le document actif (`EditorDocumentContext` : `Kind`, `Id`, `DisplayName`, `Payload`)
- la sélection active (`EditorSelectionState` : type, élément principal, nombre d'éléments, résumé)

Le contexte global ne remplace pas les services locaux de chaque éditeur.
Il sert de couche de coordination pour les panels contextuels.

## Panels contextuels par document

`GameEditor` enregistre, par rôle (`EditorPanelRole` : `Hierarchy`, `Inspector`, `Toolbox`) et par `EditorDocumentKind`, une `ContextualPanelDefinition` (contenu et rafraîchissement) dans un `ContextualDockPanelHost`. Le contenu affiché est celui du document actif ; un rôle sans enregistrement pour le document actif affiche un message d'état vide.

| Document | Hierarchy | Inspector | Toolbox |
| --- | --- | --- | --- |
| `World` | entités du monde (`EntitiesPanel`) | détails d'entité (`EntityDetailsPanel`) | — |
| `UIScreen` | `UIScreenHierarchyPanel` | `UIScreenInspectorPanel` | `UIScreenToolboxPanel` |
| `Material` | `MaterialHierarchyPanel` | `MaterialInspectorView` | — |
| `Entity` | `EntityAssetHierarchyPanel` | inspecteur d'asset entité | — |
| `Sprite` | hiérarchie sprite | inspecteur sprite | toolbox sprite |
| `Particle` | hiérarchie particules | inspecteur particules | toolbox particules |
| `TileMap` | `TileMapHierarchyPanel` | inspecteur tile map | toolbox tile map |
| `Animation2d` | — | inspecteur Animation2D | — |
| `AssetPreview` | — | détails du fichier (modèle glTF, image, cube map, police bitmap, carte binaire carrée) | — |
| `StaticModel` | — | détails du `.staticModel` | — |
| `AnimationClip` | — | options et métriques du `.skeletonAnim` | — |
| `Texture` | — | échantillonneur du `.texture` | — |
| `Sound` | — | paramètres du `.sound` | — |
| `Cutscene` | outliner de cutscene | détails de cutscene | — |

`AudioMixer` existe dans `EditorDocumentKind` sans enregistrement de panel contextuel. `ContextualToolPanelRegistry` déclare en plus des panneaux d'outil liés à un document : `panel_animation2d_timeline` pour `Animation2d` et `panel_cutscene_timeline` pour `Cutscene`.

### World

Il n'existe qu'un document `World`. Double-cliquer un fichier `.world` dans le `Content Browser` charge ce world dans le `World Viewport` à la place du world courant (`GameEditor.OpenWorldAsset`) :
- le fichier doit être déclaré dans le catalogue d'assets du projet, sinon un avertissement est loggué et rien ne change ;
- une session Play en cours est d'abord stoppée ;
- si le world courant a des modifications non enregistrées, la boîte `Open World` propose : Save enregistre le projet puis ouvre, Don't Save ouvre en abandonnant les modifications, Cancel ne fait rien ([editor-message-boxes.md](editor-message-boxes.md)) ;
- rouvrir le world déjà chargé active seulement le `World Viewport` ;
- le world est chargé avant que le courant soit vidé : un world qui ne se charge pas laisse l'éditeur intact ;
- l'historique undo/redo du world, les modifications de game mode en attente et la sélection du world précédent sont vidés ;
- le world de démarrage du projet (`FirstWorldLoaded`) ne change pas.

## Persistance

Le layout est persisté par projet dans `.casaeditor/layout.editor.json` (`GameEditor`). L'état de vue du viewport monde est dans un fichier compagnon du même dossier : voir [editor-2d-viewport.md](editor-2d-viewport.md).

## Points d'extension

Pour ajouter un nouvel éditeur :

1. Ajouter un nouveau `EditorDocumentKind`
2. Publier le document actif dans `EditorContextService` (`SetActiveDocument`)
3. Publier la sélection active dans `EditorContextService` (`SetSelection`)
4. Enregistrer les `ContextualPanelDefinition` adaptées pour `Hierarchy`, `Inspector` et/ou `Toolbox`
5. Ajouter le document correspondant à la zone document du dock si nécessaire

Le shell docking n'a pas besoin d'être reconfiguré pour ce nouveau type d'éditeur.

## Limites actuelles

- La multi-sélection reste simple : seul le compteur de sélection est exposé au shell (`EditorSelectionState.Count`).
- Un document dynamique restauré depuis un layout persisté n'affiche son contenu complet que si son preview/inspector a été recréé dans la session courante ; sinon le panneau affiche « Panel unavailable: <id> ».
