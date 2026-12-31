# Selection list of the editor viewport: cost, use, correctness

- Date: 2026-12-31
- Commit read and measured: `fd9319005` (visibility index and hierarchy tree fix, not in `main` yet)
- Question of the author: the viewport still rebuilds its own selection list at each entity added or removed, and the effect is not measured. Check it, and say how modern engines do it.
- Method: code reading; one throwaway program outside the repository, run by hand (section 9); official documentation and public source of the engines. No fix, no production code changed, no editor launched, no test suite run.
- Reading: **[read]** comes from the code, **[measured]** from a run, **[hypothesis]** is not proven. "The pool" is the list of objects a click can select.

## 1. Short answers

1. **The defect is real but small.** With 1,000 entities one add costs 0.14 to 0.22 ms, and 160 removals plus 160 additions cost 41 to 62 ms. With 10,000 entities: 1.1 to 1.2 ms and 305 to 331 ms. One add never fills a 16.6 ms frame at these sizes; a gesture on many entities does.
2. **The pool can be removed.** Its only real reader is the click. Walking the world at the click costs the same as walking the pool (about 3 ms at 10,000 entities in Debug), so nothing is lost and every rebuild disappears.
3. **The refresh also has a side effect that matters more than its time:** any entity that enters or leaves the world reduces a multiple selection to one entity, and replaces a selected sub-component by the root.
4. **The spatial index does not fit as the source of the click.** It has root entities only and does not count children that draw nothing. It is not needed at these sizes either.
5. **Two hierarchy panels cost much more than the viewport.** The world hierarchy takes 94 to 126 ms at 500 entities and 0.2 to 0.5 s at 1,000 for a single entity that enters, during Play too. The entity asset hierarchy still rebuilds at each event.
6. **Advice:** remove the pool and walk the world at the click (option C), then treat the world hierarchy as the next performance subject.

## 2. How it works [read]

`WorldViewportPanel` listens to `EntityAdded`, `EntityRemoved` and `EntitiesCleared` of the world it shows. Each event calls `EditorViewportGizmoController.RefreshWorldSelection`, at once, which:

1. walks every entity and its children into a new list (`GetViewportSelectableObjects`);
2. builds two more lists and a set, and looks for dead adapters (`TransformGizmoComponent.SetSelectionPool`);
3. empties the selection of the gizmo, puts back one object and refreshes the gizmo.

The cost of an event is proportional to the size of the world, so N events cost N times that size.

The coordinator's reading is confirmed on every point.

**The 0.33 s of commit `662723174` did not include the viewport [read].** The figure comes from a headless desktop without a graphics device, and the test of that commit creates an `EntitiesPanel` alone. The cost below comes on top of it.

## 3. Cost [measured]

Debug build. Two runs by hand on a busy machine (68 % load, then falling); both values are given. "Views" is the number of viewports on the same world.

| Entities | Views | One add, ms | Memory per add | 160 + 160, ms | 160 + 160, memory |
|---:|---:|---:|---:|---:|---:|
| 100 | 1 | 0.02 / 0.03 | 9 KB | 1.8 / 2.8 | 1 MB |
| 1,000 | 0 | 0.001 / 0.002 | 0 | 0.3 / 0.5 | 0.1 MB |
| 1,000 | 1 | 0.14 / 0.22 | 63 KB | 41 / 62 | 19 MB |
| 1,000 | 3 | 0.43 / 0.64 | 189 KB | 90 / 96 | 57 MB |
| 5,000 | 1 | 0.44 / 0.62 | 411 KB | 123 / 171 | 127 MB |
| 5,000 | 3 | 1.1 / 1.2 | 1.2 MB | 409 / 513 | 382 MB |
| 10,000 | 0 | 0.001 / 0.001 | 0 | 0.6 / 0.9 | 0.1 MB |
| 10,000 | 1 | 1.1 / 1.2 | 789 KB | 305 / 331 | 247 MB |
| 10,000 | 3 | 2.4 / 3.1 | 2.3 MB | 1,171 / 1,048 | 739 MB |

- **Remove** costs the same as add, within 0.2 ms with one view.
- **Children.** The same number of entities, four in five being children, costs from half as much (1,000 entities) to 40 % more (10,000), with about 10 % more memory. A group that enters raises one event per member, so it costs one rebuild per member.
- **Release build** (one run): 0.18 ms at 1,000 and 0.62 ms at 10,000 for one add; 57 ms and 210 ms for 160 + 160.
- **Garbage collection.** At 10,000 entities, 160 + 160 triggers 7 or 8 full collections.

Full replacement, Debug, one run:

| Entities | Views | Removed one by one, then added | Emptied at once, then added | View moved to a loaded world |
|---:|---:|---:|---:|---:|
| 1,000 | 0 | 3 ms | 2 ms | - |
| 1,000 | 1 | 163 ms | 99 ms | 0.16 ms |
| 5,000 | 1 | 2.3 s | 1.2 s | 0.94 ms |
| 10,000 | 0 | 45 ms | 18 ms | - |
| 10,000 | 1 | 9.6 s, 7.4 GB allocated | 5.0 s | 1.4 ms |

Opening a world takes the last column, not the others (section 4).

### Where the time goes

Microseconds, one viewport, no children, Debug, both runs. The parts were timed separately, so they do not add up exactly.

| Entities | Walking the world | Adapters, set and pool | Selection and gizmo | Whole refresh |
|---:|---:|---:|---:|---:|
| 1,000 | 27 / 42 | 109 / 151 | 2 / 2 | 138 / 182 |
| 10,000 | 207 / 311 | 531 / 721 | 1 / 1 | 713 / 1,016 |

About three quarters go to `SetSelectionPool`, one quarter to the walk. The rest does not depend on the size of the world.

### When it is felt

- One add: never above 16.6 ms up to 10,000 entities.
- Entities added in the same frame before the pool alone fills it (16.6 ms divided by the cost of one add): about 75 to 120 with 1,000 entities, about 15 with 10,000.
- The 160 + 160 gesture passes one frame between 100 and 1,000 entities, and becomes a visible pause of 0.3 s at 10,000.

## 4. When it happens [read]

| Action | Rebuilds of the pool |
|---|---|
| Opening a world | A few, not one per entity: the view is attached once the world is loaded. |
| Start of Play | Same: `ShowPlayWorld` receives a loaded world. |
| **During Play** | **One per entity that enters or leaves, for nothing.** The gizmo is off and no click selects. Reproduced: a spawn with `_isPlayModeActive` set rebuilds the pool. Elements of visual effects are entities too (`AddRuntimeEntityImmediate`), so an effect costs one rebuild per element. |
| Stop | A few: the edited world was kept aside, not reloaded. |
| Adding, duplicating or dropping N entities; undo and redo | One per entity, plus four or five for the selection and the history (counted in the code). |
| Deleting N entities | One per entity and per child, plus the same constant. |
| Copy and paste | Does not exist for entities (D9 of [the editing review](retrodoc-review-world-editing.md)). |
| Changing the selection | Two each time: `RefreshWorldSelectionViews` calls `SetSelectedEntity` then `SetSelectedComponent`. Useless, since the world did not change. |
| Hiding or showing an entity from the Inspector | One. |

**Several viewports.** Only one panel shows the edited world today (`GameEditor._worldViewportPanel`). The others show a preview world of their own, with few entities. The "3 views" rows are therefore a projection. A preview panel without its own world falls back on the current one (`SynchronizeRenderViewWorld`); whether that lasts in practice is a **[hypothesis]**.

## 5. What the pool is for [read]

All readers of the pool:

| Reader | Use |
|---|---|
| `Gizmo.PickObject` | The click. The only real use. |
| `TransformGizmoComponent.Update` | Checks for null, then fills it by another rule (all components, not only roots). Not reached from a viewport, which always sets the pool first. |
| `SetSelectionPool` | Drops the adapters of objects that left the list. |

The gizmo drag, the outline of the selection, the icons and the handles do not read it.

**It can be removed.** Click at the centre of the view, Debug, microseconds, both runs:

| Entities | Click on the pool | Walk of the world, no pool |
|---:|---:|---:|
| 1,000 | 419 / 484 | 420 / 526 |
| 10,000 | 3,041 / 3,146 | 3,186 / 3,824 |
| 10,000, four in five are children | 3,618 / 5,463 | 4,015 / 5,412 |

The walk goes from 8 % cheaper to 22 % dearer, about the gap between two runs. Nearly all of it is the box of each object, computed in both cases. In Release both stay under 1.4 ms at 10,000. The test entities have a plain transform root: a large animated or multi-part model has a dearer box, in both cases.

**The repository already does this.** `StaticModelPartPicker` walks the world at each pointer move while a material is dragged, without a list, with the hidden entities rule, against the triangles of static models. `EditorDrawnBounds` gives the box of the rest ([ADR-0539](../decisions/0539-a-material-dropped-in-a-viewport-goes-to-the-aimed-part.md)).

### Does `FlatWorldSpatialIndex` fit?

| Case | In the index? |
|---|---|
| Root entity with a mesh, a sprite or a tile map | Yes |
| Child entity | No. Its box is merged into the box of its root, if it draws something. |
| Child light, camera or empty entity | **No, and not counted in the box of the root** ([ADR-0575](../decisions/0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md)): a query would miss it. |
| Root light, camera or empty entity with a root component | Yes, by its small box |
| Hidden entity | Yes, to be filtered |
| Entity with bounds that are not finite | No, in a separate list ([ADR-0573](../decisions/0573-an-entity-without-finite-bounds-is-kept-out-of-the-index-and-drawn-in-every-view.md)) |
| Sub-components | Merged into the box of the entity |

It also has no ray query (volume and box only), and an entity that moved is placed again at the next world update. It could be a first filter for objects that draw. It cannot be the only source.

## 6. Correctness

Camera at z = 50 looking at the origin, click at the centre, real panel, controller and gizmo code.

### Proven

| N° | Severity | Defect | Proof |
|---|---|---|---|
| V1 | major | Any entity that enters or leaves the world loses the multiple selection: `a,b` becomes `a`. `RefreshWorldSelection` puts back one object. | reproduced |
| V2 | major | Same cause: a sub-component in the gizmo is replaced by the root component, so the next drag moves the whole entity. | reproduced |
| V3 | minor | Same cause: a gizmo drag in progress is cancelled (`CancelManipulation`). | read |
| V4 | minor | The pool is rebuilt during Play, where it is not used. | reproduced |
| V5 | major | Only the box of the **root** component counts. A click on a part placed away from the root box selects nothing, unless the root type merges its children (plain transform, static model). A physics root with a mesh below is clicked by its collision shape. | reproduced with a light as root; physics case read |
| V6 | minor | The box is aligned on the world axes and no geometry is tested: a click beside a thin rotated bar selects it. | reproduced |
| V7 | major | A box that holds the camera is at distance 0 and always wins: a room or a large volume hides everything inside it from the click. | reproduced |
| V8 | minor | Repeated clicks on stacked objects always give the nearest one. The one behind is reached by Ctrl+click only, which adds it. | reproduced |
| V9 | minor | Ctrl+click on a selected object does not remove it: it adds the object behind. | reproduced |
| V10 | minor | Alt+click (2D views) removes several objects under the pointer **and adds one**: with `a,b` selected and `c` behind, the result is `c`. With nothing selected it selects. Already known as D11 of [the editing review](retrodoc-review-world-editing.md). | reproduced |
| V11 | minor | A root component replaced without an editor command leaves the old one in the pool; a click selects a component without owner. | reproduced |
| V12 | minor | `IsVisible` changed by code, with hidden entities off, leaves the entity clickable until the next rebuild. | reproduced |

V11 and V12 are the two ways the pool gets stale. The editor commands refresh the views after them, so the author should rarely meet them.

### Checked, no defect

- The nearest box wins, whatever the order of the world, when the camera is outside.
- A child added or removed later is followed: the world raises its events for children too.
- An entity cannot be listed by two worlds: the world refuses it.
- An entity without a root component cannot be clicked. This is documented.

### Hypotheses

- V1 and V2 can appear in daily work when an entity enters by something other than a selection gesture, for instance a remote command from an agent. Not observed in the editor.
- A multiple selection that holds sub-components may lose their adapter at a rebuild; a later removal would then find nothing.

## 7. Neighbouring panels

The only subscribers to the world events are `WorldViewportPanel` and `EntitiesPanel`. `EntityAssetHierarchyPanel` listens to the events of its entity tree instead.

| Panel | When it rebuilds | Cost, Debug [measured] |
|---|---|---|
| World hierarchy (`EntitiesPanel`) | Once per frame since `662723174`, but the **whole tree** | One entity enters: 19 ms at 100 entities, 94 to 126 ms at 500, 207 to 493 ms at 1,000 (11, 52 and 103 MB) |
| Entity asset hierarchy (`EntityAssetHierarchyPanel`) | At **each** child added, removed or renamed | One child added: 15 to 17 ms at 100 children, 87 to 98 ms at 400. Ten children at 400: 1.1 to 1.2 s |

- **The world hierarchy follows the world of the game during Play [read]**: `EntitiesPanel.Update` runs every frame and shows `GameManager.CurrentWorld`. A script that creates one entity per frame would then pay the cost above at each frame. Not observed in the editor.
- Renaming in the Inspector writes one entry per typed character (D10 of the editing review), so each key rebuilds a tree.
- The figures are the building of the tree only, without layout or drawing.

For comparison, the pool costs 0.14 to 0.22 ms for one event at 1,000 entities.

## 8. Modern engines

| Engine | Click | Lists of the editor |
|---|---|---|
| Unity | Renders identifiers in a picking texture on request ([`RegisterRenderPickingCallback`](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/HandleUtility.RegisterRenderPickingCallback.html), shader pass `ScenePickingPass`). Repeated clicks go through the stacked objects ([`SceneViewPicking.cs`](https://github.com/Unity-Technologies/UnityCsReference/blob/0b5e4793185fd48e2c5971e0975df8005981fd96/Editor/Mono/SceneView/SceneViewPicking.cs)). | [`hierarchyChanged`](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/EditorApplication-hierarchyChanged.html) is raised at the next editor update, not at once. [`changesPublished`](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ObjectChangeEvents-changesPublished.html) is raised once per frame. The hierarchy window only marks itself ([`SceneHierarchy.cs`](https://github.com/Unity-Technologies/UnityCsReference/blob/0b5e4793185fd48e2c5971e0975df8005981fd96/Editor/Mono/SceneHierarchy.cs)). |
| Unreal | "Hit proxies" drawn on request and cached: [`GetHitProxyMap`](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/FViewport/GetHitProxyMap) draws only when they are not cached. | Selection changes are grouped, listeners are told at the end ([`EndBatchSelectOperation`](https://dev.epicgames.com/documentation/unreal-engine/API/Editor/UnrealEd/USelection/EndBatchSelectOperation)). |
| Godot 4.5 | On the processor: ray query in a tree of boxes, then icons, lines or triangles ([`_select_ray`](https://github.com/godotengine/godot/blob/4.5-stable/editor/scene/3d/node_3d_editor_plugin.cpp#L826), [`intersect_ray`](https://github.com/godotengine/godot/blob/4.5-stable/editor/scene/3d/node_3d_editor_gizmos.cpp#L653)). The tree is updated object by object. | Scene tree: one deferred check for any number of changes, and nothing if a hash of the tree did not change ([`scene_tree_editor.cpp`](https://github.com/godotengine/godot/blob/4.5-stable/editor/scene/scene_tree_editor.cpp#L1215)). |
| O3DE | On the processor: loop over the **visible** entities, box first, then each component answers precisely ([`EditorHelpers.cpp`](https://github.com/o3de/o3de/blob/45f87d417b32832ccf0ba6a4475c65190fcb51c9/Code/Framework/AzToolsFramework/AzToolsFramework/ViewportSelection/EditorHelpers.cpp#L186), [`EditorSelectionUtil.cpp`](https://github.com/o3de/o3de/blob/45f87d417b32832ccf0ba6a4475c65190fcb51c9/Code/Framework/AzToolsFramework/AzToolsFramework/ViewportSelection/EditorSelectionUtil.cpp)). | Visible list: only what appeared or disappeared is changed ([`EditorVisibleEntityDataCache.cpp`](https://github.com/o3de/o3de/blob/45f87d417b32832ccf0ba6a4475c65190fcb51c9/Code/Framework/AzToolsFramework/AzToolsFramework/ViewportSelection/EditorVisibleEntityDataCache.cpp#L209)). Outliner: changes queued by entity, handled together ([`EntityOutlinerListModel.cpp`](https://github.com/o3de/o3de/blob/45f87d417b32832ccf0ba6a4475c65190fcb51c9/Code/Framework/AzToolsFramework/AzToolsFramework/UI/Outliner/EntityOutlinerListModel.cpp#L1061)). |
| Stride | Renders identifiers around the pointer (one pixel kept) and reads them back a frame or two later ([`PickingSceneRenderer.cs`](https://github.com/stride3d/stride/blob/7a3082660cb172ad6630d49b62051480b9434edc/sources/editor/Stride.Assets.Editor/SceneEditor/PickingSceneRenderer.cs)). Ctrl+click adds or removes. | One entry added or removed per event ([`EditorGameEntitySelectionService.cs`](https://github.com/stride3d/stride/blob/7a3082660cb172ad6630d49b62051480b9434edc/sources/editor/Stride.Assets.Editor/EditorGame/EditorGameEntitySelectionService.cs)). |
| Bevy | On the processor, no list kept: every box tested by the ray, then the triangles, nearest first ([`ray_cast/mod.rs`](https://github.com/bevyengine/bevy/blob/dcba42879860faf8513a4b53c1cc2b8b04567c04/crates/bevy_picking/src/mesh_picking/ray_cast/mod.rs)). | Not looked at. |

What they share: **none of those read rebuilds a full list at each entity event.** They work at the click, or change one entry, or group the events of a frame. **None stops at the box** for meshes.

Not verified: the source of Unreal needs an account, so only its reference pages were read, and its outliner was not checked. The native part of Unity is closed. When exactly Unity redraws its picking texture is not documented on the pages read.

## 9. Options

| | Option | Cost of an event | Work | Risk |
|---|---|---|---|---|
| A | Do nothing | unchanged | none | V1 and V2 stay |
| B | Mark the pool, rebuild it at the click | none | small | Low. Keeps a list that can be stale (V11, V12) unless every click rebuilds it, which is option C with more code |
| **C** | **Remove the pool, walk the world at the click; an event only drops what left from the selection** | **none** | **small to medium: four classes and their tests** | **Low. `SetSelectionPool` and `GetSelectionPool` are public in `GizmoTools`** |
| D | C, then a precise click: triangles for static models, boxes for the rest, icons first | none | medium | Medium: the click changes for the author; lights, volumes and empty entities must stay clickable |
| E | Feed the click from the spatial index | none | medium | High: misses child lights, cameras and empty entities |
| F | Draw identifiers, as Unity, Unreal and Stride | none | large | High: a pass for each kind of renderer, and a read-back from the graphics card. ADR-0539 already rejected it for the material drop |

Gain of C **[measured]**: the row "0 views" of section 3. With 1,000 entities, 160 + 160 goes from 41-62 ms to 0.3-0.5 ms. With 10,000, from 305-331 ms to 0.6-0.9 ms. The click keeps the same order of cost (section 5).

### Advice

1. **Option C.** It fixes V1 to V4, V11 and V12 at the root, and removes code.
2. **Then D, as a separate change**, reusing `StaticModelPartPicker` and `EditorDrawnBounds`. It fixes V5 to V7. V8 to V10 are rules of use for the author to choose.
3. **The hierarchy panels, separately.** The entity asset hierarchy can take the same once-per-frame fix as the world hierarchy. The world hierarchy needs to change only the rows concerned, or to build only the rows shown.

### What not to do

- Do not make the pool faster (reused lists, fewer allocations): the click does not need it.
- Do not add child entities or a ray query to the spatial index for the click: the renderer pays for that index at every frame.
- Do not silence the world events during a gesture: the other listeners need them.
- Do not mix option C with a change of the click rules: one is invisible, the other is not.

## 10. Questions for the author

1. Is option C approved, with `SetSelectionPool` and `GetSelectionPool` removed from the public surface of `GizmoTools`?
2. Should the click become precise (option D)? Should a box that holds the camera be ignored, as the material drop already does?
3. Ctrl+click on a selected object: remove it, as Stride does?
4. Alt+click in 2D views: remove only the nearest selected object and never add?
5. Repeated clicks at the same place: go to the object behind, as Unity does?
6. World hierarchy: is it the next subject, before the precise click? Should it stop following the game during Play, or follow it more slowly?

## 11. The measure, and its limits

- Program: `E:/temp-ai/CasaEngineMonogame/viewport-selection-20261231/bench`, outside the repository, results beside it. The build outputs were deleted.
- It runs the real `WorldViewportPanel`, `EditorViewportGizmoController`, `TransformGizmoComponent` and `Gizmo`. Only their constructors, which need a graphics device, are skipped. World edits go through `EditorWorldEditingService`.
- Ryzen 9 9900X, .NET 9. Medians of 21 runs for one add or remove, of 3 for 160 + 160, of 101 for the parts.
- **Other sessions were working on the machine.** Load read between 8 and 69 %. The Debug costs, parts and panels were run twice by hand; their gap reaches 60 % on some rows, and more than double for the world hierarchy at 1,000 entities. Read them as orders of magnitude. The replacement table and the Release figures are from one run.
- Not measured: the editor itself on screen, a real project, the history, the Inspector, layout and drawing.
