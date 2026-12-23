# Revue du système S02 — monde, scène, entités et composants

- Date : 2026-12-23
- Commit lu : `eddae6c67`
- Objet : audit de revue du système S02, monde, scène, entités et composants, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.3). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S02 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `1fe3538d0` (HEAD au moment de la revue).

**Lu en entier :**
- `CasaEngine/Framework/Scene/World/` : `World.cs` (1727 lignes), `DemoWorldFlag.cs` (54), `IWorldSpatialIndex3D.cs` (23), `IWorldSystem.cs` (9), `OctreeWorldSpatialIndex.cs` (66), `WorldRuntimeSystems.cs` (157), `WorldSpatialServices.cs` (31), `WorldVirtualResolutionReader.cs` (79).
- `CasaEngine/Framework/Scene/Spatial/Octree/` : `Octree.cs` (137), `OctreeNode.cs` (827), `OctreeItem.cs` (23), `RayCastFilter.cs` (4), `RayCastHit.cs` (16).
- `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs` (383).
- `CasaEngine/Framework/Scene/Regions/` : `GroundRegion.cs` (69), `GroundRegionEvent.cs` (42), `GroundRegionSystem.cs` (326).
- `CasaEngine/Framework/Scene/WalkMeshes/` : `SegmentEvent.cs` (48), `SegmentTriggerSystem.cs` (447).
- `CasaEngine/Framework/Scene/Transform/ITransformableObject.cs` (15).
- `CasaEngine/Framework/Scene/Entities/` : `Entity.cs` (1396), `EntityPolicies.cs` (147), `EntityPolicyResolver.cs` (177), `EntityPolicyState.cs` (174), `EntityReference.cs` (84), `IBoundingBoxable.cs` (7).
- `CasaEngine/Framework/Scene/Entities/Components/` : `EntityComponent.cs` (303), `SceneComponent.cs` (597), `TransformComponent.cs` (77), `UnresolvedComponent.cs` (56), `PlayerStartComponent.cs` (44), `ChildActorComponent.cs` (36), `ArrowComponent.cs` (84), `IComponentDrawable.cs` (8), `IEntityExtentSource.cs` (16).
- `CasaEngine/Framework/Gameplay/` : les 21 fichiers (696 lignes en tout).
- `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs` (471), `CasaEngine.Editor/Controls/EntityAssetHierarchyPanel.cs` (363), `CasaEngine.Editor/Remote/EditorRemoteEntityAssetCommands.cs` (257).

**Lu en partie :**
- `CasaEngine.Editor/GameEditor.cs` : 2991 (en-tête de `SaveCurrentProject`), 3017, 5405, 6400-6453 (`TryOpenEntityAsset`), 6763-6769 (`SaveDirtyEntityAssetEditors`), 6943-6961 (`TrySaveEntityDocument`), 7409-7411, 7470-7489.
- `CasaEngine.Editor/GameEditor.Remote.cs` : 640-760 (partie entity asset).
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` : 80-139 (`SaveEntity`).
- `CasaEngine.Editor/Runtime/PreviewWorldDriver.cs` : 60-129.
- `CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs` : 1-60, 95-135.
- `CasaEngine.Editor/Controls/EntitiesPanel.cs` : 800-829 (`DuplicateEntity`).
- `CasaEngine/Framework/Application/GameManager.cs` : 160-219.
- `CasaEngine/Core/Serialization/JsonHelper.cs` : 12-23, 173-179.
- `CasaEngine.Tests/Scene/StaticSpriteWorldTransformTests.cs` : 235-274 (preuve d'usage seulement).
- ADR : 0076 (1-30), 0152 (1-35), 0269 (1-40), 0285 (1-25) ; recherches par mots-clés dans 0255, 0258, 0313.
- La fiche S02 de `docs/audits/retrodoc-audit-systems.md` (92-125), et `docs/audits/retrodoc-review-sprites.md` (en-tête, D1-D3, P3-P5, sections 3 à 8).

**Laissé aux autres systèmes (non audité ici) :**
- `Scene/Cameras/` (S03) et `Scene/CharacterMotion/` (S06).
- Dans `Scene/Entities/Components/` :
  - S03 : `CameraComponent`, `Camera2dComponent`, `PerspectiveCameraComponent`, `OrbitCameraComponent`, `Follow2dCameraComponent`, `CameraTrackComponent` ;
  - S05 : `PhysicsBaseComponent`, `CollisionComponent`, `CollisionMeshComponent`, `SolidCylinderComponent`, `ICollideableComponent` ;
  - S06 : `CharacterController*` (composant, ponts, réglages, instantanés, `.WalkMesh`, `.Regions`), `CharacterControlMode`, `CharacterFieldMoveMode`, `CharacterMovementState`, `MoveIntentSource` ;
  - S10 : `LightComponent` ; S11 : `LensFlareComponent`, `LensFlareElement` ;
  - S13 : `PrimitiveComponent`, `StaticModelComponent`, `StaticModelSubMeshComponent`, `SkinnedMeshComponent` ;
  - S15 : `StaticSpriteComponent`, `SpriteCollisionHelper`, `DepthSortable2DComponent` ; S16 : `AnimatedSpriteComponent` ;
  - S17 : `TileMapComponent` ; S19 : `ParticleSystemComponent` ;
  - S20 : `AudioListenerComponent`, `AudioScenePose`, `SoundEmitterComponent` ;
  - S21 : `VideoSpriteComponent`, `VideoPlacement` ; S22 : `CutsceneBindingComponent` ;
  - non rattaché (P21, fiche « Éléments non rattachés ») : `RenderProjectionComponent`, non lu.
- `ArrowComponent` a été lu parce que la fiche le range en S02 ; il dérive de `StaticModelComponent` (voir section 5).

## 1. Défauts de code

Deux constats de `retrodoc-review-sprites.md` touchent ce périmètre et ne sont pas réécrits : D26 (`StaticSpriteComponent.Draw` ne dessine pas les enfants, à cause du contrat de `SceneComponent.Draw` et du filtre de `Entity.Draw`) et D34 (`PhysicsBaseComponent.Update` écrit la pose monde dans le transform local du parent ; son hypothèse sur `SceneComponent.Orientation` est tranchée ici par D1).

### D1 — `SceneComponent.Orientation` additionne les quaternions au lieu de les composer
- Gravité : bloquant (résultat faux dès qu'un parent est tourné)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:149-183`
- Symbole : `SceneComponent.Orientation` (get et set)
- Preuve :
  - getter : `orientation += Parent.Orientation;` (157) et `orientation += Owner.Parent.RootComponent.Orientation;` (162) ;
  - setter : `orientation *= Quaternion.Inverse(Parent.Orientation);` (173), puis `LocalOrientation = value * orientation;` (181).
- Faits :
  - La somme de deux quaternions unitaires n'est ni unitaire ni la composition des deux rotations. Le getter ne rend la bonne orientation que si aucun parent n'est tourné.
  - Le setter compose par produit. Un `set` suivi d'un `get` ne rend donc pas la valeur écrite dès qu'un parent est tourné.
  - `Forward` et `Up` (221-222) lisent ce getter. `ITransformableObject.Orientation` (`ITransformableObject.cs:12`) l'expose au gizmo de l'éditeur.
  - Serena (`find_referencing_symbols`) compte des références dans `GizmoTransformableAdapter.cs` (2), `EditorViewportGizmoController.cs` (3), `AudioScenePose.cs`, `CharacterControllerComponent.cs` (2), `CharacterControllerRootMotionBridgeComponent.cs` (2), `CutsceneActionCoroutineFactory.cs` (4), `StaticSpriteComponent.cs` (2).
  - Les matrices (`WorldMatrixWithScale`, 33-51) composent, elles, correctement par produit.
- Hypothèses : les appelants listés reçoivent une orientation fausse pour un composant enfant ou une entité enfant d'un parent tourné ; je n'ai pas relu chaque appelant.

### D2 — `SceneComponent.Position` et `Scale` ignorent la rotation et l'échelle du parent
- Gravité : bloquant (résultat faux, et différent de la matrice monde du même composant)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:113-147, 185-219`
- Symbole : `SceneComponent.Position`, `SceneComponent.Scale`
- Preuve :
  - `position += Parent.Position;` (121) et `position += Owner.Parent.RootComponent.Position;` (126) ;
  - `scale *= Parent.Scale;` (193) ;
  - à l'inverse, `WorldMatrixWithScale` fait `result *= Parent.WorldMatrixWithScale;` (41).
- Faits :
  - La position monde lue est la somme des positions locales : la rotation et l'échelle des parents ne déplacent pas l'enfant.
  - Le test `ASpriteUnderATurnedParentEntity_FollowsTheTurn` (`StaticSpriteWorldTransformTests.cs:244-261`) fixe la composition par matrice : un enfant à 10 en x sous un parent tourné d'un quart de tour à (100, 0, 0) est attendu à (100, 10, 0). Le getter `Position` rendrait (110, 0, 0).
  - Consommateurs du getter lus : `SolidRegistry.Touches` (`SolidRegistry.cs:95`), `FindInteractionTarget` (237, 256), `DrawDebug` (327), `GroundRegionSystem.Evaluate` (`GroundRegionSystem.cs:206`) ; le gizmo par `ITransformableObject.Position`.
- Hypothèses : un solide ou un personnage placé sous une entité parente tournée est testé à une mauvaise position. Non observé.

### D3 — Le transform de l'entité parente est appliqué deux fois aux composants enfants d'une entité enfant
- Gravité : bloquant (résultat faux pour toute la sous-arborescence de composants d'une entité enfant)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:33-91` (et 113-219 pour `Position`, `Orientation`, `Scale`), `SceneComponent.cs:386-395, 539-544`
- Symbole : `WorldMatrixWithScale`, `WorldMatrixNoParentScale`, `WorldMatrixNoScale`, `Position`, `Orientation`, `Scale`
- Preuve :
  - `if (Parent != null) { result *= Parent.WorldMatrixWithScale; }` (39-42), puis `if (Owner?.Parent?.RootComponent != null) { result *= Owner.Parent.RootComponent.WorldMatrixWithScale; }` (44-47) ;
  - `component.Attach(Owner);` (543) et la cascade de `Attach` (391-394) : un composant enfant a le même `Owner` que son parent.
- Faits :
  - Pour un composant C, enfant du composant P, dans une entité E elle-même enfant de F : `C.World = C.local × P.World × F.root.World`, et `P.World = P.local × F.root.World`. Le transform de F entre donc deux fois.
  - Le même motif est répété dans les six membres cités.
  - Le test de D2 place le sprite en `Placement.ChildEntity` ; je n'ai pas relu le harnais pour savoir si le sprite y est racine ou enfant.
- Hypothèses : aucun test ne couvre un composant enfant dans une entité enfant ; non vérifié dans `CasaEngine.Tests`.

### D4 — Allocations à chaque frame dans `World.Update` et `World.Draw`
- Gravité : majeur (AGENTS.md §9.3, chemins chauds : `List<T>` temporaire, `foreach` sur un type qui alloue)
- Fichier : `CasaEngine/Framework/Scene/World/World.cs:894, 925, 966-984, 1323` ; `CasaEngine/Framework/Scene/Entities/Entity.cs:63, 1068-1079`
- Symbole : `World.Update`, `World.IsBoundingBoxDirty`, `Entity.ClearBoundingBoxDirty`, `World.Draw`
- Preuve :
  - `var toRemove = new List<Entity>();` (894), à chaque `Update` ;
  - `foreach (var component in actor.Components)` (974), où `Components` est `IEnumerable<EntityComponent> Components => _components;` (`Entity.cs:63`) ;
  - même `foreach (var component in Components)` dans `Entity.ClearBoundingBoxDirty` (`Entity.cs:1072`) ;
  - `var boundingFrustum = new BoundingFrustum(frame.ViewProjection);` (1323), à chaque `Draw`.
- Faits :
  - `IsBoundingBoxDirty` est appelé pour chaque entité dont la politique est `DynamicIndex` (925). C'est la politique par défaut : `EntityPolicySet.DynamicDefault` (`EntityPolicies.cs:41-45`) et `EntityPolicyResolver.ResolveEngineDefaultPolicySet` (`EntityPolicyResolver.cs:86`).
  - Quand la racine n'est pas marquée, la boucle sur `IEnumerable` s'exécute : l'énumérateur de `List<T>` passe par l'interface.
  - `EntityPolicyDiagnosticsBuilder` est, lui, un `struct` (1018) et n'alloue pas.
- Hypothèses :
  - L'énumérateur obtenu par `IEnumerable<T>` est boxé (comportement de .NET, non relu ici).
  - `BoundingFrustum` est une classe dans MonoGame ; ses sources n'ont pas été relues.
  - Aucun test d'allocation de `World.Update` n'a été trouvé (`rg` sur `AllocationWindow` et `GetAllocatedBytesForCurrentThread` croisé avec `World.Update` : aucun résultat).

### D5 — Les chargeurs du monde et des entités échouent sans contexte sur une clé absente
- Gravité : majeur (AGENTS.md §9.7, « valider les données au chargement et signaler les champs manquants avec du contexte », et §9.10)
- Fichier :
  - `CasaEngine/Framework/Scene/World/World.cs:1438, 1445` ;
  - `CasaEngine/Framework/Scene/Entities/Entity.cs:1341, 1344-1345, 1350` ;
  - `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:571-575, 578-588` ;
  - `CasaEngine/Framework/Scene/Entities/EntityReference.cs:21, 29, 37` ;
  - `CasaEngine/Framework/Gameplay/PlayerStartupSettings.cs:21-22, 29-31` ; `GameplayModeAsset.cs:25` ;
  - `CasaEngine/Framework/Scene/Entities/Components/PlayerStartComponent.cs:42`.
- Symbole : `World.Load`, `Entity.Load`, `SceneComponent.Load`, `EntityReference.Load(JObject)`, `PlayerStartupSettings.Load`, `GameplayModeAsset.Load`, `PlayerStartComponent.Load`
- Preuve :
  - `foreach (var entityReferenceNode in element["entity_references"])` (`World.cs:1438`) ;
  - `var node = element["root_component"]; if (node.Type == JTokenType.Object)` (`Entity.cs:1344-1345`) ; `foreach (var componentNode in element["components"])` (1350) ;
  - `LocalTransform = localTransformNode.GetLocalTransform();` quand le nœud est nul et `!AllowsMissingSceneData` (`SceneComponent.cs:573-575`), et `GetLocalTransform` lit `element["position"]` sans test (`JsonHelper.cs:176`) ;
  - `HUDClass = element.ContainsKey("hud_class") ? ... : element["hud_classClass"].GetString();` (`PlayerStartupSettings.cs:29-31`) ;
  - `PlayerIndex = (PlayerIndex)element["player_index"].GetInt32();` (`PlayerStartComponent.cs:42`), sans contrôle de plage.
- Faits :
  - Une clé absente donne une `NullReferenceException` ou une exception de Newtonsoft, sans nom de monde, d'entité ni de clé. `GetString` fait `element.Value<string>()` (`JsonHelper.cs:14`) ; `GetGuid` lève `ArgumentNullException` (`JsonHelper.cs:19`).
  - Le même fichier montre le comportement attendu : `DemoWorldFlag.Read` (`DemoWorldFlag.cs:26-27`), `WorldVirtualResolutionReader` (`WorldVirtualResolutionReader.cs:32-33, 74`) et `is_visible` (`Entity.cs:1332-1336`) nomment le monde ou l'entité et la clé.
  - `hud_classClass` est une clé de repli à la graphie fautive. Sans `hud_class`, la ligne 31 lit une clé que le sérialiseur n'écrit pas (`EditorAssetJsonSerializer.cs:139` écrit `hud_class`).
  - Même famille que D6 de `retrodoc-review-sprites.md` (fichier `.sprite`), sur d'autres chargeurs.
- Hypothèses : le message exact levé par Newtonsoft sur un jeton nul n'a pas été relu dans ses sources.

### D6 — `EntityAssetEditorPanel.TryLoadAsset` avale toutes les exceptions
- Gravité : majeur (AGENTS.md §9.10, « ne jamais avaler une exception en silence »)
- Fichier : `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs:252-281`, `CasaEngine.Editor/GameEditor.cs:6402-6405`
- Symbole : `EntityAssetEditorPanel.TryLoadAsset`, `GameEditor.TryOpenEntityAsset`
- Preuve : `catch { return false; }` (278-281) ; `if (!EntityAssetEditorPanel.TryLoadAsset(fullPath, out var entityAsset)) { return false; }` (6402-6405).
- Faits :
  - Une erreur de JSON, une clé absente (D5) ou un type de script introuvable donne `false`, sans journal ni message.
  - `TryOpenEntityAsset` renvoie `false` sans rien écrire.
  - Le message de `entity_asset.*` dit « see logs.read » (`EditorRemoteEntityAssetCommands.cs:224`), mais rien n'est journalisé sur ce chemin.
  - Même motif que D7 de `retrodoc-review-sprites.md` (`SpriteAssetInspectorPanel.TryLoadAsset`), dans un autre fichier.
- Hypothèses : l'appelant de la route (`AssetDocumentRoute`, ligne 5405) affiche peut-être un message générique ; non lu.

### D7 — `AddChild`, `RemoveChild`, `AddChildComponent` et `RemoveChildComponent` n'échouent pas sur un usage invalide
- Gravité : majeur (AGENTS.md §9.10, « échouer tôt sur un usage développeur invalide »)
- Fichier : `CasaEngine/Framework/Scene/Entities/Entity.cs:820-855` ; `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:30-31, 532-553`
- Symbole : `Entity.AddChild`, `Entity.RemoveChild`, `SceneComponent.AddChildComponent`, `SceneComponent.RemoveChildComponent`, `SceneComponent.Parent`, `SceneComponent.Children`
- Preuve :
  - `AddChild` ne teste que `actor.ListingWorld != null` (822), puis `_children.Add(actor); actor.Parent = this;` (830-831) ;
  - `RemoveChild` fait `_children.Remove(actor); actor.Parent = null;` puis lève `ChildRemoved` (841-847) sans tester le résultat de `Remove` ;
  - `public SceneComponent Parent { get; set; }` et `public List<SceneComponent> Children { get; } = new();` (30-31).
- Faits :
  - Une entité déjà enfant de A peut être ajoutée à B : elle est alors dans deux listes d'enfants, et `Parent` vaut B. Ni `null`, ni `this`, ni un cycle ne sont refusés.
  - `RemoveChild` d'une entité qui n'est pas enfant lève quand même `ChildRemoved`. `World.OnEntityChildRemoved` fait alors sortir cette entité du monde et détache ses composants (`World.cs:1695-1707`).
  - Même absence de contrôle pour `AddChildComponent` (déjà sous un autre parent) et `RemoveChildComponent` (non enfant), qui désactive et détache quand même (551-552).
  - `Parent` et `Children` sont modifiables de l'extérieur sans passer par `Attach`.
  - ADR-0076 n'interdit que la double appartenance liste du monde / parent.
- Hypothèses : aucune.

### D8 — `OctreeNode.MoveContainedItem` peut lever une `NullReferenceException` et perdre l'ancienne racine
- Gravité : question (le cas dépend de l'égalité exacte de bornes en flottant)
- Fichier : `CasaEngine/Framework/Scene/Spatial/Octree/OctreeNode.cs:93-113, 483-490, 542-589, 654-694`
- Symbole : `OctreeNode.MoveContainedItem`, `ResizeAndAdd`, `SplitChildren`, `TryTrimChildren`
- Preuve :
  - `container.Parent.ConsiderConsolidation();` (112), sans `?.`, alors que `RemoveItem` écrit `container.Parent?.ConsiderConsolidation();` (160) ;
  - l'ancienne racine n'est réutilisée que si `existingChild.Bounds == childBounds` (483) ; sinon un nouveau nœud est pris dans le cache (489).
- Faits :
  - Si l'objet sort des bornes de la racine et que son conteneur est la racine, `ResizeAndAdd` crée une nouvelle racine (109).
  - Si l'égalité de la ligne 483 échoue, l'ancienne racine n'est pas attachée à la nouvelle : son `Parent` reste nul (NRE en 112), et ses objets ne sont plus dans l'arbre.
  - `TryTrimChildren` (654-694) peut réduire la racine à un enfant, donc à des bornes bien plus petites que les ±100000 de `WorldSpatialServices.CreateDefault` (`WorldSpatialServices.cs:28`).
- Hypothèses : avec des bornes dyadiques de 100000, l'égalité tient sans doute en pratique ; je ne l'ai pas démontré.

### D9 — Chemin des déplacements différés mort, recherche linéaire à chaque déplacement
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Spatial/Octree/Octree.cs:97-106, 127-137`, `OctreeNode.cs:121-134, 624-648, 696-711`, `CasaEngine/Framework/Scene/World/World.cs:927, 950`
- Symbole : `OctreeNode.MarkItemAsMoved`, `Octree.ApplyPendingMoves`, `OctreeNode.TryGetContainedOctreeItem`
- Preuve : `rg "MarkItemAsMoved|HasPendingMove"` ne trouve que la déclaration (`OctreeNode.cs:121`) et les lectures et écritures internes (`OctreeNode.cs:132, 706`, `Octree.cs:135`).
- Faits :
  - Rien ne marque un objet en attente. `World.Update` appelle pourtant `ApplyPendingMoves` à chaque frame (950), qui parcourt tout l'arbre (`CollectPendingMoves`) pour rien.
  - `Octree.MoveItem` et `RemoveItem` cherchent l'objet dans tout l'arbre (`TryGetContainedOctreeItem`, parcours complet). `World.Update` appelle `Move` pour chaque entité marquée (927) : le coût est linéaire par entité déplacée.
  - `Octree.RayCast`, `OctreeNode.GetPreciseBounds`, `GetAllOctreeItems` et `CreateNewTree` n'ont pas d'appelant hors de leur fichier (`rg`).
- Hypothèses : aucune.

### D10 — Le dessin des enfants repose sur le corps virtuel de `SceneComponent.Draw`, et `Entity.Draw` ne dessine de sa liste que les `PrimitiveComponent`
- Gravité : question (le contrat n'est écrit nulle part ; ADR-0152 en garde une partie comme limite)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:518-524`, `CasaEngine/Framework/Scene/Entities/Entity.cs:1258-1281`, `IComponentDrawable.cs:5-9`
- Symbole : `SceneComponent.Draw`, `Entity.Draw`
- Preuve :
  - `public virtual void Draw(float elapsedTime) { for (...) { Children[i].Draw(elapsedTime); } }` (518-524), sans commentaire de documentation ;
  - `if (_components[i] is PrimitiveComponent sceneComponent) { sceneComponent.Draw(elapsedTime); }` (`Entity.cs:1269-1272`) ;
  - ADR-0152:33 : « Limit kept: an entity draws its root component, which goes down into its children, and among its other components only the primitive ones ».
- Faits :
  - `Entity.Draw` ne parcourt pas les composants enfants : seul le corps de base de `SceneComponent.Draw` le fait. Une surcharge qui n'appelle pas `base.Draw` cache donc toute sa sous-arborescence, sans erreur. D26 de `retrodoc-review-sprites.md` en est un cas ; la même note y relève `AnimatedSpriteComponent`, `TileMapComponent` et `VideoSpriteComponent`.
  - `Update` suit le même schéma (501-516) : un enfant n'est mis à jour que si la surcharge appelle `base.Update`.
  - Un `SceneComponent` non primitif mis dans la liste de l'entité (par `AddComponent`, `Entity.cs:869-880`) n'est jamais dessiné. Les données relues n'en contiennent pas : `jq` sur les `.world` et `.entity` de `Projects/` et `CasaEngine.Demos/` ne trouve dans les listes `components` que des types non dessinés (`SolidCylinderComponent`, `CharacterControllerComponent`, `OrbitCameraComponent`, etc.). `entity_asset.add_component` place toujours un `SceneComponent` en racine ou en enfant (`EditorRemoteEntityAssetCommands.cs:142-146`).
  - `World.Draw` passe toujours `0f` comme `elapsedTime` (`World.cs:1330`).
- Hypothèses : aucune.
- Piste : faire porter le parcours des enfants par `Entity.Draw`, ou documenter l'appel obligatoire à `base.Draw` ; à trancher par l'auteur.

### D11 — `Entity.GetComponent<T>` cherche sous la racine mais pas sous les composants de la liste
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Entity.cs:945-986`
- Symbole : `Entity.GetComponent<T>`
- Preuve : `FindSceneComponentRecursive(RootComponent)` (971), puis seulement `if (_components[i] is T component)` (979).
- Faits : un composant enfant d'un `SceneComponent` de la liste n'est jamais trouvé, alors qu'un composant enfant de la racine l'est. `GetBoundingBox` (1014-1021), lui, descend dans les deux.
- Hypothèses : aucune.

### D12 — `World.Load` garde les ids de réglages et de mode de jeu du document précédent
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/World/World.cs:1455-1476`
- Symbole : `World.Load`
- Preuve :
  - `if (element.ContainsKey("player_startup_settings_asset_id")) { PlayerStartupSettingsAssetId = ...; }` (1460-1463), et de même pour `game_mode_asset_id` (1455-1458) et `gameplay_mode_asset_id` (1465-1468) ;
  - juste après : « Absent means absent: a reload never keeps the id of the previous document. » (1470), pour `StartupCutsceneAssetId`.
- Faits : relu sur lui-même, un monde dont le nouveau document n'a plus ces clés garde les ids précédents, contrairement à la cinématique de départ, au drapeau démo et à la résolution (1471-1485).
- Hypothèses : aucune.

### D13 — `World.Clear` ne vide pas les contrôleurs de joueur
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/World/World.cs:46, 318-375, 668-683, 749`
- Symbole : `World.ClearCore`, `World.InitializePlayerControllers`
- Preuve : `_playerControllers.Add(playerController);` (749) est la seule écriture (`rg "_playerControllers"`) ; `ClearCore` ne le vide pas et n'appelle pas `UnPossess`.
- Faits :
  - Après `Clear`, `PlayerControllers` garde des contrôleurs dont le pion est détruit.
  - Un `LoadContent` suivant sur le même objet en ajoute d'autres. `GameManager` parcourt la liste (`GameManager.cs:800`).
- Hypothèses : `GameManager` charge une nouvelle copie à chaque monde (`GameManager.cs:178`). Le cas ne se produit donc que si un monde est réutilisé après `Clear` (par exemple `SetWorldToLoad(World)`, non relu).

### D14 — Une exception de `Detach` arrête le vidage du monde à mi-chemin
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/World/World.cs:465-507, 522-560, 945, 1600`
- Symbole : `World.ClearEntitiesCore`, `World.Update` (retrait), `World.RemoveEntityImmediate`, `DetachComponentsOfDiscardedEntity`
- Preuve : `DetachComponentsOfDiscardedEntity(entity);` (533, 945, 1600), avec `tolerateFailures = false` par défaut (465), qui appelle `component.Detach()` sans `try` (493-496).
- Faits :
  - Une exception d'un `Detach` sort de la boucle de `ClearEntitiesCore` : `_entities`, `Solids`, l'index spatial et le bus ne sont pas vidés (542-550).
  - Dans `Clear`, les étapes suivantes ne s'exécutent pas : `DisposePhysicsWorldContext` (373) et `ReleasePlayerStartupSettings` (374).
  - Seul le retour arrière d'une entrée ratée tolère ces exceptions (1264, ADR-0251). Les rappels `OnDisable` et `OnEndPlay`, eux, sont tolérés (ADR-0257, `Entity.cs:1100-1112`).
- Hypothèses : aucune.

### D15 — `GameplayModeRunner.Restart` ne remet pas les objectifs à zéro, et un mode annulé n'est pas arrêté
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Gameplay/GameplayModeRunner.cs:51-54, 86-97`, `GameplayMode.cs:44-46`, `ObjectiveGameplayMode.cs`, `CollectItemsObjective.cs:7-16`, `SurviveTimerObjective.cs:9-23`
- Symbole : `GameplayModeRunner.Restart`, `GameplayModeRunner.Update`
- Preuve :
  - `CurrentState.Phase = GameplayPhase.Playing; CurrentMode.Restart();` (95-96), avec `public virtual void Restart() { }` (`GameplayMode.cs:44-46`) ;
  - `ObjectiveGameplayMode` ne surcharge pas `Restart` ;
  - `else if (result == GameplayResult.Cancelled) { CurrentState.Phase = GameplayPhase.Stopped; }` (51-54), sans `CurrentMode.Stop()`.
- Faits :
  - Après `Restart`, `IsCompleted`, `CurrentCount` et `_elapsedTime` des objectifs restent ceux d'avant : le `Update` suivant rend aussitôt `Success`.
  - Un mode annulé par son propre résultat garde ses écouteurs inscrits sur le bus (`ObjectiveGameplayMode.Stop`, 56-65, n'est pas appelé).
  - `rg "GameplayModeRunner\.(Restart|Abort|Pause|Resume)"` ne trouve aucun appelant hors des tests.
- Hypothèses : aucune.

### D16 — `PlayerStartupSettings` : nom court par défaut et champs sans lecteur
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Gameplay/PlayerStartupSettings.cs:14-15`
- Symbole : `PlayerStartupSettings.AIControllerClass`, `HUDClass`
- Preuve : `public string AIControllerClass { get; set; } = nameof(AIController);` (14).
- Faits :
  - La valeur par défaut est le nom court `AIController`, alors que la même classe décrit `PlayerControllerClass` comme un nom complet (ADR-0075, lignes 9-12).
  - `rg "\.AIControllerClass|\.HUDClass"` ne trouve que le sérialiseur de l'éditeur (`EditorAssetJsonSerializer.cs:138-139`) et des tests : aucun code du runtime ne les lit.
- Hypothèses : aucune.

### D17 — Code mort ou inutilisable : `ChildActorComponent`, `SpawnEntity<T>`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/ChildActorComponent.cs:7-36`, `CasaEngine/Framework/Scene/World/World.cs:377-390`
- Symbole : `ChildActorComponent`, `World.SpawnEntity<T>`
- Preuve :
  - `private Entity Actor` (9), écrit seulement par le constructeur de copie (25) ; `rg "ChildActorComponent"` ne trouve que ce fichier ;
  - `var entity = (T)Game.AssetContentManager.LoadCopy<T>(id).Clone();` (387), où `Entity.Clone()` renvoie `new Entity(this)` (`Entity.cs:328-331`).
- Faits :
  - `ChildActorComponent` n'a ni chargement ni setter public : son `Actor` est toujours nul, et sa boîte vide (35).
  - `SpawnEntity<T>(Guid)` lèverait `InvalidCastException` pour tout `T` dérivé d'`Entity` qui ne surcharge pas `Clone`. `rg "class \w+\s*:\s*Entity\b"` ne trouve aucune sous-classe : le défaut est latent.
  - `SpawnEntity<T>(string)` n'utilise pas `T` et rend `Entity` (377).
- Hypothèses : aucune.

### D18 — Les entités enfants et `IsEnabled` ne sont ni écrits ni lus
- Gravité : question (aucun ADR lu ne dit si un `.entity` ou un `.world` doit porter des entités enfants)
- Fichier : `CasaEngine/Framework/Scene/Entities/Entity.cs:1296-1356`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:94-136`, `CasaEngine.Editor/Controls/EntityAssetHierarchyPanel.cs:198-215`
- Symbole : `Entity.Load`, `EditorEntityJsonSerializer.SaveEntity`
- Preuve : `rg "\"children\"|\"is_enabled\""` dans `CasaEngine` et `CasaEngine.EditorServices` ne trouve rien pour les entités (seulement `StaticModelNode` et un autre sérialiseur).
- Faits :
  - `SaveEntity` écrit la racine, la liste, le script et `is_visible` (104-107), mais ni les enfants ni `IsEnabled`.
  - Le panneau de hiérarchie d'un asset d'entité affiche pourtant des enfants (`BuildTreeItem`, 209-212). Un `.entity` chargé n'en a jamais.
  - Une entité enfant créée par code ou par l'éditeur du monde est perdue à la sauvegarde.
- Hypothèses : l'éditeur du monde (S29) ne crée peut-être pas d'enfants persistants ; non lu.

### D19 — L'aperçu d'un asset d'entité fait tourner l'instance qui sera sauvegardée
- Gravité : question
- Fichier : `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs:50-54, 156, 194-197, 305-309`, `CasaEngine.Editor/Runtime/PreviewWorldDriver.cs:109-121`
- Symbole : `EntityAssetEditorPanel.EnsurePreviewWorldCreated`, `TrySaveLoadedAsset`, `PreviewWorldDriver.Tick`
- Preuve :
  - `UpdateMode = PreviewWorldUpdateMode.Continuous` (53) ; `world.AddEntity(_entity);` (308) ;
  - `World.Update(seconds);` (`PreviewWorldDriver.cs:116`) ;
  - `EditorAssetWriterService.SaveAsset(_loadedRelativePath, _entity, ...)` (156).
- Faits :
  - L'entité de l'asset est elle-même l'entité du monde d'aperçu : ses composants sont entrés dans un monde, mis à jour à chaque frame, puis la même instance est écrite.
  - D32 de `retrodoc-review-sprites.md` montre qu'une entrée dans un monde réécrit des champs sérialisés d'une caméra.
- Hypothèses : un composant qui change son état en `InitializeWithWorld` ou en `Update` (caméra, déplacement) écrit cet état dans le `.entity`. Non observé.

### D20 — Un panneau d'asset d'entité reste enregistré quand son onglet n'a pas pu être créé
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:6412-6438, 6763-6769`
- Symbole : `GameEditor.TryOpenEntityAsset`, `SaveDirtyEntityAssetEditors`
- Preuve : `_entityAssetEditorPanels.Add(panelId, entityAssetEditorPanel);` (6415), puis `if (panelNode == null || targetGroup == null) { return false; }` (6435-6438).
- Faits :
  - Le panneau, son monde d'aperçu et son entité restent dans le dictionnaire sans onglet, ni retrait ni `Dispose`.
  - `SaveDirtyEntityAssetEditors` parcourt tout le dictionnaire (6765-6768), y compris ce panneau. Le pilotage distant, lui, le tient pour fermé (`GameEditor.Remote.cs:673-683`).
- Hypothèses : aucune.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherche `rg -i "psx|playstation|decomp|reverse.engineer|original (engine|game)|alundra|16\.16|fixed.point"` sur tout le périmètre lu. Seule ligne trouvée : `World.cs:445`, « a tile map placed as the root component - the Alundra port places it there - never released anything ». Elle nomme un projet consommateur, mais le code (détacher aussi la racine, ADR-0248) n'imite aucun matériel.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Règle de contact « moyenne des rayons » des cylindres solides
- Fichiers : `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs:8-16, 41, 98`
- Symboles : `SolidRadiusRule.Average`, `SolidRegistry.RadiusRule`, `SolidRegistry.Touches`
- Preuve :
  - `var reach = RadiusRule == SolidRadiusRule.Sum ? moverRadius + solid.Radius : (moverRadius + solid.Radius) * 0.5f;` (98), `Average` par défaut (41) ;
  - ADR-0269:31 : « `RadiusRule`, the inclusive bounds of the vertical window and of the cone, and the rule `rA` are choices of this record, to be measured by the game against its own reference ».
- Ce que la feature reproduit : deux corps se touchent à la moyenne de leurs rayons, et non à leur somme. Ce n'est pas la règle géométrique usuelle.
- Pourquoi c'est un soupçon : la règle par défaut n'est pas géométrique, et l'ADR renvoie à « la référence » du jeu. Mais ni le code ni ADR-0269 ni `walk-mesh-tasks.md` ne nomment la PSX, un jeu d'origine ou la décompilation.
- Systèmes qui en dépendent : S06 (contrôleur en mode walk mesh), S05 (`SolidCylinderComponent`).
- Piste : demander à l'auteur si la moyenne des rayons reproduit le jeu porté.

Aucune feature du périmètre n'avance par frame :
- `SurviveTimerObjective` (`SurviveTimerObjective.cs:18`) et `GameplayModeRunner` (`GameplayModeRunner.cs:37`) cumulent `frameTime.DeltaTime` ;
- `UpdateSequence` (`World.cs:187, 889`) est un compteur qui ne pilote aucun mouvement ;
- `TickPolicy.EveryFrame` décide si une entité est mise à jour, pas de combien elle avance.

Les événements de segments et de régions sont émis par pas du système de mouvement (`SegmentTriggerSystem.cs:220`, `GroundRegionSystem.cs:178`). Leur cadence relève de S06, non lu.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — `LoadCopy<Entity>(id).Clone()` écrit trois fois : deux copies par instanciation
- Fichiers et symboles : A = `World.SpawnEntity<T>(string)` et `SpawnEntity<T>(Guid)` ; B = `EntityReference.Load(AssetContentManager)` ; C = `EntityReference.CreateFromAssetInfo`.
- Preuve : `World.cs:380, 387` ; `EntityReference.cs:58, 75`.
- Ce qu'ils font en commun : ils prennent une copie de l'asset, puis la clonent aussitôt et jettent la première copie.
- Qui appelle A : `World.InitializePlayerControllers` (678) ; autres appelants non cherchés. Qui appelle B : `World.LoadFromEntityReference` (775). Qui appelle C : non cherché.
- Systèmes qui en dépendent : S02, S09 (gestionnaire d'assets).
- Piste : une seule copie, si `LoadCopy` rend déjà une instance propre à l'appelant (à vérifier dans S09).

### X2 — Séquences d'entrée et de sortie d'une entité écrites plusieurs fois dans `World`
- Fichiers et symboles :
  - entrée : A = `InternalAddEntities` (`World.cs:1186-1198`), B = `AddEntityReferenceImmediate` (1547-1557), C = `OnEntityChildAdded` (1676-1683) ;
  - sortie : D = la boucle `toRemove` de `Update` (936-945), E = `ClearEntitiesCore` (529-534), F = `RemoveEntityImmediate` (1589-1600), G = `OnEntityChildRemoved` (1698-1706), H = `RollBackFailedEntry` (1243-1264).
- Preuve : les mêmes appels (`AttachDetachedComponents`, `Initialize`, `InitializeWithWorld`, `MessageBus.RegisterEntity`, `SubscribeEntityTree`, `NotifyEntityAddedRecursive`, `CompleteEntry`) dans un ordre qui varie. A inscrit au bus avant d'ajouter à la liste, B ajoute à la liste avant `InitializeWithWorld`.
- Ce qu'ils font en commun : faire entrer ou sortir une entité selon ADR-0251 et ADR-0255. Divergences :
  - E ne lève pas `EntityRemoved` : les systèmes reçoivent `EntitiesClear` à la place ;
  - C n'indexe pas l'enfant, ce qui est voulu (ADR-0152:34) ;
  - D14 ne touche que D, E et F.
- Qui appelle : A est appelé par `LoadContent`, `InitializePlayerControllers` et `Update` ; B et F par l'éditeur (internes) ; C et G par les événements d'`Entity` ; H par A, B et C.
- Systèmes qui en dépendent : S02, S29 (éditeur du monde), S01.
- Piste : deux méthodes privées « entrer » et « sortir », paramétrées par ce qui diffère.

### X3 — Mécanique d'événements commune à `SegmentTriggerSystem` et `GroundRegionSystem`
- Fichiers et symboles : A = `SegmentTriggerSystem.Evaluate` / `EvaluateController` ; B = `GroundRegionSystem.Evaluate` / `EvaluateController`.
- Preuve :
  - `SegmentTriggerSystem.cs:235-259, 275-365`, contre `GroundRegionSystem.cs:188-215, 217-279` ;
  - même file `_pendingEvents` remplie puis levée et vidée ;
  - même échange de listes `previous` / `...Next` sur le contrôleur ;
  - même fusion ordonnée pour les sorties et les entrées ;
  - même `DrawDebug` par segments de ligne ;
  - `IsFinite(Vector3)` est écrit à l'identique dans `GroundRegionSystem.cs:312` et `SolidRegistry.cs:301` ;
  - `FindSegment` et `FindPoint` (`SegmentTriggerSystem.cs:396-446`) sont la même recherche dichotomique.
- Ce qu'ils font en commun : calculer l'appartenance d'un personnage à un ensemble ordonné et en déduire entrée, présence et sortie.
- Qui appelle : les deux `Evaluate` sont internes et appelés « par le système de mouvement » (commentaires `SegmentTriggerSystem.cs:220`, `GroundRegionSystem.cs:178`). `CharacterMotionSystem` (S06) n'a pas été lu.
- Systèmes qui en dépendent : S06.
- Piste : ADR-0285 fait de `SegmentTriggers` le modèle de `GroundRegions`. Un noyau commun d'appartenance par ordre est possible.

### X4 — `EntityPolicySet.DynamicTransformAnimated` et `DynamicGeometryAnimated` sont identiques
- Fichiers et symboles : `EntityPolicies.cs:59-63` et `65-69`.
- Preuve : les deux valent `(Movable, EveryFrame, DynamicIndex, GeometryAnimated)`.
- Ce qu'ils font en commun : le même jeu de politiques sous deux noms.
- Qui appelle A (`DynamicGeometryAnimated`) : `EntityPolicyResolver.AccumulateDefaults` (127-128, `SkinnedMeshComponent`). Qui appelle B : `CharacterControllerComponent.cs:177`.
- Systèmes qui en dépendent : S06, S13.
- Piste : soit une erreur de valeur pour B, qui devrait peut-être porter un rendu `Static`, soit un alias. À trancher par l'auteur.

### X5 — `Entity._componentsForUpdate` répète `_components`
- Fichiers et symboles : `Entity.cs:48-49`, `873-874`, `925-926`, `1209-1218`.
- Preuve : les deux listes ne sont écrites qu'ensemble, par `Add` et `Remove` (`rg "_componentsForUpdate"`).
- Ce qu'ils font en commun : la même liste, dans le même ordre.
- Qui l'utilise : `Entity.Update` seulement.
- Systèmes qui en dépendent : S02.
- Piste : une seule liste.

### X6 — Union des boîtes des descendants écrite deux fois
- Fichiers et symboles : A = `TransformComponent.GetBoundingBox` / `AccumulateDrawableDescendantBounds` (`TransformComponent.cs:46-76`) ; B = `SceneComponent.ExpandByDrawableDescendants` (`SceneComponent.cs:282-299`).
- Preuve : même parcours récursif qui saute `PhysicsBaseComponent` et étend la boîte par `IComponentDrawable.GetBoundingBox()`. ADR-0152:31 : « A root that already counts its descendants (`TransformComponent`, ...) has them counted a second time ».
- Qui appelle A : `SceneComponent.BoundingBox` par virtualité, donc `Entity.GetBoundingBox` (1010). Qui appelle B : `Entity.GetBoundingBox` (1011, 1019).
- Systèmes qui en dépendent : S02, S13.
- Piste : A peut appeler B.

### X7 — Deux calculs de la pose monde qui ne donnent pas le même résultat
- Fichiers et symboles : A = `WorldMatrixWithScale`, `WorldMatrixNoParentScale`, `WorldMatrixNoScale` (`SceneComponent.cs:33-91`) ; B = `Position`, `Orientation`, `Scale` (113-219).
- Preuve : A compose par produit de matrices, B additionne les positions et les quaternions (D1, D2). Les deux répètent la double application de D3.
- Qui appelle A : le rendu (sprites, modèles, `GetBoundingBox`). Qui appelle B : le gizmo (`ITransformableObject`), `SolidRegistry`, `GroundRegionSystem`, les cinématiques (D1).
- Systèmes qui en dépendent : tous ceux qui placent des composants.
- Piste : dériver B de A.

### 3.2 Candidats

### C1 — `World.Solids` et `World.MovementObstacleProbe`
- Fichiers et symboles : `World.cs:118` (`MovementObstacleProbe`), `World.cs:138` (`Solids`), `SolidRegistry.Touches`.
- Preuve : ADR-0269:20 : « A controller in walk mesh mode asks the obstacle probe of the game first ..., then the registry ».
- Ce qu'ils font en commun : bloquer un personnage par d'autres corps.
- Qui appelle : le contrôleur de personnage (S06, non lu).
- Piste : l'ADR assume les deux couches (règle du jeu d'abord, registre ensuite). Probablement pas un doublon ; laissé à S06.

### C2 — `GameplayModeRunner` / `GameplayMode` et `World.GameplayProxy`
- Fichiers et symboles : `World.cs:185, 426-431, 864-880` (mode de jeu), `World.cs:140, 606-614, 958-961` (script du monde).
- Preuve : les deux sont créés au chargement du monde à partir d'un nom de classe du jeu (`GameplayModeAsset.CreateMode`, `GameplayModeAsset.cs:18` ; `CreateGameplayProxy`, `World.cs:630`) et mis à jour à chaque `Update` du monde (892 et 960).
- Ce qu'ils font en commun : porter la logique de partie d'un monde.
- Piste : rôles distincts possibles (objectifs contre script). À confirmer par l'auteur.

### C3 — `EntityAssetHierarchyPanel` et la hiérarchie de l'éditeur du monde
- Fichiers et symboles : `EntityAssetHierarchyPanel` (lu) ; le panneau de hiérarchie du monde (`EntitiesPanel.cs`, S29, lu seulement aux lignes 800-829).
- Preuve : `EntityAssetHierarchyPanel` construit un `MGTreeView` d'entités et suit `ChildAdded`, `ChildRemoved` et `NameChanged` (198-215, 292-307). Le panneau du monde n'a pas été relu.
- Piste : à comparer dans la revue de S29.

## 4. Réponses aux points de la fiche S02

1. `World.cs:617`, « TODO : check if we have to do it only once just here » : confirmé, toujours présent. Le second `InternalAddEntities` (618) sert aux entités créées par `GameplayProxy.InitializeWithWorld` (612-613). Sans lui, elles entreraient au premier `Update` (898), donc après `BeginPlay`. Laissé ouvert : la question appartient à l'auteur.
2. `OctreeNode.cs:292`, « TODO : check if IsVisible is true » : écarté comme défaut. La visibilité est déjà testée par `Entity.Draw` (`Entity.cs:1260`, `IsVisibleInHierarchy`), après la requête de l'index (`World.cs:1324-1331`). Le TODO est périmé.
3. `EntityComponent.cs:56`, `[Obsolete]` sur `OnEnabledValueChange` : confirmé. Le moteur l'appelle encore, volontairement, depuis `Entity.OnEnabledValueChange` (`Entity.cs:779-806`, ADR-0257).
4. `Entity.cs:284`, `[Obsolete]` sur `UpdatesEnabled` : confirmé. Le chargement lit encore `updates_enabled` (1325-1328) comme surcharge héritée (`EntityPolicyState.SetLegacyUpdatesEnabledOverride`). Le sérialiseur de l'éditeur ne l'écrit plus (`EditorEntityJsonSerializer.cs:94-136`).
5. « Mentions PSX : rien relevé » : confirmé, à une mention près, celle du portage d'Alundra (`World.cs:445`), qui n'est pas une imitation (2.1). Un soupçon est ajouté : H1.
6. « Doublons candidats : aucun ; `OctreeWorldSpatialIndex` est une enveloppe » : confirmé pour l'enveloppe, qui ne fait que déléguer (`OctreeWorldSpatialIndex.cs:18-66`). Contredit pour le reste : X1 à X7 et C1 à C3.
7. `ArrowComponent`, « base non vérifiée » : vérifié, `ArrowComponent : StaticModelComponent` (`ArrowComponent.cs:10`). Voir la section 5.
8. `SceneComponent`, « nom seul » : lu en entier. Voir D1, D2, D3, D7, D10.
9. `Octree<T>`, « nom seul » : lu en entier. Voir D8, D9.
10. `GroundRegionSystem`, « nom seul » : lu en entier. Voir X3. Aucun défaut propre.
11. `GameplayEventBus`, « nom seul » : lu, sans défaut propre ; voir D15 pour son usage par les objectifs.
12. Composants « tous `SceneComponent` » (`TransformComponent`, `UnresolvedComponent`, `PlayerStartComponent`, `ChildActorComponent`) : confirmé par leurs déclarations. Voir D17 pour `ChildActorComponent`.
13. Outil d'éditeur :
    - `TryOpenEntityAsset` est en ligne 6400, sa route en ligne 5405 : confirmé ;
    - `SaveDirtyEntityAssetEditors` est appelé par `SaveCurrentProject` (2991, appel en 3017) : confirmé ;
    - commandes distantes : les six sont confirmées (`EditorRemoteEntityAssetCommands.cs:32, 56, 88, 113, 167, 187`) ;
    - « Partiel : non vérifié » : voir D6, D18, D19, D20 ;
    - « Undo/redo non relevés » : relevé. Chaque modification distante passe par le contexte d'historique du panneau (`EditorWorldOperations.SetProperty`, `AddComponent`, `TryRemoveComponent` avec `opened.Context`, lignes 103-108, 155-162, 178 ; ADR-0145). Les raccourcis ne sont pas relevés.
14. Démos et tests : non audités (preuve d'usage seulement, consigne).

## 5. Rattachements (P21)

- `ArrowComponent` : il dérive de `StaticModelComponent` (`ArrowComponent.cs:10`) et construit un maillage (`StaticModelMesh`, 54-55). Il irait mieux en S13 (modèles 3D).
- `SolidRegistry` (`Scene/Solids/`) : il n'est consulté que par un contrôleur de personnage en mode walk mesh (`SolidRegistry.cs:21-22`, ADR-0269:20). Son API lit `CharacterControllerComponent` (157-164). Il irait mieux en S06, à côté de `SolidCylinderComponent` (S05).
- `SegmentTriggerSystem` (`Scene/WalkMeshes/`) et `GroundRegionSystem` (`Scene/Regions/`) : ils évaluent des listes de `CharacterControllerComponent` (`SegmentTriggerSystem.cs:235`, `GroundRegionSystem.cs:188`), « once per step » du système de mouvement. Ils iraient mieux en S06. Le monde ne fait que les porter (`World.cs:125, 131`).
- `RenderProjectionComponent` : non lu, pas de proposition.

## 6. Limites de lecture

- `GameEditor.cs` n'a été lu qu'aux lignes citées. L'appelant de la route `AssetDocumentRoute` et l'affichage d'un échec d'ouverture (D6) ne sont pas lus.
- `EntityDetailsPanel.cs` (1600 lignes, inspecteur des assets d'entité) n'est pas lu : il appartient à S29. Ce qu'il fait d'une modification non suivie par l'historique pendant une session de Play n'est donc pas vérifié pour les assets d'entité (comparer D24 de `retrodoc-review-sprites.md`).
- `EditorWorldOperations`, `EditorRemoteWorldModel`, `EditorRemoteEntityAssets` : non lus.
- `CharacterMotionSystem` (S06), qui appelle les `Evaluate` des segments et des régions : non lu.
- Les sources de MonoGame (`BoundingFrustum`), de .NET (énumérateur boxé) et de Newtonsoft (jeton nul) ne sont pas relues : D4 et D5 le portent en hypothèses.
- Serena n'a servi qu'aux références de `SceneComponent.Orientation`. Les autres recherches d'appelants sont faites par `rg` ; une absence n'y est pas une preuve absolue. CodeGraph n'a pas servi.
- Tests : `StaticSpriteWorldTransformTests` est lu aux lignes 235-274 comme preuve d'usage. Le harnais (`Placement.ChildEntity`) n'est pas relu (D3).
- Aucun build, aucun test, aucun lancement, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 20 (3 bloquants, 4 majeurs, 9 mineurs, 4 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 1
- Doublons constatés (X) : 7
- Doublons candidats (C) : 3
- Défauts ajoutés le 2026-12-23, partie 8 (D21 à D22) : 2 (2 mineurs)
- Défauts ajoutés le 2026-12-23, partie 8 (D23 à D24) : 2 (2 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.4), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `766750000`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D21 — Enregistrer une entité supprime la clé `flow_graph` du fichier
- Gravité : mineur (aucun code du moteur ni de l'éditeur ne lit cette clé ; seule une donnée héritée est perdue)
- Fichier : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:94-136`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:33, 45-47`
- Symbole : `EditorEntityJsonSerializer.SaveEntity`, `EditorAssetJsonSerializer.TrySerialize`
- Preuve : `rootObject = new JObject();` (`EditorAssetJsonSerializer.cs:33`), puis `SaveEntity` n'écrit que `id`, `name`, les cinq politiques, `is_visible`, `root_component`, `components`, `script_class_name` et `script` (94-136). `rg "flow_graph" --glob "*.cs"` ne trouve que des données de test (`CasaEngine.Tests/Physics/WalkMeshSampleData.cs:265`), aucun code qui lit la clé. Elle est présente dans `Projects/RPGDemo/Entities/character_link.entity:161`, `Projects/SampleProject/Entities/Box.entity` et `CasaEngine.Demos/Content/EditorWorld/Entities/Box.entity`.
- Faits :
  - Le document est réécrit à partir d'un `JObject` neuf : toute clé que le chargeur ne relit pas disparaît à l'enregistrement.
  - Observé sur une copie de `RPGDemo` : après `entity_asset.save`, `flow_graph` est absente du fichier (trace du rédacteur S02b).
  - 23 fichiers `.world` de `Projects/` contiennent aussi `flow_graph` (5 occurrences dans `Projects/RPGDemo/DefaultWorld.world`).
- Hypothèses : les entités écrites en ligne dans un `.world` (`SaveEntityReference`, `EditorEntityJsonSerializer.cs:217-226`, qui appelle `SaveEntity`) perdent la clé de la même façon à l'enregistrement du monde ; non observé. Que la clé soit un reste volontairement abandonné : à confirmer par l'auteur.

### D22 — `EntityAssetEditorPanel.ReloadFromDisk` n'a aucun appelant
- Gravité : mineur (code mort ; conséquence visible : un `.entity` modifié hors de l'éditeur n'est pas relu tant que l'onglet est ouvert)
- Fichier : `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs:117-137`, `CasaEngine.Editor/GameEditor.cs:6412-6423`
- Symbole : `EntityAssetEditorPanel.ReloadFromDisk`, `GameEditor.TryOpenEntityAsset`
- Preuve : `rg "ReloadFromDisk" --glob "*.cs"` ne trouve, pour l'entité, que la déclaration (`EntityAssetEditorPanel.cs:117`). Les panneaux de matériau, de sprite et de particules sont relus par `RefreshSaved*Panels` (`GameEditor.cs:980, 1003, 1073`), alors qu'aucune méthode équivalente n'existe pour les entités. `TryOpenEntityAsset` n'appelle `LoadAsset` que lorsqu'il crée le panneau (6420-6423).
- Faits :
  - Rouvrir un asset d'entité déjà ouvert, modifié ou non, ne relit jamais le fichier.
  - L'éditeur n'a ni bouton ni menu Reload pour ce document.
- Hypothèses : aucune.

### D23 — Le cache des politiques d'une entité ne suit pas l'ajout ou le retrait d'un composant enfant
- Gravité : mineur (résultat faux latent : des valeurs par défaut périmées)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:532-553`
- Symbole : `SceneComponent.AddChildComponent`, `SceneComponent.RemoveChildComponent`, `EntityPolicyState.GetConfiguredPolicySet`, `EntityPolicyResolver.AccumulateDefaults`
- Preuve : `AccumulateDefaults` descend dans `sceneComponent.Children` (`EntityPolicyResolver.cs:144-152`). Le cache n'est recalculé que si `_configuredPolicySetDirty` est vrai (`EntityPolicyState.cs:150-159`). `rg InvalidateConfiguredPolicySet` ne trouve que les setters de `EntityPolicyState` et `Entity.cs:108, 878, 930` (`RootComponent`, `AddComponent`, `RemoveComponent`) : rien dans `SceneComponent`.
- Faits : en mode `EngineDefault`, un composant enfant ajouté ou retiré après la première résolution (le premier `World.Update`) ne change pas les politiques. Par exemple, un `SkinnedMeshComponent` ajouté sous une racine `StaticModelComponent` laisse l'entité en `Never` et `StaticIndex`.
- Hypothèses : aucun cas observé dans le dépôt. Je n'ai pas vérifié si `component.add` avec `parent_component_id` (`EditorRemoteEditCommands.cs:210`) le déclenche dans un monde déjà mis à jour.

### D24 — La copie d'une entité enfant garde le `Parent` de l'original sans être dans ses enfants
- Gravité : mineur (latent : aucun appelant du dépôt n'ajoute une telle copie à une liste du monde)
- Fichier : `CasaEngine/Framework/Scene/Entities/Entity.cs:302-311`
- Symbole : `Entity(Entity)`, `Entity.Clone`, `World.ThrowIfChildEntity`
- Preuve : `Parent = entity.Parent;` (308) ; les drapeaux hérités sont calculés sur ce parent (310-311). `ThrowIfChildEntity` ne refuse que si `parent.ChildList.Contains(entity)` (`World.cs:404-405`).
- Faits : `world.AddEntity(enfant.Clone())` est accepté. La copie devient une entité racine dont `Parent` n'est pas nul. Ses matrices sont alors multipliées par la racine du parent de l'original (`SceneComponent.cs:44-47`), ses drapeaux suivent ce parent (`Entity.cs:576-578`), et `Destroy` passe par `World.OnChildEntityDestroyed` (`Entity.cs:1119-1122`). Le duplicata de l'éditeur reçoit son parent par `EditorWorldOperations.DuplicateEntity` (`EntitiesPanel.cs:812-815`).
- Hypothèses : je n'ai pas lu `EntityWorldPlacement.Enter` ; je suppose qu'il appelle `AddChild`, qui réaffecte `Parent`.
