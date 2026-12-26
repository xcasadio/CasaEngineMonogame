# Proposal

## Why

La vérification des défauts bloquants (rapports du 2026-12-23, écrits sur `500834751` et relus dans le code sur `b903bb613`) laisse douze défauts qui font perdre du travail dans l'éditeur ou y écrivent une valeur fausse sans le dire. Chacun s'atteint par un geste ordinaire : annuler, supprimer, enregistrer, créer un projet, importer.

Faits vérifiés dans le code :

| Défaut | Ce qui se passe | Où |
|---|---|---|
| S24-D27 | Annuler la première pose d'une propriété d'écran laisse une valeur nulle, écrite comme attribut vide (`Width=""`). MGUI la refuse, l'aperçu échoue, et l'échec retire le document du panneau : l'écran ne s'enregistre plus. | `UIScreenXamlSerializer.cs:75` et `:478`, `UIScreenPreviewPanel.cs:733-757` |
| N1 | Supprimer ou couper la racine vide le document ; même perte ensuite. | `UIScreenHierarchyPanel.cs:481-513`, `GameEditor.cs:2570-2593` |
| S24-D29 | Ajouter un contrôle sans sélection quand la racine est une feuille n'insère rien, sans message ; l'annulation vide alors le document. | `UIScreenNodeFactory.cs:60-82`, `AddNodeCommand.cs:74` |
| S24-D1 | Rétablir un ajout, une duplication ou un collage crée de nouveaux nœuds. Les commandes suivantes de la pile visent les anciens : elles sont sans effet, et l'écran passe pour enregistré. | `AddNodeCommand.cs`, `DuplicateNodeCommand.cs`, `PasteNodeCommand.cs` |
| S24-D2 | Un fichier d'écran modifié par un autre programme est rechargé par-dessus les modifications non enregistrées. | `UIScreenPreviewPanel.cs:824-882` |
| S29-D4 | La touche Suppr est lue comme un état. Tenue, elle supprime la sélection, puis le parent sélectionné ensuite, à chaque image. | `GizmoTool/Gizmo.cs:411-414`, `EditorViewportGizmoController.cs:541` |
| S29-D26 | `GetYawPitchRoll` ne rend pas les angles donnés à `CreateFromYawPitchRoll` : l'identité se lit (1,571 ; 0 ; 1,571). Modifier un angle dans l'inspecteur réécrit les autres avec des valeurs fausses. | `QuaternionExtension.cs:7-50`, `TransformComponentEditor.cs:54` |
| S15-D24 | Rouvrir un sprite modifié recharge le fichier : le test lit `IsDirty` au lieu de `IsModified`. | `GameEditor.cs:6557`, `SpriteAssetInspectorPanel.cs:65-68` |
| S28-D1 | Un fichier verrouillé ou en lecture seule pendant l'enregistrement du monde ferme l'éditeur : seule `InvalidOperationException` est interceptée. | `GameEditor.cs:3094-3110`, `:3282-3305` |
| S28-D2 | Après plus de 100 commandes, tout annuler ramène la révision à 0 : un document modifié passe pour enregistré. | `EditorHistoryStack.cs` (`CurrentRevision`, `PushExecutedCommand`) |
| S28-D4 | Activer l'onglet d'un sprite active le document du monde : Ctrl+Z et Ctrl+S agissent sur le monde. | `GameEditor.cs:4809-4910` |
| S31-D2 | Annuler une suppression efface, sans rien dire, un fichier ou un dossier recréé entre-temps au même endroit. | `ContentBrowserTrashService.cs:90-116` |
| S07-D14 | New Project réécrit le monde, le catalogue et le projet d'un dossier déjà occupé. | `EditorProjectAuthoringService.cs:76-148` |
| S09-D24 | Importer `wood.jpg` à côté de `wood.png` réécrit `wood.texture`, qui servait l'autre image. | `EditorAssetImportService.cs:948-1073` |

N1 et S24-D29 ont la même cause que S24-D27 et sont comptés avec lui.

La lecture pour ce plan a montré un prolongement de S31-D2. `EditorHistoryStack.Undo` passe l'entrée dans la pile de rétablissement même quand l'opération a échoué. Un simple refus de restaurer laisserait donc Ctrl+Y remettre à la corbeille le **nouveau** fichier, par-dessus l'ancien qui y est conservé. Le correctif doit couvrir ce cas.

## What Changes

Décisions de l'auteur du 2026-12-23, reprises telles quelles :

- **Racine d'écran** (S24-D29, N1) : refuser l'ajout dans une racine feuille sans sélection ; refuser de supprimer ou de couper la racine.
- **Changement externe d'un écran** (S24-D2) : garder les modifications non enregistrées et avertir ; avertir aussi avant qu'un enregistrement écrase la version externe.
- **Rotation** (S29-D26) : corriger la méthode publique `GetYawPitchRoll` sur place, même signature.
- **Avertissement avant écrasement** (S24-D2) : une boîte Oui / Non « le fichier a changé, l'écraser ? » ; sans personne devant l'écran (automatisation, pilotage à distance), l'enregistrement est refusé avec une erreur.
- **New Project** (S07-D14) : refuser un dossier qui contient déjà un projet, c'est-à-dire `AssetInfos.json`, `DefaultWorld.world` ou un fichier de projet du même nom.
- **Restauration** (S31-D2) : quand la destination existe, restaurer sous un nom libre et le dire dans un message, sans rien écraser (`design.md`, décision 10, qui remplace le refus décidé d'abord).

Corrections sans choix à faire :

- Une propriété d'écran absente n'est plus écrite. Un aperçu qui échoue garde le document.
- Rétablir un ajout, une duplication ou un collage remet les mêmes nœuds.
- La suppression au clavier demande un nouvel appui et le focus clavier de la vue.
- Un sprite modifié garde ses modifications à la réouverture, et son onglet active son document.
- Une erreur de fichier à l'enregistrement est signalée sans fermer l'éditeur.
- L'état « modifié » reste juste au-delà de la capacité de l'historique.
- Un import de texture ne réécrit plus le `.texture` d'une autre image.

**Changement de comportement public** : `GetYawPitchRoll` rend d'autres valeurs, les bonnes. Son seul appelant dans le dépôt est `TransformComponentEditor`.

### Hors périmètre

- Les défauts non bloquants des trois rapports.
- La réparation des écrans ou des mondes déjà enregistrés avec une valeur fausse.
- La réimportation d'une texture qui remet l'échantillonneur de son propre `.texture` à `AnisotropicWrap` (défaut voisin, vu en lisant S09-D24).
- La réécriture des `.tileMap` et `.tileset` par un import Tiled (D26 de l'audit des assets).

## Capabilities

### New Capabilities

- `editor-documents`: état modifié, enregistrement et activation des documents de l'éditeur.
- `world-editing`: suppression au clavier et édition de la rotation dans l'éditeur de monde.
- `content-browser`: restauration depuis la corbeille de l'éditeur.
- `project-creation`: création d'un projet depuis le lanceur.
- `asset-import`: noms des fichiers créés par l'import d'une texture.

### Modified Capabilities

- `screen-editor`: annulation et rétablissement, protection de la racine, aperçu en échec, changement externe.

## Impact

- **Éditeur** : `GameEditor.cs`, `UIScreenPreviewPanel.cs`, `UIScreenHierarchyPanel.cs`, `EditorViewportGizmoController.cs`, `EditorViewportGizmoInput.cs`, `TransformComponentEditor.cs`, `ContentBrowserPanel.cs`, `ContentBrowserTrashService.cs`, `FileOperationService.cs`, `ProjectLauncherWindow.cs`.
- **Services d'édition** : `ScreenEditor/` (sérialiseur, commandes, fabrique, instantané sémantique), `EditorHistoryStack.cs`, `EditorProjectAuthoringService.cs`, `EditorAssetImportService.cs`.
- **Outil gizmo** : `GizmoTool/Gizmo.cs`.
- **Runtime** : `QuaternionExtension.cs` seulement.
- **Formats** : aucun changement. Un attribut XAML vide que l'éditeur écrivait à tort n'est plus écrit.
- **Taille** : M. 17 tâches, la plupart petites ; S24-D1 et S24-D2 sont les deux plus grosses.
- **Ordre** (décision de l'auteur du 2026-12-23) : ce changement passe en premier, après la fusion de `fix/editor-camera-near-plane` dans `main`. Cette branche touche `EditorViewportGizmoController.cs` (tâche 2.1) : les numéros de ligne sont à relire après sa fusion. Viennent ensuite `fix-shadow-casters-and-content`, puis `fix-child-entity-world-pose`.

## Documentation Impact

- **Engine** : aucun. `GetYawPitchRoll` n'est cité dans aucun guide de `docs/engine/`.
- **Editor** : `ui-screen-editor/` (`xaml-support-matrix.md`, `screen-authoring-conventions.md`, `architecture.md`), `ui-screens-editor.md`, `world-editing.md`, `editor-inspector.md`, `editor-history.md`, `editor-shell.md`, `sprites-editor.md`, `content-browser.md`, `gameplay-csproj-scaffolding.md`, `scripting-and-coroutines-editor.md`, `assets-editor.md`, `editor-remote-control.md`.
- **Architecture** : `ui-screens.md`, `world-editing.md`, `editor-shell.md`, `sprites.md`, `scripting-and-coroutines.md`, `assets.md`, là où ils décrivent un de ces défauts.
- **Tutorials** : `first-world-in-the-editor.md`, si l'étape New Project est touchée par le refus ; à relire dans la tâche 4.2.
- **ADR** : un, pour la valeur rendue par `GetYawPitchRoll` (API publique).
- **Screenshots** : celle de l'inspecteur montre une rotation fausse (`world-editing.md:153`) ; à refaire dans la tâche 2.2.
- **Examples** : aucun.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` à chaque tâche qui touche un document ; `doc-verifier` à la fin.
