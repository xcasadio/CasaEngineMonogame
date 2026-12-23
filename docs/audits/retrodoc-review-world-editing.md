# Revue du système S29 — Édition du monde

- Date : 2026-12-23
- Commit lu : `297800529`
- Objet : audit de revue du système S29, Édition du monde, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.53). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S29 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier :**
- `CasaEngine.Editor/Controls/EntityDetailsPanel.cs` (1600 lignes), `CasaEngine.Editor/Controls/EntitiesPanel.cs` (945).
- `CasaEngine.Editor/Controls/ComponentEditors/` : `ComponentEditorRegistry.cs` (49), `ComponentEditorBase.cs` (236), `GenericComponentEditor.cs` (21), `TransformComponentEditor.cs` (62), `CameraComponentEditor.cs` (50), `LightComponentEditor.cs` (46), `StaticModelSubMeshComponentEditor.cs` (58), `PhysicsComponentEditor.cs` (218), `StaticModelComponentEditor.cs` (193), `CutsceneBindingComponentEditor.cs` (315).
- `CasaEngine.Editor/Inspector/` : `EditorInspectorValueWriter.cs` (78), `EditorInspectorOptions.cs` (112), `DocumentInspectorHistory.cs` (219).
- `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs` (837), `EditorViewportGizmoInput.cs` (111), `EditorCameraPilotSession.cs` (414).
- Chemin d'écriture hors liste de la fiche, lu parce qu'il porte les modifications du monde : `CasaEngine.Editor/Runtime/EditorWorldOperations.cs` (574), `CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs` (226), `GizmoTransformableAdapter.cs` (37), `CasaEngine.EditorServices/EditorWorldEditingService.cs` (123), `CasaEngine.EditorServices/EntityWorldPlacement.cs` (36).
- `GizmoTool/` : `TransformationEventArgs.cs` (15), `ITransformable.cs` (15), `GizmoTools.csproj`.

**Lu en partie :**
- `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (3232) : lignes 184-360, 561-930, 1127-1215, 1600-1919, 2133-2160, 2635-2651, 2990-3232.
- `GizmoTool/Gizmo.cs` (1476) : lignes 1-30, 163-200, 330-729, 769-790, 990-1476.
- `CasaEngine.Editor/Runtime/EditorViewportCameraController.cs` (350) : lignes 225-349 ; `EditorViewport2dCameraController.cs` (263) : lignes 110-262.
- `CasaEngine.Editor/GameEditor.cs` (12191) : 677-691 (menu Edit), 725-740, 2396-2565 (annuler, dupliquer, copier, couper, coller), 2991-3053 (`SaveCurrentProject`), 3570-3585, 4405-4422, 4805-4822, 7620-7775 (sélection), 7908-7984 (raccourcis).
- `CasaEngine.Editor/History/EditorHistoryService.cs` : 112-148, 200-226.
- Preuves d'usage hors périmètre : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` 20-49, 210-235 ; `EditorProjectAuthoringService.cs` 150-175 ; `CasaEngine/Framework/Scene/Entities/EntityReference.cs` 1-80 ; `World.cs` 1539-1594 ; `Entity.cs` 290-331 ; `SceneComponent.cs` 113-222 ; `InputComponent.cs` 55-90 ; `InputRouter.cs` 160-225 ; `ViewInputContext.cs` ; `OverlayViewPipeline.cs` 40-140 ; `MGUI/MGUI.Core/UI/MGTextBox.cs` 170-200 ; `MGTextBlock.cs` 857-871, 1807-1821 ; `docs/decisions/0196-backfill-drag-n-drop.md` 1-17 ; `docs/editor/editor-inspector.md` 10-20 ; `docs/editor/viewport-camera-controls.md` (recherche par mots-clés) ; `CasaEngine.Tests/Editor/EditorWorldOperationsTests.cs` (recherche par mots-clés) ; `jq` sur les `.world` de `Projects/` et `CasaEngine.Demos/`.

**Non lus :** voir section 6.

## 1. Défauts de code

Constats déjà consignés qui touchent ce périmètre, non réécrits :
- `retrodoc-review-world-and-entities.md` D1 (`SceneComponent.Orientation` additionne les quaternions) et D2 (`Position` et `Scale` ignorent la rotation et l'échelle du parent). Le gizmo lit et écrit `Position`, `Orientation`, `Scale` (`GizmoTransformableAdapter.cs:16-32`) et l'annulation d'un glisser rejoue ces valeurs (`EditorViewportGizmoController.cs:670-681`) : sur une entité enfant, le déplacement et son annulation héritent de ces deux défauts.
- `retrodoc-review-world-and-entities.md` D18 (les entités enfants ne sont pas écrites) : la conséquence pour l'éditeur du monde est D5 ci-dessous ; son hypothèse « l'éditeur du monde ne crée peut-être pas d'enfants persistants » est tranchée par D5.
- `retrodoc-review-world-and-entities.md` D24 (la copie d'une entité enfant garde le `Parent`) : le duplicata de la Hierarchy y est cité.
- `retrodoc-review-materials-and-shaders.md` D21 (balises `[b]` affichées) : le chemin de l'Inspector du monde n'est pas concerné (point 15 de la section 4).

### D1 — Une entité du monde qui référence un asset `.entity` ne sauvegarde que sa pose : renommage, composants et propriétés sont perdus
- Gravité : bloquant (perte de données)
- Fichier : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:217-235`, `:35-40` ; `CasaEngine/Framework/Scene/Entities/EntityReference.cs:56-67`
- Symbole : `EditorEntityJsonSerializer.SaveEntityReference`, `SaveWorld`, `EntityReference.Load`
- Preuve :
  - `if (entityReference.AssetId == Guid.Empty) { … SaveEntity(entityReference.Entity, entityNode); … } else { node.Add("name", entityReference.Name); … initialLocalTransformNode … }` (221-234) ;
  - seule la pose est recopiée avant l'écriture : `entityReference.InitialLocalTransform.CopyFrom(entityReference.Entity.RootComponent.LocalTransform);` (39) ;
  - au chargement : `Entity = assetContentManager.LoadCopy<Entity>(AssetId).Clone();` puis `Entity.Name = Name;` (`EntityReference.cs:58-63`).
- Faits :
  - Les éditions de la Hierarchy et de l'Inspector agissent sur `Entity` (`EditorWorldOperations.RenameEntity` : `entity.Name = name;`, `EditorWorldOperations.cs:324` ; `AddComponent`, `SetProperty`, etc.), jamais sur l'`EntityReference`.
  - `rg "Reference\.Name\s*="` ne trouve qu'une affectation, dans `EntityReference.CreateFromAssetInfo` (`EntityReference.cs:74`) : rien ne recopie le nom de l'entité dans la référence ; `World.cs` ne s'abonne pas à `NameChanged` (`rg NameChanged` vide).
  - Pour une telle entité, la sauvegarde n'écrit que `asset_id`, `name` (celui de la référence, donc l'ancien) et la pose. Le renommage, les composants ajoutés et les propriétés changées dans l'Inspector disparaissent au rechargement, sans message.
  - Les données en contiennent : `jq` compte 4 références non vides dans `CasaEngine.Demos/Content/EditorWorld/EditorWorld.world` (monde de la démo `EditorWorldDemo`) et 4 dans `Projects/SampleProject/DefaultWorld.world`.
- Hypothèses : aucune vue de l'éditeur ne signale qu'une entité est une instance d'asset ; non cherché au-delà des trois panneaux lus.

### D2 — Supprimer puis annuler, ou reparenter, une entité qui référence un asset la change en entité inline et la met en fin de liste
- Gravité : bloquant (l'annulation ne rend pas l'état d'avant : le fichier sauvegardé change)
- Fichier : `CasaEngine.EditorServices/EditorWorldEditingService.cs:105-122`, `CasaEngine/Framework/Scene/World/World.cs:1569-1585`, `CasaEngine.Editor/Runtime/EditorWorldOperations.cs:89-109, 205-224`
- Symbole : `EditorWorldEditingService.EnterWorld`, `World.RemoveEntityImmediate`, `EditorWorldOperations.DeleteEntity`, `MoveEntity`
- Preuve :
  - sortie : `_entityReferences.Remove(entityReference);` (`World.cs:1584`) ;
  - retour : `world.AddEntityReferenceImmediate(new EntityReference { Name = entity.Name, Entity = entity }, entity);` (`EditorWorldEditingService.cs:118`), donc `AssetId = Guid.Empty` (valeur par défaut, `EntityReference.cs:14`) ;
  - `MoveEntity` passe par `LeaveWorld` puis `EnterWorld` (`EditorWorldOperations.cs:222-223`) ; `WorldViewportPanel.DeleteEntities` et l'annulation de `DropAssets` aussi (`WorldViewportPanel.cs:1898, 1907, 1657, 1666`).
- Faits :
  - Après « Delete » puis Ctrl+Z, ou après un reparentage vers une autre entité puis retour à la racine, l'entité revient avec une référence neuve sans `asset_id` : la sauvegarde l'écrit en entier (`SaveEntityReference`, branche `AssetId == Guid.Empty`) et le lien avec le `.entity` est perdu.
  - La référence est ajoutée en fin de `_entityReferences` (`World.cs:1542`) : l'ordre des entités du fichier change aussi. Pour un enfant, `parent.AddChild(entity)` (`EditorWorldEditingService.cs:114`) le met aussi en dernier.
  - Ce qui est bien rendu : le même objet `Entity`, donc ses composants, ses enfants et ses ids ; les drapeaux actif et visible de l'entité elle-même (`EntityWorldPlacement.cs:27-35`) ; la sélection, par le rappel `select` (`EditorWorldOperations.cs:102, 107`).
  - `EditorWorldOperationsTests.cs` ne contient aucun cas avec `AssetId` (`rg AssetId` vide).
- Hypothèses : les drapeaux des enfants de l'entité supprimée ne sont pas sauvés par `EntityActivationFlags.Of(entity)` (une seule entité) ; non vérifié.

### D3 — Un `.entity` déposé dans le viewport devient une copie inline : la référence créée est jetée
- Gravité : question (aucune règle lue ne dit si une instance déposée doit garder sa référence)
- Fichier : `CasaEngine.Editor/Controls/WorldViewportPanel.cs:1849-1865, 1645-1658`
- Symbole : `WorldViewportPanel.CreateEntityAssetEntity`, `DropAssets`
- Preuve : `var entityReference = EntityReference.CreateFromAssetInfo(assetInfo, _editorRuntime.AssetContentManager); var entity = entityReference.Entity;` (1851-1852), puis seule `entity` est gardée et entre par `new EntityWorldPlacement(createdEntities[index], null)` (1648), qui crée une référence sans `asset_id` (D2).
- Faits : `CreateFromAssetInfo` remplit `AssetId` (`EntityReference.cs:73`), mais cette référence n'atteint jamais le monde. Une modification ultérieure du `.entity` ne touche pas l'instance déposée.
- Hypothèses : ADR-0196 E5 (statut `Proposed`, recopié d'un plan sans vérification du code, `0196-backfill-drag-n-drop.md:9`) décrit un dépôt « through `EntityReference.CreateFromAssetInfo` », ce qui laisse penser qu'une référence était voulue. Les classes `IAssetDropHandler` et `EntityAssetDropHandler` qu'il nomme n'existent pas dans le code (`rg -l EntityAssetDropHandler` vide).

### D4 — La touche Suppr tenue supprime une entité à chaque frame et remonte jusqu'à la racine
- Gravité : bloquant (suppressions non voulues, en cascade ; annulables une par une)
- Fichier : `GizmoTool/Gizmo.cs:411-414, 769-772` ; `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:415, 541-556` ; `CasaEngine.Editor/Controls/WorldViewportPanel.cs:1889, 1901`
- Symbole : `Gizmo.Update`, `Gizmo.IsDeleteKeyPressed`, `EditorViewportGizmoController.OnGizmoDeleteSelectionChanged`, `WorldViewportPanel.DeleteEntities`
- Preuve :
  - `return _currentKeys.IsKeyDown(Keys.Delete);` (`Gizmo.cs:771`) : l'état de la touche, pas un nouvel appui ;
  - `if (IsDeleteKeyPressed()) { DeleteSelectionEvent?.Invoke(this, _selection); }` à chaque `Update` actif (411-414) ;
  - après une suppression unique, la sélection devient le parent : `Entity nextSelection = deletions.Count == 1 ? deletions[0].Parent : null;` (`WorldViewportPanel.cs:1889`), puis `ApplySelection(nextSelection)` (1901).
- Faits :
  - Tant que Suppr est tenue et que le pointeur est sur la vue, chaque frame supprime la sélection courante ; pour une entité enfant, la frame suivante supprime son parent, et ainsi de suite jusqu'à une racine. Chaque suppression est une entrée d'historique distincte.
  - `Gizmo.Update` reçoit l'état clavier de la fenêtre (`EditorViewportGizmoController.cs:347, 415`), qui n'est pas filtré par le focus : `InputRouter` passe `routedSnapshot.KeyboardState` (`InputRouter.cs:193, 198`). Le test `isKeyboardFocused` du contrôleur ne protège que les touches W, E, R, O, I, P et Échap (353-383), pas Suppr.
- Hypothèses : avec le pointeur au-dessus du viewport et le clavier dans un champ de l'Inspector (`editorShellCapturesKeyboard`), Suppr supprime aussi l'entité sélectionnée ; `receivesInput` ne dépend pas de ce focus (`WorldViewportPanel.cs:805-818`). Non observé.

### D5 — « Add Entity » avec une entité sélectionnée crée un enfant qui n'est pas sauvegardé
- Gravité : bloquant (perte de données ; cause dans D18 de `retrodoc-review-world-and-entities.md`)
- Fichier : `CasaEngine.Editor/Controls/EntitiesPanel.cs:199, 315, 782-795` ; `CasaEngine.EditorServices/EditorWorldEditingService.cs:112-115`
- Symbole : `EntitiesPanel.AddEntity`, `EditorWorldOperations.AddEntity`
- Preuve : `CreateIconButton(EditorIcons.FilePlus, _ => AddEntity(_selectedEntity))` (199) et `menu.AddButton("Add Entity", _ => AddEntity(selectedEntity));` (315) ; `EditorWorldOperations.AddEntity(…, entity, parent, …)` (794) ; `parent.AddChild(entity);` (`EditorWorldEditingService.cs:114`).
- Faits : le bouton et le menu contextuel créent la nouvelle entité sous l'entité sélectionnée. D18 établit que `SaveEntity` n'écrit pas les enfants : l'entité, visible dans la Hierarchy et le viewport, disparaît au rechargement. Le duplicata d'une entité enfant (`DuplicateEntity(…, entity.Parent, …)`, `EntitiesPanel.cs:815`) est dans le même cas.
- Hypothèses : aucune.

### D6 — Le gizmo laisse `RasterizerState`, `BlendState` et `DepthStencilState` modifiés après son dessin
- Gravité : majeur (AGENTS.md §9.4)
- Fichier : `GizmoTool/Gizmo.cs:1121-1123, 1184-1185, 1213-1214, 1265`
- Symbole : `Gizmo.Draw`
- Preuve : `_graphics.RasterizerState = RasterizerState.CullCounterClockwise; _graphics.DepthStencilState = DepthStencilState.None; _graphics.BlendState = BlendState.Opaque;` (1121-1123), puis seulement `_graphics.DepthStencilState = DepthStencilState.Default;` (1265).
- Faits :
  - L'état d'entrée n'est jamais lu ni rendu : la sortie impose `CullCounterClockwise`, `Opaque` et `Default`.
  - `TransformGizmoComponent.DrawForView` n'enveloppe rien (`TransformGizmoComponent.cs:117-121`), ni `OverlayViewPipeline.RenderGizmos` (`OverlayViewPipeline.cs:137-138`). Les passes suivantes (axe, surcouche vectorielle, contour, UI, lignes 81-90) héritent de cet état.
  - `Draw` lève aussi `InvalidOperationException` si la vue ou la projection vaut l'identité (1125-1128), dans le chemin de dessin.
- Hypothèses : les passes suivantes posent peut-être leur propre état ; non lu (`Runtime/Overlays/` hors périmètre).

### D7 — Allocations à chaque frame pendant un glisser du gizmo : `TransformationEventArgs` et boxing
- Gravité : majeur (AGENTS.md §9.3)
- Fichier : `GizmoTool/TransformationEventArgs.cs:5-13`, `GizmoTool/Gizmo.cs:1349-1365`, `CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs:192-226`
- Symbole : `TransformationEventArgs`, `Gizmo.OnTranslateEvent`, `OnRotateEvent`, `OnScaleEvent`
- Preuve : `public class TransformationEventArgs { public readonly ValueType Value; … }` ; `TranslateEvent?.Invoke(transformable, new TransformationEventArgs(delta));` (1352) ; `adapter.Transformable.Position += (Vector3)e.Value;` (`TransformGizmoComponent.cs:196`).
- Faits : à chaque frame où la souris bouge pendant un glisser, une instance de classe et une boîte (`Vector3` ou `Matrix` en `ValueType`) par entité sélectionnée. `Gizmo.RaiseSelectionChanged` alloue aussi `_selection?.ToList()` (390), mais seulement à un changement de sélection. `TransformGizmoComponent.CurrentSelection` construit une liste LINQ à chaque lecture (123, 169-175) ; le contrôleur l'évite dans `IsHoveringHandle` (`EditorViewportGizmoController.cs:121`) mais la lit à chaque début de manipulation (628-635).
- Hypothèses : aucune.

### D8 — Dans les vues 2D, un glisser du gizmo n'est pas capturé : en sortant de la vue, la manipulation est perdue sans entrée d'historique
- Gravité : majeur (AGENTS.md §9.5, capture souris pour le drag)
- Fichier : `CasaEngine.Editor/Runtime/EditorViewport2dCameraController.cs:219-225` ; `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:337-345, 385-391, 422-425, 665-668`
- Symbole : `EditorViewport2dCameraController.Update`, `EditorViewportGizmoController.Update`, `CancelManipulation`
- Preuve :
  - en 2D, seul le bouton du milieu capture : `mouseState.MiddleButton == ButtonState.Pressed … activateView(true);` (2D, 219-224) ; en 3D, tout nouveau bouton capture (`EditorViewportCameraController.cs:244-247`) ;
  - le contrôleur du gizmo ne capture jamais (aucun appel à `activateView` ou `CaptureInput`) ;
  - pointeur hors de la vue et clavier ailleurs : `CancelManipulation();` (338) ; pointeur hors de la vue, clavier sur la vue : `return;` avant le test de relâchement (385-391) ;
  - `CancelManipulation` oublie la session sans remettre les poses (`_activeManipulation = null;`, 667).
- Faits :
  - Le gizmo écrit les poses pendant le glisser (`Gizmo.cs:629-658`, via `TransformGizmoComponent.GizmoTranslateEvent`). Si la session est abandonnée, ou si le relâchement a lieu hors de la vue et n'est jamais vu (`_previousMouseState` est mis à jour à chaque frame, 342-343, 388-389), l'entité reste déplacée sans entrée d'historique : ni Ctrl+Z ni l'état « modifié » ne la voient.
  - La même perte arrive quand la sélection change pendant un glisser : `SetSelectedTransformable` et `ResetWorld` appellent `CancelManipulation` (254, 281).
- Hypothèses : `IsPointerInputRoutedToView` rend faux dès que le pointeur sort de la vue non capturée (`WorldViewportPanel.cs:805-809`) ; son corps n'est pas lu.

### D9 — Ctrl+D, Ctrl+X et Ctrl+V dans le monde agissent sur le dernier écran d'UI actif ; aucun couper, copier, coller ou dupliquer d'entité par raccourci
- Gravité : bloquant (résultat faux : un document qui n'est pas affiché est modifié)
- Fichier : `CasaEngine.Editor/GameEditor.cs:2441-2548, 4405-4414, 7961-7976`
- Symbole : `GameEditor.ExecuteDuplicate`, `ExecuteCopy`, `ExecuteCut`, `ExecutePaste`, `ActivateWorldDocument`
- Preuve :
  - `if (_activeScreenPreviewPanel == null || !_screenSelection.SelectedNodeId.HasValue) return;` puis `commandStack.Execute(cmd);` (2449-2461), même chose pour couper (2498-2510) et coller (2523-2545) ;
  - `ActivateWorldDocument` (4405-4414) ne remet ni `_activeScreenPreviewPanel` ni `_screenSelection` à zéro ; seuls la fermeture du panneau (3580-3583) et le chargement d'un projet (734-735) le font.
- Faits :
  - Les quatre raccourcis et le menu Edit (685-690) ne traitent que les cinématiques et les nœuds d'écran d'UI. Aucun chemin ne copie, coupe, colle ou duplique une entité par raccourci (la duplication d'entité n'existe que par la Hierarchy, `EntitiesPanel.cs:200, 320`).
  - Après avoir sélectionné un nœud dans un écran d'UI puis activé le monde, Ctrl+D, Ctrl+X ou Ctrl+V modifient l'écran d'UI, dans sa pile d'historique ; `SaveDirtyScreenDocuments` (3007) l'écrira au Ctrl+S suivant.
- Hypothèses : aucune autre garde n'intercepte ces raccourcis quand le monde est actif ; `IsEditorShellCapturingKeyboard` (8209) n'est pas lu.

### D10 — Renommer depuis l'Inspector crée une entrée d'historique et reconstruit la Hierarchy à chaque caractère
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/EntityDetailsPanel.cs:342, 409-436` ; `MGUI/MGUI.Core/UI/MGTextBox.cs:194`
- Symbole : `EntityDetailsPanel.OnEntityNameChanged`
- Preuve : `_entityNameTextBox.TextChanged += OnEntityNameChanged;` (342) ; `ExecuteHistoryCommand("Rename Entity", …)` à chaque texte non vide différent (417-435) ; `TextChanged?.Invoke(this, new(Previous, Text));` à chaque changement du texte (`MGTextBox.cs:194`).
- Faits : taper « Crate » produit jusqu'à cinq entrées « Rename Entity » et cinq noms intermédiaires ; chaque `entity.Name = …` déclenche `EntitiesPanel.OnEntityNameChanged` → `RebuildTree()` (`EntitiesPanel.cs:434-437`). Aucun `BeginGesture` n'est ouvert. Le renommage de la Hierarchy, lui, passe par un dialogue et `EditorWorldOperations.RenameEntity` : une entrée (`EntitiesPanel.cs:836-842`).
- Hypothèses : aucune.

### D11 — Alt+clic (retrait de la sélection) ajoute l'entité la plus proche non sélectionnée
- Gravité : mineur (sélection fausse, sans effet sur les données)
- Fichier : `GizmoTool/Gizmo.cs:1009-1045`
- Symbole : `Gizmo.PickObject`
- Preuve : dans la boucle, `if (!_selection.Contains(entity)) { obj = entity; … } if (removeFromSelection) { _selection.Remove(entity); … }` (1026-1035), puis sans condition `if (obj != null) { _selection.Add(obj); … }` (1038-1042).
- Faits : avec `removeFromSelection`, toute entité touchée avant la plus proche est retirée, et l'entité non sélectionnée la plus proche est ajoutée. Le retrait dépend de l'ordre du pool. `docs/editor/viewport-camera-controls.md:78` dit « Alt removes ».
- Hypothèses : aucune.

### D12 — La rotation au gizmo dépend de la cadence d'images
- Gravité : mineur
- Fichier : `GizmoTool/Gizmo.cs:567-568`
- Symbole : `Gizmo.Update` (mode `Rotate`)
- Preuve : `var delta = mousePosition.X - _lastMouseState.X; delta *= (float)gameTime.ElapsedGameTime.TotalSeconds;`
- Faits : le déplacement de la souris est déjà une distance ; le multiplier par la durée de la frame donne, pour un même geste, moins de rotation quand la cadence monte. L'accrochage en rotation accumule ce même delta (579-584).
- Hypothèses : aucune.

### D13 — Espace local ignoré en rotation et en échelle ; l'échelle « monde » est écrite dans l'échelle locale ; une échelle nulle ne remonte plus
- Gravité : mineur
- Fichier : `GizmoTool/Gizmo.cs:711-722` ; `CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs:205-226`
- Symbole : `Gizmo.RefreshPresentation`, `TransformGizmoComponent.GizmoScaleEvent`
- Preuve :
  - `if (ActiveSpace == TransformSpace.World || ActiveMode == GizmoMode.Rotate || ActiveMode == GizmoMode.NonUniformScale || ActiveMode == GizmoMode.UniformScale) { _gizmoWorld = _axisAlignedWorld; …` (711-722) ;
  - `scale += delta;` puis `scale = Vector3.Clamp(scale, Vector3.Zero, scale);` (221-225) ; en uniforme `scale *= 1 + (…)/3` (217).
- Faits :
  - Le bouton « Local » et la touche O n'ont d'effet qu'en translation.
  - Les poignées d'échelle sont alignées sur le monde, mais le delta s'ajoute à `Scale`, qui s'écrit en `LocalScale` (`SceneComponent.cs:203-218`) : sur une entité tournée, tirer l'axe X du monde étire l'axe X local.
  - Une composante ramenée à 0 par la borne reste à 0 en mode uniforme (multiplication).
- Hypothèses : aucune.

### D14 — La sélection multiple du viewport n'est pas celle de la Hierarchy ni de l'Inspector
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:526-539, 541-556` ; `CasaEngine.Editor/Controls/EntitiesPanel.cs:133-137`
- Symbole : `EditorViewportGizmoController.OnGizmoSelectionChanged`, `OnGizmoDeleteSelectionChanged`
- Preuve : `selection.OfType<EntityComponent>().Select(component => component.Owner).FirstOrDefault(…)` (533-536) ; la suppression, elle, prend toute la sélection : `GetSelectedEntities(selection)` (548).
- Faits : Ctrl+clic accumule plusieurs entités dans le gizmo ; la Hierarchy et l'Inspector n'en reçoivent qu'une (le compteur de la Hierarchy reste à 1, `GameEditor.cs:7738-7741`). Suppr supprime toutes les entités du gizmo, dont celles que les panneaux ne montrent pas. Le gizmo déplace toute la sélection (`Gizmo.cs:633-656`).
- Hypothèses : aucune.

### D15 — Retirer un composant et reparenter une entité ne sont possibles que par le pilotage à distance
- Gravité : mineur (fonctionnalité partielle)
- Fichier : `CasaEngine.Editor/Runtime/EditorWorldOperations.cs:149-175, 413-447`
- Symbole : `EditorWorldOperations.TryReparentEntity`, `TryRemoveComponent`
- Preuve : `rg "EditorWorldOperations\.\w+"` dans `CasaEngine.Editor` : `TryReparentEntity` n'est appelé que par `Remote/EditorRemoteEditCommands.cs:182`, `TryRemoveComponent` que par `EditorRemoteEditCommands.cs:260` et `EditorRemoteEntityAssetCommands.cs:178`. `rg -i "Remove Component"` dans `CasaEngine.Editor` ne trouve que la description de la commande (`EditorWorldOperations.cs:435`).
- Faits : l'Inspector propose « Add Component » (`EntityDetailsPanel.cs:1392-1476`) mais aucun retrait ; la Hierarchy n'accepte en dépôt que les `.particle` (`EntitiesPanel.cs:550-554, 583-588`), pas une entité sur une autre.
- Hypothèses : aucune.

### D16 — Code mort et dépendances sans usage dans le gizmo
- Gravité : mineur
- Fichier : `GizmoTool/Gizmo.cs:417-432, 1347, 1458-1459` ; `GizmoTool/GizmoTools.csproj` ; `CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs:13, 48-53` ; `CasaEngine.Editor/Controls/ComponentEditors/ComponentEditorRegistry.cs:19, 42-48`
- Symbole : `Gizmo.CopyTriggered`, `TransformGizmoComponent.Initialize`, `ComponentEditorRegistry.Create`
- Preuve :
  - `CopyTriggered` n'est relayé que par `TransformGizmoComponent` (`OnGizmoCopyTriggered`, 187-190) ; `EditorViewportGizmoController` ne s'y abonne pas (208-211) et `rg CopyTriggered` ne trouve aucun autre abonné ;
  - `localRot.Right.Normalize();` (1459) normalise la copie que rend la propriété `Matrix.Right` : sans effet ;
  - `GizmoTools.csproj` référence `FontStashSharp.MonoGame`, que `rg FontStash GizmoTool --glob "*.cs"` ne trouve nulle part ;
  - `Initialize` ajoute `arial.ttf` du dossier Fonts de Windows au `FontSystem` du jeu (48-53), sans rapport avec le gizmo, à chaque instance ; le type porte l'espace de noms `CasaEngine.Framework.Application.Components.DebugTools` (13) dans le projet de l'éditeur ;
  - `(typeof(EntityComponent), …GenericComponentEditor…)` (19) accepte tout composant : le repli des lignes 42-48 n'est jamais atteint.
- Faits : voir la preuve.
- Hypothèses : aucune.

### D17 — Noms d'entités et de composants passés au balisage MGUI sans échappement
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/EntitiesPanel.cs:504, 567` ; `CasaEngine.Editor/Controls/EntityDetailsPanel.cs:529, 1565`
- Symbole : `EntitiesPanel.BuildEntityHeader`, `BuildWorldHeader`, `EntityDetailsPanel.BuildComponentHeader`, `GetComponentLabel`
- Preuve : `new MGTextBlock(_window, entity.Name)` (567) ; `new MGTextBlock(_window, GetComponentLabel(component))` (529), avec `$"{displayName} [{instanceName}]"` (1565) ; `MGTextBlock(…, bool AllowsInlineFormatting = true)` (`MGTextBlock.cs:1807`). L'en-tête de l'Inspector, lui, passe par `EscapeMarkup` (`EntityDetailsPanel.cs:579, 595, 604, 1568-1571`).
- Faits : le libellé d'un composant nommé contient toujours des crochets, et un nom d'entité peut en contenir ; ces textes sont analysés comme du balisage.
- Hypothèses : le rendu de crochets qui ne forment pas une balise connue (texte avalé ou affiché) n'est pas vérifié dans le tokenizer de MGUI.

### D18 — `SaveCurrentProject` : exception non attrapée, et état « modifié » effacé sans regarder l'écriture du monde
- Gravité : question
- Fichier : `CasaEngine.Editor/GameEditor.cs:3020-3031` ; `CasaEngine.EditorServices/EditorProjectAuthoringService.cs:150-175`
- Symbole : `GameEditor.SaveCurrentProject`, `EditorProjectAuthoringService.SaveProject`
- Preuve : `throw new InvalidOperationException("The current world does not have a file name and cannot be saved.");` (`EditorProjectAuthoringService.cs:167`) ; aucun `try` autour de `EditorProjectAuthoringService.SaveProject(…)` (`GameEditor.cs:3022`) ; `if (gameModesSaved) { _editorDirtyState.MarkSaved(…World…); }` (3024-3027).
- Faits : la garde du Play existe (2993-2997). Une exception d'écriture remonte dans `Update` (raccourci Ctrl+S, 7977-7981) ou dans le gestionnaire du menu.
- Hypothèses : une couche plus haute attrape peut-être les exceptions de `Update` ; non lu. Une prévisualisation (cinématique, monde d'aperçu) ne change peut-être pas `GameManager.CurrentWorld` ; non vérifié.

### D19 — Plans proche et lointain de la caméra sans contrôle croisé dans l'Inspector
- Gravité : question
- Fichier : `CasaEngine.Editor/Controls/ComponentEditors/CameraComponentEditor.cs:39-48`
- Symbole : `CameraComponentEditor.AddCameraSection`
- Preuve : seulement `Minimum = 0.001` et `Minimum = 0.01` (42, 47) ; `CameraComponent.IsValidDepthRange` existe (`EditorCameraPilotSession.cs:177`).
- Faits : rien dans l'éditeur n'empêche `NearPlane >= FarPlane`. Le pilotage refuse alors la caméra (`NoViewport`, 177-179).
- Hypothèses : le setter de `CameraComponent` valide peut-être ; non lu.

### D20 — Licence Ms-PL du gizmo : en-tête présent, texte et mention absents
- Gravité : question
- Fichier : `GizmoTool/Gizmo.cs:1-2`, `GizmoTool/ITransformable.cs:1`, `Licences/MonoGame.txt:1`
- Symbole : bibliothèque `GizmoTools`
- Preuve : `// -- XNA 3D Gizmo (Component) -- originally by Tom Looman, licensed under Ms-PL` puis `// -- Adapted for MonoGame by CasaEngine project.` ; `rg -i "ms-pl|looman"` ne trouve, hors audits, que ces deux en-têtes et `Licences/MonoGame.txt` (licence de MonoGame).
- Faits : les autres fichiers de `GizmoTool/` (dont `GizmoRay.cs`, `Geometry.cs`) ne portent pas l'en-tête, d'après la même recherche ; aucun fichier de `Licences/` ne nomme ce composant.
- Hypothèses : l'auteur doit dire si une mention dans `Licences/` est requise.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Cherché : `rg -n -i "decomp|psx|playstation"` dans tout le périmètre (panneaux, éditeurs de composants, `Inspector/`, `Runtime/EditorViewport*.cs`, `EditorCameraPilotSession.cs`, `GizmoTool/`) : seules occurrences, `_includeComponentTree` / `includeComponentTree` (`EntityDetailsPanel.cs:58, 86, 89, 135`), où « inclu**deComp**onentTree » contient la suite `decomp`. C'est le faux positif signalé par E10.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Cherché : avance par frame au lieu du temps écoulé. Le pas des caméras passe par `ElapsedSeconds` (`EditorViewportCameraController.cs:290`) ; le glisser 2D et le zoom sont en pixels et en crans d'entrée, pas en temps. D12 est l'inverse (une distance multipliée par le temps), sans lien avec une imitation.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux listes des composants ajoutables, qui divergent après un rechargement de scripts
- Fichiers et symboles : A = `EntityDetailsPanel.BuildAddableComponentTypes` et `IsAddableComponentType` ; B = `EditorWorldOperations.CreateComponentTypeLookup` et `IsAddableComponentType`.
- Preuve : A `ElementFactory.GetDerivedTypesFrom<EntityComponent>()…ToDictionary(…)` reconstruite à chaque ouverture, « a script reload replaces the gameplay assembly's component types » (`EntityDetailsPanel.cs:1399-1400, 1524-1543`) ; B `private static readonly Lazy<…> ComponentTypeLookup = new(CreateComponentTypeLookup);` sur `AppDomain.CurrentDomain.GetAssemblies()` (`EditorWorldOperations.cs:37, 537-573`). Les deux `IsAddableComponentType` sont identiques au caractère près (`EntityDetailsPanel.cs:1538-1543`, `EditorWorldOperations.cs:568-573`).
- Ce qu'ils font en commun : la liste des types de composants proposés, par nom affiché.
- Qui appelle A : `EntityDetailsPanel.ShowAddComponentDialog` (1400). Qui appelle B : `EditorWorldOperations.TryCreateComponent` (339), `EditorRemoteReadCommands.cs:79` (`component.types`), `EditorRemoteEditCommands.cs:219`, `EditorRemoteEntityAssetCommands.cs:127`.
- Systèmes qui en dépendent : S29, S32.
- Piste : une seule liste ; B, figée au premier appel, garde les types d'un assemblage de scripts déchargé et ignore ceux du nouveau (à relever en S32).

### X2 — Déposer un `.particle` sur une entité : trois copies
- Fichiers et symboles : A = `EntitiesPanel.DropParticleAssetOnEntity` ; B = `WorldViewportPanel.DropParticleAssetOnEntity` ; C = `EditorWorldOperations.DropParticleAsset`.
- Preuve : `EntitiesPanel.cs:590-632`, `WorldViewportPanel.cs:1810-1847`, `EditorWorldOperations.cs:263-307` : les trois font « composant existant → `ApplyParticleAsset` avec l'ancien id en annulation, sinon `CreateParticleComponent` + `CreateAttachment` + `AttachComponent` / `DetachComponent` », avec les mêmes descriptions « Update Particle System Component » et « Add Particle System Component ».
- Ce qu'ils font en commun : la même commande d'historique ; seuls les rappels de sélection diffèrent.
- Qui appelle A : `EntitiesPanel.BuildEntityHeader` (554). Qui appelle B : `WorldViewportPanel.DropAssets` (1615). Qui appelle C : `EditorRemoteParticleCommands.cs:193`.
- Systèmes qui en dépendent : S29, S32, les particules.
- Piste : A et B appellent C, comme le dit la doc de C (« as dropping it on the entity does »).

### X3 — Supprimer des entités : le viewport a sa propre commande
- Fichiers et symboles : A = `WorldViewportPanel.DeleteEntities` ; B = `EditorWorldOperations.DeleteEntity`.
- Preuve : A `new EntityWorldPlacement(entity, entity.Parent)`, `Leave`, `Enter`, `ApplySelection(nextSelection)` (`WorldViewportPanel.cs:1874-1912`) ; B la même chose pour une entité (`EditorWorldOperations.cs:89-109`).
- Ce qu'ils font en commun : sortie du monde par `EntityWorldPlacement`, annulation par réentrée, sélection du parent.
- Qui appelle A : `WorldViewportPanel.OnGizmoDeleteEntitiesRequested` (2650). Qui appelle B : `EntitiesPanel.DeleteEntity` (833), `EditorRemoteEditCommands.cs:150`.
- Systèmes qui en dépendent : S29, S32.
- Piste : une opération de suppression de plusieurs entités dans `EditorWorldOperations`.

### X4 — Renommer une entité : deux commandes
- Fichiers et symboles : A = `EntityDetailsPanel.OnEntityNameChanged` ; B = `EditorWorldOperations.RenameEntity`.
- Preuve : A `ExecuteHistoryCommand("Rename Entity", () => { entity.Name = newName; … }, () => { entity.Name = previousName; … })` (`EntityDetailsPanel.cs:424-435`) ; B la même commande (`EditorWorldOperations.cs:310-333`).
- Ce qu'ils font en commun : la même entrée « Rename Entity ».
- Qui appelle A : `_entityNameTextBox.TextChanged` (342). Qui appelle B : `EntitiesPanel.RenameEntity` (841), `EditorRemoteEditCommands.cs:166`.
- Systèmes qui en dépendent : S29, S32.
- Piste : A appelle B, à la validation du champ (voir D10).

### X5 — Matériau de surcharge d'un slot : deux écritures
- Fichiers et symboles : A = setter de la ligne « Override » de `StaticModelComponentEditor.AddMaterialsCategory` ; B = `EditorWorldOperations.SetMaterialOverride` / `ApplyMaterialOverride`.
- Preuve : A `if (nextValue == Guid.Empty) { StaticModelComponent.ClearMaterialOverride(slot); } else { StaticModelComponent.SetMaterialOverride(slot, nextValue); }` (`StaticModelComponentEditor.cs:85-95`) ; B le même corps (`EditorWorldOperations.cs:247-257`).
- Ce qu'ils font en commun : poser ou effacer la surcharge, une entrée d'historique.
- Qui appelle A : l'Inspector. Qui appelle B : `EditorRemoteMaterialCommands.cs:140`.
- Systèmes qui en dépendent : S29, S32, les modèles.
- Piste : A passe par B.

### X6 — Résolution d'un fichier déposé en asset du catalogue : deux copies
- Fichiers et symboles : A = `EntitiesPanel.TryGetProjectRelativePath`, `NormalizeAssetPath`, `TryResolveFirstParticleAsset` ; B = `WorldViewportPanel.TryGetProjectRelativePath`, `NormalizeAssetPath`, `TryResolveDroppableAsset`.
- Preuve : `EntitiesPanel.cs:634-709` et `WorldViewportPanel.cs:1673-1749` : même calcul du chemin relatif au projet, même double recherche `GetByFileName` avec les deux séparateurs, même parcours de secours de `AssetCatalog.AssetInfos`. B ajoute le retrait de `Content\` (1690-1695).
- Ce qu'ils font en commun : chemin du Content Browser → `AssetInfo`.
- Qui appelle A : `OnEntityHeaderDrag`, `DropParticleAssetOnEntity` (585, 592). Qui appelle B : `DropAssets`, `TryResolveSingleParticleAsset` (1623, 1807).
- Systèmes qui en dépendent : S29, S31.
- Piste : un service de résolution partagé ; la différence `Content\` fait qu'un même fichier peut être accepté par le viewport et refusé par la Hierarchy.

### X7 — Arbre d'entités : Hierarchy du monde et Hierarchy d'un asset d'entité
- Fichiers et symboles : A = `EntitiesPanel` (`BuildTreeItem`, `BuildEntityHeader`, `ExpandAncestors`, `_expandedEntityIds`) ; B = `EntityAssetHierarchyPanel` (mêmes noms).
- Preuve : `EntitiesPanel.cs:36, 284-298, 512-542, 544-581, 726-739` ; `EntityAssetHierarchyPanel.cs:17, 113-123, 198-215, 217-…, 346-352`. Même `IsExpanded = _expandedEntityIds.Contains(entity.Id)`, même icône `EditorIcons.ListTree ?? EditorIcons.Box ?? EditorIcons.Layers`, même récursion sur `entity.Children`.
- Ce qu'ils font en commun : un `MGTreeView` d'entités et la mémoire des nœuds dépliés.
- Qui appelle A : `GameEditor` (panneau « Hierarchy », 1729-1730). Qui appelle B : l'éditeur d'asset d'entité (non lu).
- Systèmes qui en dépendent : S29, monde et entités.
- Piste : un constructeur d'arbre d'entités commun ; B n'a ni filtre, ni atténuation des entités cachées, ni dépôt.

### X8 — « Comparer, puis une commande qui pose la nouvelle valeur et rend l'ancienne » écrit six fois
- Fichiers et symboles : `ComponentEditorBase.ApplyValueChange` (`ComponentEditorBase.cs:169-192`), `EditorInspectorValueWriter.Write` (`EditorInspectorValueWriter.cs:46-77`), `EntityDetailsPanel.ApplyWorldEnvironmentChange` (1320-1355), `ApplyEntityPolicyChange` (1357-1390), `CreateWorldAssetProperty` (1020-1062), `EditorWorldOperations.SetProperty` (450-475).
- Preuve : chacun lit la valeur courante, sort si elle est égale, puis `new EditorDelegateCommand(description, () => set(new), () => set(old))`. Le test `RefuseWhileSuspended` est recopié devant chaque setter (`ComponentEditorBase.cs:102`, `PhysicsComponentEditor.cs:87, 185`, `CutsceneBindingComponentEditor.cs:131, 163, 204`, `EntityDetailsPanel.cs:830, 909, 932, 1033, 1087`).
- Ce qu'ils font en commun : une valeur, une entrée d'historique, rien si la valeur ne change pas.
- Qui appelle : l'Inspector (composants, monde, entité) et `property.set` (S32).
- Systèmes qui en dépendent : S29, S32.
- Piste : `EditorInspectorValueWriter` couvre déjà ce besoin pour les propriétés réfléchies.

### 3.2 Candidats

### C1 — Deux conversions d'angles d'Euler pour l'Inspector
- Fichiers et symboles : A = `TransformComponentEditor.AddTransformSection` (`GetYawPitchRoll`, radians, `TransformComponentEditor.cs:53-56`) ; B = `PhysicsComponentEditor.ToEulerDegrees` / `FromEulerDegrees` (degrés, ordre pitch, yaw, roll, `PhysicsComponentEditor.cs:202-217`).
- Preuve : A `SceneComponent.LocalTransform.Orientation.GetYawPitchRoll()` puis `Quaternion.CreateFromYawPitchRoll(value.X, value.Y, value.Z)` ; B `new Vector3(MathHelper.ToDegrees(pitch), MathHelper.ToDegrees(yaw), MathHelper.ToDegrees(roll))`.
- Ce qu'ils font en commun : afficher et éditer un quaternion en trois angles, avec des unités et un ordre différents.
- Qui appelle : la section Transform de tout `SceneComponent` ; la rotation locale d'une fixture.
- Systèmes qui en dépendent : S29, physique.
- Piste : vérifier que l'aller-retour de B est exact (formules non vérifiées) et choisir une seule convention.

### C2 — Noms uniques : trois règles
- Fichiers et symboles : A = `EntitiesPanel.GenerateUniqueEntityName` (`EntitiesPanel.cs:919-945`) ; B = `EditorComponentNames` (`CasaEngine.EditorServices/EditorComponentNames.cs:8, 43`) ; C = nom du duplicata distant `source.Name + " Copy"` (`Remote/EditorRemoteEditCommands.cs:202`).
- Preuve : A et B construisent `$"{baseName} ({index})"` ; la doc de B cite A ; C ne rend pas le nom unique.
- Ce qu'ils font en commun : un nom qui ne collisionne pas.
- Qui appelle : la Hierarchy (A), l'Inspector et le dépôt (B), `entity.duplicate` (C).
- Systèmes qui en dépendent : S29, S32.
- Piste : C non lu en entier ; à confirmer en S32.

## 4. Réponses aux points de la fiche S29

1. Types d'entrée : tous lus, `WorldViewportPanel.cs` et `Gizmo.cs` en partie (section 6). `EditorInspectorValueWriter`, marqué « non lu » par la fiche, est lu en entier : une entrée par valeur validée, aucune si la valeur ne change pas, refus pendant le Play (`EditorInspectorValueWriter.cs:46-77`).
2. Raccourcis du gizmo : confirmés W, E, R (`EditorViewportGizmoInput.cs:47-60`), O, I, P, Échap (`EditorViewportGizmoController.cs:365-383`). Correction : seuls W, E, R sont ignorés avec Ctrl ou le bouton droit tenu ; 4 ne l'est pas (`EditorViewportGizmoInput.cs:62-65`). Suppr est lue par le gizmo lui-même, sans test de focus ni de nouvel appui (D4).
3. Barre d'outils lignes 2158-2264 : lue en partie (2150-2160, 2248, 2264-2268) ; « Pilot » appelle `SetCameraPilotRequested` (2264), « Hidden entities » `SetShowHiddenEntities` (2248). Le reste n'est pas relu.
4. Ctrl+Z, Ctrl+Y, Ctrl+D, Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+S, F5, Shift+F5 : trouvés dans `GameEditor.Update` (7938-7981). Ctrl+Shift+Z refait aussi (7949-7952). Ctrl+D, C, X, V ne traitent pas les entités (D9). La « section C » de E5 n'est pas une source de code : rien à vérifier.
5. Annulation : chaque opération de la Hierarchy, de l'Inspector et du dépôt est une entrée (`EditorWorldOperations`, `ComponentEditorBase`, `EntityDetailsPanel`, `WorldViewportPanel.DropAssets`) ; un glisser du gizmo est une entrée, à la relâche (`EditorViewportGizmoController.cs:624-663`) ; un geste de pilotage est une entrée (`EditorCameraPilotSession.cs:389-407`). Exceptions : le renommage par l'Inspector, une entrée par caractère (D10) ; un glisser perdu, aucune entrée (D8). Ce que rend l'annulation d'une suppression : D2.
6. « Hierarchy » : menu contextuel confirmé (`EntitiesPanel.cs:315-326`). Double-clic : `OnEntitiesPanelEntityDoubleClicked` appelle `_worldViewportPanel?.FocusEntity(entity)` (`GameEditor.cs:4819-4822`). Variantes par asset : point 13.
7. « Inspector » : dialogue « Add Component » confirmé (`EntityDetailsPanel.cs:1409`). Annulation vérifiée (point 5). Valeur invalide : aucune validation générale ; seule la cinématique refuse un paramètre non fini (`CutsceneBindingComponentEditor.cs:204`) ; voir D19. Édition multiple : absente (une seule entité sélectionnée, D14 ; `HasMixedValues => false`, `CutsceneBindingComponentEditor.cs:264`). Rafraîchissement : `RefreshValues()` à chaque `Update` quand l'arbre n'est pas vide (`EntityDetailsPanel.cs:245-253`), ce qui suit le Play, l'annulation et les commandes distantes ; le drapeau `_selectedComponentRefreshPending` posé par les transforms (754-757) n'est alors jamais lu. Abonnements : détachés au changement d'entité et de composant (385-395, 741-752) ; `EntitiesPanel` s'abonne à l'événement statique `EditorProjectAuthoringService.ProjectLoaded` sans jamais s'en désabonner (95), sans `Dispose`.
8. Libellé surchargé en gras : le chemin de l'Inspector du monde n'est pas concerné. `IsOverridden` n'est implémenté que par `MaterialInspectorProperties.cs:47` et `CutsceneDetailsPanel.cs:928` (`rg IsOverridden`) ; les propriétés du monde, de l'entité et des composants sont des `InspectorProperty` ou `BindingChoiceProperty`, qui gardent le défaut `false` (`IInspectorProperty.cs:32`). Les en-têtes `[b]…[/b]` de l'Inspector du monde sont dans un `MGTextBlock` à balisage actif (`EntityDetailsPanel.cs:149-153, 579`) : ils s'affichent en gras.
9. Éditeurs de composants : un composant sans éditeur dédié reçoit `GenericComponentEditor`, qui montre ses propriétés modifiables ou « No editable properties are available yet for this component. » (`GenericComponentEditor.cs:15-18`). Propriétés montrées mais non sauvegardées : vérifié pour `LightComponent` (toutes écrites, `EditorEntityJsonSerializer.cs:687-701`) et la définition physique (`:896-923`) ; pas de recherche systématique (section 6). La perte générale est celle de D1, pour les entités qui référencent un asset.
10. Viewport, picking : pool des seuls `RootComponent` des entités et de leurs descendants, sans les entités cachées si l'option l'exclut (`EditorViewportGizmoController.cs:799-837`) ; une entité sans `RootComponent` n'est pas cliquable ; ordre : icône de caméra ou de lumière d'abord, puis la boîte la plus proche (448-458, `Gizmo.cs:1009-1045`) ; D11. Caméras : pilotage écrit `LocalPosition` et `LocalOrientation` de la caméra pilotée, jamais le champ de vision, une entrée par geste, rien au début ni à la fin (`EditorCameraPilotSession.cs:41-51, 362-407`). État du GPU : D6 ; la grille et les surcouches sont dessinées par `GridComponent` et `Runtime/Overlays/`, non lus. Allocations : D7. Focus clavier et capture : D4, D8.
11. GizmoTool : provenance et licence en D20. Accrochage : par pas cumulés, 5 unités, 30°, 0,5 (`Gizmo.cs:184-186, 520-542, 570-585`), sans réglage dans l'éditeur (`rg SnapValue` dans `CasaEngine.Editor` vide). Espace local ou monde, échelle sur une entité tournée : D13. Pivot : `ObjectCenter` prend la première entité, `SelectionCenter` la moyenne, `WorldOrigin` l'origine (`Gizmo.cs:1050-1069`). Entités enfants : défauts D1 et D2 de `retrodoc-review-world-and-entities.md`. Input lu directement : le clavier passé par le contrôleur (Suppr, Ctrl), sans routage de focus (D4). Appelants : seul `CasaEngine.Editor.csproj` référence `GizmoTools.csproj` ; utilisateurs `TransformGizmoComponent`, `GizmoTransformableAdapter`, `EditorViewportGizmoController`, `EditorViewportGizmoInput`, `WorldViewportPanel` (`rg -l GizmoTools`). Aucun `NotImplementedException`, `TODO` ou `FIXME` dans `GizmoTool/` ni dans le reste du périmètre (`rg`).
12. Sélection : Hierarchy → `_editorSelection.SetSelectedEntity` (`GameEditor.cs:4809-4812`) ; viewport → même chemin, sauf en automation (7626-7634) ; Inspector → composant (7703-7707) ; `RefreshWorldSelectionViews` rediffuse aux trois (7720-7731). Une entité supprimée : la Hierarchy remet la sélection à nul pour une racine (`EntitiesPanel.cs:380-390`) ; les opérations sélectionnent le parent. Une entité d'un autre monde : la Hierarchy reconstruit une fois puis abandonne (`EntitiesPanel.cs:163-178`). `selection.get` et `selection.set` ne sont pas lus (S32).
13. Doublons candidats, cinq panneaux de hiérarchie : confirmé pour deux, écarté pour trois. `EntitiesPanel` et `EntityAssetHierarchyPanel` construisent le même arbre d'entités (X7). `MaterialHierarchyPanel` (89 lignes) est une `MGStackPanel` de résumé du matériau actif (`MaterialHierarchyPanel.cs:8-40`), `TileMapHierarchyPanel` (151) et `UIScreenHierarchyPanel` (518, arbre de nœuds d'écran) traitent d'autres données : rien de commun lu, en dehors de l'usage de `MGTreeView`.
14. Sauvegarde du monde : `SaveCurrentProject` refuse pendant un Play (2993-2997), écrit les documents d'assets modifiés, les modes de jeu, puis le monde courant et le catalogue (3005-3023), et efface l'état « modifié » du monde si les modes de jeu sont écrits (3024-3031) ; D18. Ce qui est écrit d'une entité : D1, D5.
15. Mention PSX, faux positif `decomp` : confirmé faux positif, `_includeComponentTree` (section 2.1). Aucune mention établie.
16. Fonctionnalité partielle : D15 (retrait de composant, reparentage), D9 (pas de presse-papiers d'entités).
17. Documents existants, contradiction avec le code : `viewport-camera-controls.md` (dans `docs/editor/`) ligne 78, « Alt removes », alors qu'Alt+clic ajoute aussi une entité (D11). La fiche dit « W, E, R, 4 ignorés si Ctrl est enfoncé » : faux pour 4 (point 2) ; le document, lui, ne le dit que de W, E, R (ligne 70).

## 5. Rattachements (P21)

- `CasaEngine.Editor/Runtime/EditorWorldOperations.cs` : chemin d'écriture commun de la Hierarchy, de l'Inspector et des commandes distantes (doc de la classe, lignes 30-34). Il n'est pas dans la fiche S29 ; il y irait mieux que dans S32, qui l'appelle. Même chose pour `Runtime/DebugTools/TransformGizmoComponent.cs` et `GizmoTransformableAdapter.cs`, seuls ponts entre `GizmoTool/` et le monde.
- `TransformGizmoComponent` porte l'espace de noms du runtime `CasaEngine.Framework.Application.Components.DebugTools` (`TransformGizmoComponent.cs:13`) tout en vivant dans `CasaEngine.Editor` : l'espace de noms ne dit pas qu'il appartient à l'éditeur (AGENTS.md §9.9, frontières de namespace).

## 6. Limites de lecture

- `WorldViewportPanel.cs` : environ 1 300 lignes sur 3 232 lues (section « Périmètre lu ») ; non lus, entre autres, la construction de la vue et des surfaces, les modes 2D et front-2D, l'aperçu de caméra, `FocusEntity`, `IsPointerInputRoutedToView`, la plus grande part de la barre d'outils.
- `Gizmo.cs` : non lus les lignes 30-163, 200-330 (construction de la géométrie, pool) et 790-990 (`SelectAxis`).
- `EditorViewportCameraController.cs` 1-225 et `EditorViewport2dCameraController.cs` 1-110 non lus ; `EditorViewportViewStateSerializer.cs` (73) non lu.
- `Inspector/` : non lus `CutsceneChoiceValueEditor`, `DocumentInspectorSettings`, `EditorAssetValueEditor`, `EditorInspectorSettings`, `EditorOptionalNumberValueEditor`, `EditorSliderValueEditor`, `IntChoiceValueEditor`, `MaterialInspectorProperties`, `ScriptValueEditor`, `SoundBusValueEditor`.
- `GizmoTool/GizmoRay.cs`, `Geometry.cs`, `GizmoAxis.cs`, `GizmoMode.cs`, `PivotType.cs`, `TransformSpace.cs` : non ouverts.
- `GameEditor.cs` : lecture ciblée (lignes citées) ; non lus `IsEditorShellCapturingKeyboard`, `RefreshViewsAfterHistoryCommand`, le corps de `CreateWorldSelectionState`, l'éditeur d'asset d'entité, les commandes distantes (`GameEditor.Remote.cs`, `Remote/`).
- `Runtime/Overlays/`, `GridComponent`, `AxisComponent`, `HiddenEntitiesViewRules`, les collecteurs de surcouches : non lus ; l'état du GPU et les allocations des surcouches et de la grille ne sont pas vérifiés.
- Propriétés montrées et non sauvegardées : vérifié pour deux composants seulement ; pas de comparaison systématique entre `EditorInspectorOptions.IsEditable` et `EditorEntityJsonSerializer`.
- Tests : `CasaEngine.Tests/Editor/Inspector/` non relu ; `EditorWorldOperationsTests.cs` seulement par mots-clés.
- Les appelants sont cherchés par `rg` ; ni Serena ni CodeGraph n'ont servi. L'absence d'un appelant dans `rg` n'est pas une preuve absolue.
- Aucun build, aucun test, aucun lancement de l'éditeur, conformément à la consigne : D4, D8, D9 et D17 sont déduits du code, non observés.

## 7. Décompte

- Défauts (D) : 20 (5 bloquants : D1, D2, D4, D5, D9 ; 3 majeurs : D6, D7, D8 ; 8 mineurs : D10 à D17 ; 4 questions : D3, D18, D19, D20)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 8
- Doublons candidats (C) : 2
- Défauts ajoutés le 2026-12-23, partie 8 (D21 à D27) : 7 (1 bloquant, 6 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.54), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `bed088134`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.
- Correction de l'audit, D26 : le fait « Retaper la valeur affichée change l'orientation » est à nuancer. Un texte laissé identique n'est pas validé (`MGUI/MGUI.Core/UI/Inspector/InspectorValueEditors.cs:266-272`) et une valeur égale à celle affichée n'est pas écrite (`:132-137`) ; c'est la saisie de toute autre valeur, même une copie arrondie de celle affichée (la colonne étroite coupe le texte), qui change l'orientation. Relevé par la seconde passe du vérificateur, relu à `bed088134`. Le reste de D26 tient.

### D21 — En vue 2D, le mode rotation n'offre aucune rotation autour de Z ; les poignées restantes font sortir l'objet du plan XY
- Gravité : mineur (fonctionnalité partielle, aucune ADR ne la décrit)
- Fichier : `GizmoTool/Gizmo.cs:921-929, 951-959, 963-964, 597-608`
- Symbole : `Gizmo.SelectAxis`, `Gizmo.Update` (mode `Rotate`)
- Preuve :
  - `if (!ConstrainToXYPlane)` entoure la boîte Z (921) et la sphère Z (951) ;
  - la boîte XY n'est testée qu'en `Translate`, `NonUniformScale` et `UniformScale` (963-964) ;
  - en rotation : `case GizmoAxis.X: rot *= Matrix.CreateFromAxisAngle(_rotationMatrix.Right, delta)` et `case GizmoAxis.Y: … _rotationMatrix.Up …` (599-604).
- Faits :
  - `ActiveAxis` n'est affecté que dans `Gizmo.cs` (`rg "ActiveAxis\s*="`). Avec `ConstrainToXYPlane` (`WorldViewportPanel.cs:1324, 2729`), seuls X et Y se sélectionnent en rotation.
  - Faire tourner autour de X ou de Y bascule un sprite hors du plan, et rien ne permet de tourner dans le plan.
- Hypothèses : l'effet visuel (sprite écrasé ou basculé) n'a pas été observé.

### D22 — Les opérations d'`EditorWorldOperations` ne disent pas à l'appelant que l'historique a refusé la commande pendant un Play
- Gravité : mineur (latent : aucun appelant actuel ne lit un `true` trompeur)
- Fichier : `CasaEngine.Editor/Runtime/EditorWorldOperations.cs:477-480, 139, 174, 244, 332, 446, 474` ; `CasaEngine.Editor/History/EditorHistoryService.cs:114-121`
- Symbole : `EditorWorldOperations.Execute`, `SetEntityVisibleInGame`, `TryReparentEntity`, `SetMaterialOverride`, `RenameEntity`, `TryRemoveComponent`, `SetProperty`
- Preuve : `private static void Execute(...) { EditorHistoryService.Current.Execute(context, new EditorDelegateCommand(...)); }`, puis `if (RefuseWhileSuspended(command.Description)) { return; }`. Les méthodes rendent ensuite `true` sans contrôle.
- Faits :
  - Les commandes distantes refusent avant (`RequireEditable`, `EditorRemoteEditCommands.cs:334-340`, `EditorRemoteMaterialCommands.cs:264`, `EditorRemoteParticleCommands.cs:276`). La case « Visible in game » garde aussi avant (`EntityDetailsPanel.cs:830`).
  - Ne sont pas gardés : `EntitiesPanel.cs:794, 815, 833, 841` et `EntityDetailsPanel.cs:1493`. Leur seul effet est l'avertissement du journal.
  - Absent des autres audits : D7 de `retrodoc-review-play-in-editor-guide.md` traite des documents Sound, Sprite, StaticModel et Texture ; D13 de `retrodoc-review-editor-shell.md` traite d'Undo et Redo refusés sans message.
- Hypothèses : aucune.

### D23 — Une entité désactivée reçoit la boîte des entités cachées et reste cliquable, alors qu'elle n'est jamais dessinée
- Gravité : mineur (marque et sélection en trop, données intactes ; ADR-0272 ligne 19 ne prévoit la boîte que pour « A hidden entity drawn by the view »)
- Fichier : `CasaEngine.Editor/Runtime/Overlays/EditorHiddenEntityOverlayCollector.cs:38-53` ; `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:821-836` ; `CasaEngine/Framework/Scene/Entities/Entity.cs:1258-1260`
- Symbole : `EditorHiddenEntityOverlayCollector.CollectEntity`, `EditorViewportGizmoController.AddSelectableRoots`
- Preuve :
  - le collecteur teste `bool isHidden = parentIsHidden || !entity.IsVisible;` (45), sans test de `IsEnabled` ;
  - le pool de clic ne teste que `IsVisible` (823) ;
  - le dessin sort sur `if (!IsActiveInWorld || (!drawHidden && !IsVisibleInHierarchy))` (`Entity.cs:1260`).
- Faits : une entité cachée et désactivée est encadrée sans être dessinée. Toute entité désactivée, cachée ou non, reste dans le pool de clic (test sur ses bornes) sans être dessinée. Les collecteurs de lumière, de caméra et de particules, eux, testent `IsEnabledInHierarchy` (`EditorCameraOverlayCollector.cs:49`, `EditorLightOverlayCollector.cs:40`, `EditorParticleOverlayCollector.cs:40`).
- Hypothèses : le clic sur une entité désactivée est peut-être voulu ; la validité des bornes d'une entité désactivée n'a pas été vérifiée.

### D24 — La passe « selection outline » d'`OverlayViewPipeline` n'est jamais branchée
- Gravité : mineur (code mort ; le commentaire annonce un contour qui n'existe pas)
- Fichier : `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs:52-55, 87-88, 149-150` ; `CasaEngine/Framework/Rendering/IViewRenderPipeline.cs:12`
- Symbole : `OverlayViewPipeline.RenderSelectionOutlineAction`, `RenderSelectionOutline`
- Preuve : `rg RenderSelectionOutlineAction` ne trouve que la déclaration et l'appel ; `rg ":\s*OverlayViewPipeline"` ne trouve aucune classe dérivée ; `EnsureEditorOverlays` (`WorldViewportPanel.cs:3003-3018`) ne pose pas ce délégué.
- Faits : aucun contour de sélection n'est dessiné. Seule la boîte de sélection du gizmo (`Gizmo.cs:1260-1263`) marque la sélection.
- Hypothèses : aucune.

### D25 — Un dépôt de plusieurs assets en vue 2D espace les entités de 2,5 unités le long de l'axe droit de la caméra 3D
- Gravité : mineur (entités presque superposées, avec un éventuel décalage en Z)
- Fichier : `CasaEngine.Editor/Controls/WorldViewportPanel.cs:1921-1938` ; `CasaEngine/Framework/Scene/Entities/Components/OrbitCameraComponent.cs:94`
- Symbole : `WorldViewportPanel.GetDropSpawnPosition`
- Preuve : `basePosition = _is2dViewMode ? _camera2dController.Target : …; Vector3 right = _cameraOrbit?.Right ?? Vector3.Right; … basePosition + right * (dropIndex * 2.5f)`.
- Faits :
  - En 2D, l'axe vient de l'orbite 3D cachée : l'axe droit horizontal pour son lacet, avec une part en Z quand Y est en haut.
  - Les unités 2D sont des pixels (`GridComponent.cs:191-192`) : 2,5 pixels séparent deux entités déposées ensemble.
- Hypothèses : non observé dans l'éditeur.

### D26 — La ligne `Rotation` de l'Inspector affiche des angles que son écriture ne relit pas : taper une valeur écrit une autre rotation
- Gravité : bloquant (résultat faux : l'orientation écrite n'est pas celle affichée)
- Fichier : `CasaEngine.Editor/Controls/ComponentEditors/TransformComponentEditor.cs:53-56` ; `CasaEngine/Core/Math/Extensions/QuaternionExtension.cs:7-50` ; `CasaEngine/Core/Math/Extensions/Geometry3D.cs:7-14` ; `MGUI/MGUI.Core/UI/Inspector/InspectorValueEditors.cs:832`
- Symbole : `TransformComponentEditor.AddTransformSection`, `QuaternionExtension.GetYawPitchRoll`
- Preuve :
  - Lecture : `() => SceneComponent.LocalTransform.Orientation.GetYawPitchRoll()`. Écriture : `orientation.TrySetValue(Quaternion.CreateFromYawPitchRoll(value.X, value.Y, value.Z))`.
  - Le commentaire de la ligne 55 reconnaît l'écart : « GetYawPitchRoll does not read the identity back as zero (O13) ».
  - Pour l'identité, `AngleTo` donne `angle.Y = atan2(1, -0) = π/2` (`Geometry3D.cs:12`), puis `rotationaxes.Z = atan2(1, -0) = π/2` (`QuaternionExtension.cs:28`). Le résultat est (π/2, 0, π/2), affiché `1.5…`, 0, `1.5…` dans les captures `world-editing-component-transform.png` et `world-editing-camera-preview.png`.
  - L'éditeur de vecteur écrit le vecteur entier à partir des valeurs relues : `Commit(_WithAxis(property.GetValue(), axis, component))`.
- Faits :
  - Sur un composant non tourné, taper un tangage écrit `CreateFromYawPitchRoll(π/2, tangage, π/2)` : la rotation reçoit aussi un lacet et un roulis de 90°.
  - Retaper la valeur affichée change l'orientation, car `CreateFromYawPitchRoll(π/2, 0, π/2)` n'est pas l'identité, et crée une entrée d'historique (`ComponentEditorBase.cs:174-191`).
  - O13 de `docs/tasks/inspector-control-tasks.md:205` mesure le même écart : un lacet de 0,5 est relu 1,07. Ce plan n'est pas un audit, et aucun `retrodoc-review-*.md` ne relève le défaut.
  - C1 de cet audit ne relève que la double convention, pas l'aller-retour faux.
  - Le test `ComponentEditorInspectorTests.cs:57-59` ne vérifie que l'écriture, jamais la relecture.
- Hypothèses : la même relecture touche peut-être d'autres appelants de `GetYawPitchRoll`. `rg` n'en trouve aucun hors de `TransformComponentEditor` (`rg GetYawPitchRoll --glob "*.cs"`).

### D27 — Le commentaire XML d'`OverlayViewPipeline` décrit un symbole de compilation et une frontière d'assembly qui n'existent pas
- Origine : relevé par la revue transversale finale (tâche 7.3), relu par le coordinateur à `2544a04f7`.
- Gravité : mineur (commentaire faux, sans effet à l'exécution)
- Fichier : `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs:16-19`
- Symbole : `OverlayViewPipeline` (commentaire `<summary>`)
- Preuve :
  - Ligne 16 : « Active under the EDITOR compilation symbol only. » `rg "\bEDITOR\b" --glob "*.csproj" --glob "*.props" --glob "*.targets"` et `rg "#if .*\bEDITOR\b" --glob "*.cs"`, hors `MGUI/` et `NvgSharp/`, ne trouvent rien ; le fichier ne contient aucun `#if`.
  - Lignes 17 à 19 : « the editor-only components (GridComponent, GizmoComponent, AxisComponent) are invoked indirectly via the injected action delegates so this assembly does not depend on them ». `GridComponent` et `AxisComponent` sont dans `CasaEngine.Editor/Runtime/DebugTools/`, le même projet que le pipeline ; `rg "class GizmoComponent\b"` ne trouve aucune classe de ce nom, celle du gizmo est `TransformGizmoComponent`.
- Faits :
  - Aucun symbole `EDITOR` ne conditionne ce pipeline : il est compilé avec le projet `CasaEngine.Editor` et actif dès qu'une vue le reçoit.
  - La raison donnée aux délégués, ne pas dépendre de l'assembly des composants, ne tient plus : pipeline et composants sont dans le même projet.
- Hypothèses : le commentaire date peut-être d'un temps où la classe était dans le runtime, ce que son namespace `CasaEngine.Framework.Rendering` suggère. L'historique git n'a pas été lu.
