# Particles editor

> **Status:** Implemented
> **Verified against:** `bbb01da66`; format version 7 and the HDR colour keys against `ee5e82177`; the presets and the start gradients against `6f76fd28f`; the loading of an invalid effect against `76fc251fb` + this change; the warnings of an effect that does not open against `a20a6f7f0` + this change; the loop of a particle component against `3ecfed651` + this change (tests); the disabled emitter against `c2f9c54ca` + this change (tests); Always Visible against `31d5ba755` + this change (tests); the module stack and its screenshots against `94a190943` + this change; the effect parameters (ADR-0657) against `b261046c0` + this change (tests, demo, editor)
> **Verification:** code, tests, editor (the module stack), manual check missing
> **Summary:** The document of a `.particle` asset: a live preview of the effect, played from the bar of the particle timeline, and a "Particle Inspector" to edit its emitters, bursts, curves and gradients, with undo, redo and save. The guide also covers asset creation, putting an effect on an entity, and the `particle.*` remote commands.
> **Code:** `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.Modules.cs`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.Overview.cs`, `CasaEngine.Editor/Controls/SystemOverviewCanvas.cs`, `CasaEngine.EditorServices/Particles/EmitterModuleStackEditing.cs`, `CasaEngine.Editor/ParticleEmitterPresets.cs`, `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorParticleOverlayCollector.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorParticleWireOverlayRenderer.cs`, `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs`, `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs`, `CasaEngine.EditorServices/Particles/EditorParticleSystemComponentService.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenParticleAsset`, `CreateParticleAssetInFolder`, `SaveDirtyParticleInspectors`, `TrySaveParticleDocument`), `CasaEngine.Editor/GameEditor.Remote.cs` (`CreateParticleAsset`), `CasaEngine.Editor/Controls/EntitiesPanel.cs` and `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (`DropParticleAssetOnEntity`)

## Objective

Make a particle effect without leaving the editor. An effect is a list of emitters. Each emitter is a stack of modules, which say when particles are born (a rate, bursts), where (a shape), with which starting values, how they change over their life (forces, curves, gradients) and how they are drawn (texture, blend mode, flipbook, ribbon). The tool plays the effect in a preview, lets you change these values and keeps the changes in the editor history until you save. What the modules mean at runtime, and the `.particle` format, are in the [engine guide](../engine/particles.md).

## Prerequisites

- A project is open in the editor. Everything below was read in the code; the observations made by driving the editor date from before the merge of `main` and are marked so.
- A `.particle` file of the project, or a project folder to create one in. The file must hold an `emitters` array; otherwise the editor does not open it (`ParticleAssetInspectorPanel.TryLoadAsset`).
- To show the effect in a world, an entity of the current world and a world that is open.
- Saving needs a loaded project and no running Play session (`GameEditor.SaveCurrentProject`).

## Access

- **Open an existing asset.** In the Content Browser, open a `.particle` file. `GameEditor.TryOpenEditorAsset` routes the `.particle` extension to `TryOpenParticleAsset`. The remote command `asset.open` and the start-up option `--open-asset` reach the same method (see [editor-remote-control.md](editor-remote-control.md)).
- **Create an asset from the Content Browser.** Right-click a folder. The folder menu has **Create ...** entries (see [content-browser.md](content-browser.md)); four of them create a particle asset: **Create Particle Effect**, **Create Particle Preset - Fire Loop**, **Create Particle Preset - Smoke Puff** and **Create Particle Preset - Spark Burst** (`GameEditor.GetOrCreateContentBrowserContent`). The first makes `NewParticleEffect.particle`; the others make `FireLoop.particle`, `SmokePuff.particle` and `SparkBurst.particle`. When the name is taken, `_2`, `_3` and so on are added. The file is written, the asset is added to the catalog, the Content Browser refreshes and the new asset opens (`CreateParticleAssetInFolder`).
- **Create an asset by command line or by remote control.** `CasaEngine.Editor.exe --project <project>.json --create-particle-asset <folder>`, with the optional `--create-particle-preset <name>`, creates and opens an asset (`EditorAutomationOptions`). The remote command `particle.create` takes a name, an existing folder and an optional preset. The accepted preset names are `default`, `fire`/`fireloop`, `smoke`/`smokepuff` and `spark`/`sparkburst` (`TryParseParticlePreset`). Unlike the folder menu, the remote command uses the name it is given and refuses a name already in the catalog.
- **Reopening an open asset** activates its existing tab and keeps its unsaved changes: `TryOpenParticleAsset` loads the file into the panel only when the panel is created.

## Interface

The effect opens as a document tab in the central dock group, next to **World Viewport**. The tab is titled with the name of the asset, followed by ` *` when the document is modified (`GameEditor.GetParticleDocumentTitle`).

The **System Overview** shows each emitter as its stack, in the sections **Emission**, **Birth**, **Update** (with the groups Forces, Move, After the move and Look) and **Drawing**. A module has a check box that switches it off and on, its name (numbered when repeated: `Size over Life 2`) and a few words about its settings. Particle, Move and Draw are part of every emitter: a dot instead of a check box, "always there". **+ Add Module**, at the right of a section, opens the modules of that section; one that cannot be added is dimmed with the reason ("already in the emitter", "needs World space"). Click an emitter header or a module row to show it in the Inspector.

- Central tab: the button **Frame effect**, a preview status line (empty while the preview plays or pauses), and a 3D view of the preview world (`ParticlePreviewViewport.CreateViewportToolbar`). The view is the standard editor viewport. Next to it the tab has the **System Overview** of the emitters (`ParticleAssetInspectorPanel.CreateWorkspaceContent`).
- Right side, **Inspector** tab: the Particle Inspector (`ParticleAssetInspectorPanel.CreateContent`), top to bottom:
  - the name of the effect in bold, then `Source: <relative path>` and `Id: <guid>  Version: <n>`, then a status line (`Modified` while the asset has unsaved changes, or the result of the last action);
  - the buttons **Save** and **Reload**;
  - the preview details: a metrics text (`Alive`, `Dead`, `Emit/Kill`, `Max`) and the **Background** list;
  - a search box and the inspector tree. It shows what is selected: with nothing (or the effect itself) selected, the categories **Asset**, **Emitters (n)** (with **Add Emitter**) and **Problems**; with an emitter selected, that emitter; with a module, that module. The problems of the preview are listed in **Problems** only.
- Left side: the **Hierarchy** tab lists the emitters of the effect; the **Toolbox** tab shows only a text.
- A **Particle Timeline** tool panel goes with the tab and comes to the front when the asset is opened; its [playback bar](timeline-playback.md) drives the preview. System Overview, the timeline, the seeking transport and **Frame effect** are described in [particle-system-features.md](../engine/particle-system-features.md#editor).

The preview view is the editor camera. The lights of the preview have no icon and no helper. A click in the view selects the effect, and the shapes of its emitters are then drawn highlighted; the effect cannot be moved (`EnablePreviewSelection`, `EnablePreviewGizmo = false`). When the asset is loaded, the preview plays for at most two seconds and pauses on the first visible particles; when there are none it stops and says so (`ParticlePreviewViewport.OpenOnRepresentativeFrame`). The view is framed on the effect when the tab opens and when the asset is loaded again; `F` frames the selection again (`WorldViewportPanel`, ADR-0089). The preview entity sits at the origin of the preview world.

![The Sparks effect open in the editor: tab "Sparks", System Overview, Frame effect above the preview view, the Particle Inspector with its metrics, Background, Asset and Emitters categories, and the Particle Timeline with its playback bar](../images/editor/particles-editor-document.png)

## Panels

| Panel | What it shows for a particle effect | Code |
|---|---|---|
| Document tab (effect name) | **Frame effect**, the preview view and the System Overview. When the preview cannot be built it reads "Particle preview unavailable.". | `ParticleAssetInspectorPanel.CreateWorkspaceContent`, `CreateDocumentContent` |
| Inspector | The Particle Inspector described above. Without an asset it reads "Particle Inspector", "No particle asset loaded." and "Open a .particle asset from the Content Browser.". | `ParticleAssetInspectorPanel.CreateContent`, `RefreshInspector` |
| Hierarchy | The emitters of the effect, or "No emitters in this particle system.". | `GameEditor.GetOrCreateParticleHierarchyContent` |
| Toolbox | "Particle assets do not use toolbox controls. Use the preview mouse wheel to zoom and the particle timeline to play." | `GameEditor.GetOrCreateParticleToolboxContent` |

In a world, a selected entity (or a selected particle component) with an effect shows two overlays in the **World Viewport**: the wire of the shape of each enabled emitter (a circle, a box, three circles for a sphere, a cone, or a small cross for a point) and the bounding box of the effect (`EditorParticleOverlayCollector`, `EditorParticleWireOverlayRenderer`). An entity that is not selected, or hidden, shows none.

## Actions

The buttons and the fields of a curve or of a gradient go to the next line when the Inspector is too narrow for one.

| Action | Where | Effect |
|---|---|---|
| **Frame effect** | Toolbar above the preview | Frames the view on the effect. |
| [Playback bar](timeline-playback.md): start, previous step, play or pause, next step, end | Particle Timeline | Plays the preview. One image is one simulation step (1/60 s); going back replays the effect from step 0. Start shows step 0. A looping preview has no end. None of this is a history entry. |
| **Loop** (bar) | Particle Timeline | Overrides the looping of the emitters in the preview, then replays it up to the same step. Until it is clicked, each emitter follows its own **Looping**; at load it is on when at least one emitter loops. |
| **Speed** (bar) | Particle Timeline | x0.25, x0.5, x1 or x2. The size of the simulation steps does not change. |
| **Background** list | Inspector, preview status | `Dark` (default), `Medium` or `Light` background of the preview. A `Subtractive` or `Multiply` emitter shows only on a light one. A state of the view: the asset stays unmodified. |
| **Save** | Inspector, under the status | Writes the asset when it is modified (see "Saving"). |
| **Reload** | Inspector, under the status | Reads the file again into the panel. Refused while the panel holds unsaved changes: the status then ends as "Unable to reload particle asset.". |
| **Add Emitter** | **Emitters** category | Appends an emitter named `Emitter <n>` with the default values of a new emitter. |
| **Move up**, **Move down** | Top of an emitter | Changes the order of the emitters. |
| **Remove** | Top of an emitter | Removes that emitter, and in the same undoable step the sub-emitter rules of the other emitters that targeted it; the status line says how many and from which emitters. |
| **+ Add Module** | Section header of System Overview | Adds the module after the last one of its group and selects it. |
| Check box of a module | System Overview, or **Enabled** in the Inspector | Switches the module off or on; it keeps its settings. |
| **Move up**, **Move down** | Top of a module | Moves the module within its group. The forces act in the order of the stack, and the other actions keep their relative order. |
| **Duplicate** | Top of a module | Adds a copy after it, for the types an emitter may hold several times. |
| **Remove** | Top of a module | Removes the module. |
| **Add Burst** | **Bursts (n)** group of a bursts module | Appends a burst with the default values of `ParticleBurst`. An emitter may hold several bursts modules; the timeline has one track for each. |
| **Remove** | End of each burst group | Removes that burst. |
| **Add Key** | Toolbar of a curve | Appends a key at time 1 whose value is the value of the last key (1 when there is none). |
| **Constant**, **Fade In**, **Fade Out**, **Bell**, **Pulse**, **Ease Out**, **Pop**, **Reset** | Toolbar of a curve | Replaces the curve by a preset. **Reset** gives the same constant 1 as **Constant**. |
| **White**, **Fire**, **Smoke**, **Magic**, **Spark**, **Ember**, **Reset** | Toolbar of a gradient | Replaces the gradient by a preset. **Reset** gives the same as **White**. **Start Gradient** has no **Fire**, **Smoke** or **Magic** button: these gradients are transparent at time 0, the only time a start gradient is read. |
| **Add Color** | "Color Keys" row of a gradient | Appends a colour key at time 1 with the colour and the intensity of the last key (white, intensity 1, when there is none). |
| **Add Alpha** | "Alpha Keys" row of a gradient | Appends an alpha key at time 1 with the alpha of the last key (1 when there is none). |
| **Remove** | End of each key row | Removes that key. Greyed on the only key of a curve, which needs one; a gradient may lose all its keys. |
| Edit a field | Inspector | Changes the value; see "Editable properties". |
| Search | Inspector search box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md); its filtering was not driven here. |

### Putting an effect on an entity

Activate the **World Viewport** tab first: while a particle tab is active, the **Hierarchy** panel lists the emitters of the effect, not the entities (`GameEditor.GetOrCreateParticleHierarchyContent`). Then drag a `.particle` file from the Content Browser and drop it on:

- the name of an entity in the **Hierarchy** panel (`EntitiesPanel.DropParticleAssetOnEntity`), or
- the **World Viewport** while an entity is selected (`WorldViewportPanel.DropAssets`). With no entity selected, the drop creates a new entity named after the file, with a particle system component as its root, at the camera pivot (the target of the viewport camera, plus 2.5 units per dropped item along the camera's right axis: `WorldViewportPanel.GetDropSpawnPosition`), not at the point where the mouse was released.

If the entity has no particle system component, one named `Particle System` is added: it becomes the root component when the entity has none, otherwise a child of the root component. Its defaults are play on start and simulate in editor, and it loops as the effect says (**Looping**: **From effect**) (`EditorParticleSystemComponentService.CreateParticleComponent`). The history entry is **Add Particle System Component**. If the entity already has one, it takes the new asset and the entry is **Update Particle System Component**. Both are entries of the world history, undone with the world `Edit > Undo`. The remote command `particle.drop` does the same for an entity id.

## Parameters

The **Parameters (n)** category of the effect (nothing selected, or the effect selected) declares the [parameters](../engine/particles.md#parameters) of the effect.

![The Inspector of an effect with two parameters: Add Parameter, then the name, type, default and limits of "density"](../images/editor/particles-parameters-effect.png)

- **Add Parameter** adds a number named `param<n>`. Each parameter has **Name**, **Type** (`Number`, `Vector`, `Color`), **Default**, for a number **Has Minimum**, **Has Maximum** and their values, **Preview Value**, the settings that read it, and **Remove**.
- **Preview Value** is what the preview plays with instead of the default. It is not saved and not an entry of the history; it follows the undo of a rename or of a type change.
- The colour picker validates a choice only with **Enter** today: it has no OK button, a click outside closes it and drops the choice, and **Escape** cancels. This holds for every field that opens this picker.
- Renaming updates every link of the effect in one undoable step. It does not follow into entities, visual effects, cutscenes or code. Removing a parameter that is read is refused, with the list of settings; so is a change of type that a link could not read.
- On a module, a setting that can be linked has **Multiply by parameter** and, when the parameter may replace it, **Binding Mode** (`Multiply` or `Replace`). Removing a module that has a link says in the status line which link goes with it; switching a module off keeps the link.

### The values of an entity

The details of an entity with a particle system component have a **Parameters** section: one row per parameter of the effect, with the value the entity plays.

![The Particle System component of an entity, with its Parameters section: density 2.5 and an orange tint, each with its reset button](../images/editor/particles-parameters-entity.png)

- A value that differs from the default is saved with the entity and has a reset button. **Writing the default value removes the value of the entity**: it then follows the default of the effect, later changes of it included.
- A value the effect does not use (a name it no longer declares, or another type) is listed under "Kept with the entity and not used by the effect", with a **Remove** button for each.
- These are entries of the world history.

A `particles` element of a visual effect gives its own values: in the [effect inspector](../engine/visual-effects.md#particle-parameters), under the resources of the element, **Particle parameters** offers for each parameter **Default**, **Constant** or **EffectParameter**.

## Editable properties

Numbers typed or stepped are brought back into their range. The column "History label" is what follows `Set ` in the Edit menu (see "Undo and redo"). A reset button, shown when a value differs from the default of a new emitter, writes that default back (the **Reset** button of the Inspector control, see [editor-inspector.md](editor-inspector.md)); the default is the value of `ParticleEmitterDefinition` and `ParticleBurst` as constructed, which is also what **Add Emitter** and **Add Burst** create.

**Asset category**

| Row label | History label | Type and range |
|---|---|---|
| Name | Name | text; an empty text becomes "Particle Effect" |
| Seed | Seed | integer, 0 or more |

**Emitter** (an emitter selected).

| Row label | History label | Type and range |
|---|---|---|
| Emitter Name | Emitter Name | text |
| Enabled | Enabled | check box |
| Duration | Duration | float, 0.01 to 3600 |
| Start Delay | Start Delay | float, 0 or more (seconds) |
| Looping | Looping | check box |
| Max Particles | Max Particles | integer, 1 to 100000 |
| Simulation Space | Simulation Space | `Local` or `World` |

Its **Sub Emitters** group lists the event rules (see [particle-system-features.md](../engine/particle-system-features.md#editor)).

**Module** (a module selected). Under the name of the module: **Move up**, **Move down**, **Duplicate** and **Remove** on two lines, and **Enabled** (the three fixed modules show "Part of every emitter." instead), then one row per setting of the module type, with the label and unit of the type. A range has a `Min` and a `Max` row; a vector has one field per axis; a curve or a gradient has its editor as a group across the row. Rows that the current mode does not read are hidden (the stretch rows outside `StretchedBillboard`, the mesh rows outside `Mesh`, the ribbon's width axis outside the `Axis` alignment). The modules and their settings are described in the [engine guide](../engine/particle-system-features.md).

![The module stack of Sparks in System Overview, with "Vortex 2" switched off and selected, and the Inspector on that module](../images/editor/particles-editor-stack.png)

- **Color**, on the Particle module, replaces the start gradient by a constant gradient of that colour and shows the colour of the gradient at time 0.
- A burst has **Time** (0 up to the duration of the emitter, step 0.05), **Min** and **Max** (0 to 100000). It fires at its **Time** in seconds from the start of the emitter's cycle.
- A gradient has colour keys (**T** 0 to 1, an HDR colour with an intensity, see [particle-system-features.md](../engine/particle-system-features.md#hdr-colour)) and alpha keys (**T** and **A** 0 to 1); a curve has keys with **T** (0 to 1) and **V**.

Removing or switching off a module that something else depends on is not blocked; the status line says what stops working. Today that is the **Ground Collision** of an emitter with a **Contact** sub-emitter rule.

While a play session runs, the editor history is suspended: a change to the effect is refused, the status line says so, and the effect keeps its values.

### Forces

Each [force](../engine/particle-system-features.md#forces) is a module of its own (Attraction, Vortex, Directional, Orbit, Radial, besides Gravity and Drag). While a force or one of its rows is selected, the preview draws its centre, its axis with an arrow at the tip and, for a vortex or an orbit, a circle with arrows in the direction of the turn. A [Directional](../engine/particle-system-features.md#directional-force) force has **Space** and **Direction** instead of a centre, and its mark is one arrow from the emitter, the way it pushes. The marks keep their size on the screen and never appear in a thumbnail.

### Ribbon

The **Ribbon** module gives each particle a [ribbon](../engine/particle-system-features.md#ribbons). **Smoothing** draws a curve through the points and shows **Max Segment Length** and **Max Subdivisions**. **Total Points** is the number of ribbons times **Max Points**, and times **Max Subdivisions** with smoothing, in error above 65,536: lower one of them or **Max Particles**. A new ribbon on an emitter with many particles starts with fewer points, to stay under that limit. When a ribbon loses points before their lifetime, the preview figures say "Trails are shortened by their Max Points".

**Remote control.** `particle.set_property` names the same values by an address (`emitterN.modules[M].<key>`), and `particle.add_module`, `particle.remove_module` and `particle.move_module` change the stack; see [editor-remote-control.md](editor-remote-control.md).

## Workflow

1. In the Content Browser, right-click a folder and choose **Create Particle Preset - Fire Loop**. The asset is created and opens.
2. Watch the preview: it pauses on the first visible particles; press Space or click **Play** in the timeline to run the effect. The presets have no texture, so their particles are drawn with the magenta and white fallback texture until one is set. **Start** goes back to step 0. Turn **Loop** off or lower the speed to read an effect.
3. Select the **Rate** module and change **Rate**; select **Particle** and change **Lifetime Min**, **Lifetime Max** and **Size Max**. After each change the preview is rebuilt and brought back to the same time.
4. Select **Size over Life**, click **Fade Out**, then **Add Key**, then edit the **T** and **V** of the new key.
5. Select **Color over Life** and click **Smoke**, then **Add Color** and **Add Alpha** to add keys.
6. Select **Draw** and pick a **Texture** and a **Blend** mode.
7. `Edit > Undo` or `Ctrl+Z` to step back, `Edit > Redo` or `Ctrl+Y` to step forward.
8. Save with `File > Save`, `Ctrl+S` or the **Save** button.
9. Drag the `.particle` from the Content Browser onto an entity.

Replay, made before the merge of `main` and not repeated. Steps 1, 2 and 4 to 9 were not driven: no click on a button was made, because the automation has no click command. What was replayed, through remote commands (with the short keys of that time) on a temporary copy of `Projects/SpriteCutsceneSample`: `particle.create` with the preset `fire`; `asset.open`; `particle.get`; `particle.set_property` on `rate`; `history.undo` and `history.redo` in the context of the asset; `particle.drop` on an entity and its undo. The Save, the file menu and the Content Browser menu were not driven (`manual check missing`).

## Shortcuts

The tool has no shortcut of its own. It uses the editor-wide ones, handled in `GameEditor.Update`:

| Shortcut | Action |
|---|---|
| `Ctrl+Z` | Undo |
| `Ctrl+Shift+Z`, `Ctrl+Y` | Redo |
| `Ctrl+S` | Same as `File > Save` |

In the preview view, the navigation keys of the editor viewport apply, among them `F` to frame the selection; see [viewport-camera-controls.md](viewport-camera-controls.md). The editor-wide shortcuts are ignored while the editor shell captures the keyboard (for example while a text field is being typed in).

## Saving

- **Save** writes the effect to the file it was opened from, through `EditorAssetWriterService.SaveAsset` (`ParticleAssetInspectorPanel.TrySaveLoadedAsset`). A panel that is not modified writes nothing and shows `Already saved <path>`. Before writing, the effect is read back by the asset loader, and a draft it would refuse is not saved. A save shows `Saved <path>`; a failed write shows `Failed to save <path>: <message>`, logs the exception and leaves the panel modified.
- `File > Save` and `Ctrl+S` run `GameEditor.SaveCurrentProject`, which saves every modified document, among them every modified particle panel (`SaveDirtyParticleInspectors`, then `TrySaveParticleDocument`), then the project and the asset catalog. `TrySaveParticleDocument` logs `Particle asset saved: <path>`. There is no per-asset save command in the menu.
- Closing a modified particle tab asks "Save changes to '<name>' before closing?" (title `Close Particle`). The modified panels are also listed in the question asked when the editor quits or another project is opened. See [editor-message-boxes.md](editor-message-boxes.md).
- The remote command `particle.save` saves one open panel by asset id.
- A save is a hot reload: `GameEditor.HandleSavedParticleAsset` re-reads the open panels of the file saved by another source, and the editor runtime (`ReloadParticleAsset`) refreshes the particle system components of the current world that use the asset (before the merge of `main`, after `particle.save` the editor log showed a `[ParticleHotReload]` line with the counts of refreshed components, here 0 because the world held no component of that asset).

`particle.create` and the folder menu write the new file at once; the asset is not "modified" afterwards.

## Undo and redo

Each change made through the Inspector is one entry of the editor history, in the history context of the particle tab (`EditorHistoryContextKind.Particle`; see [editor-history.md](editor-history.md)). The entry keeps two snapshots of the whole asset, before and after; undo and redo load the snapshot as a new asset object, rebuild the preview at the same time and rebuild the Inspector rows. **Loop**, when it was clicked, and the speed are kept. Loading the asset into the panel (also **Reload**) sets them back to the looping of the emitters and 1, and clears the history of the tab.

- Undoable: every field edit, **Add Emitter**, **Remove** and **Move** of an emitter, **Add Module**, **Duplicate**, **Move**, **Remove** and switching a module off or on, **Add Burst**, **Remove** of a burst, and every change of a curve or a gradient (a preset button, **Add Key**, **Add Color**, **Add Alpha**, an edit of a key, **Remove** of a key).
- The label of an entry is formed by `BuildParticleCommandDescription`: a label that starts with `Add `, `Remove `, `Move ` or `Resize ` is kept (`Add Emitter`, `Remove Burst`), any other gets `Set ` in front (`Set Rate`, `Set Size Curve`). Remote check, before the merge of `main`: after `particle.set_property` on `rate`, `history.undo` with the asset id as context answered `Set Rate` and the rate went back to its previous value; `history.redo` answered `Set Rate`.
- A save does not drop the entries: before the merge of `main`, after `particle.save`, `history.undo` still answered `Set Rate` and the panel became modified again.
- A change that leaves the serialized asset identical records no entry.
- When the panel has no history context, the change is applied without an entry (`ApplyChange`).
- Playback, loop, speed and **Background** are not part of the history.
- A drop on an entity is an entry of the world history, not of the particle history: before the merge of `main`, `history.undo` with no context answered `Add Particle System Component` and removed the component.

## Limitations

- **D4.** A `.particle` that cannot be read does not open; the log has a warning with the file and the cause (broken JSON, no `emitters` list, a version newer than supported), which `logs.read` returns to a remote command.
- **D5.** The thumbnail of a `.particle` in the Content Browser is made from the file after `ParticleEffectAsset.Validate`; an invalid file, or an exception while reading it, gives no thumbnail and one warning with the file and the cause (`ParticleSceneThumbnailRenderer`; the cache remembers the failure). A failure while the picture is written stays silent. See [the review](../audits/retrodoc-review-particles.md).
- **D2.** Loading an asset for a world calls `Validate` and logs the problems; most missing fields take a silent default; an emitter that is not an object is refused with its rank and the file does not open. The preview does validate and then reads "Particle preview blocked." with the problems, for example for `max_particles` 0, except for an asset with no emitter.
- The **Looping** row of an emitter is followed in a world, unless the particle system component says otherwise: its **Looping** row in the entity details offers **From effect** (the default), **Loop** and **Once** (ADR-0584). A change there applies the next time the runtime of the component is built.
- **Enabled** off: the emitter gives birth to no particle, even when another emitter calls it, and its wire in the viewport overlay is not drawn. Particles already alive live on (ADR-0584).
- **D8.** The sort mode `Layer` has no effect. `AlwaysVisible` works in a world when the file sets it (ADR-0584). See [the review](../audits/retrodoc-review-particles.md).
- **D13.** Only the colour of **Start Gradient** at time 0 is used when a particle is born; the other keys have no effect. See [the review](../audits/retrodoc-review-particles.md).
- **D17.** `ColorGradient.Fire`, `Smoke` and `MagicBlue` (the buttons **Fire**, **Smoke** and **Magic**) start with an alpha key of 0 at time 0, so a particle born with one of them as start gradient keeps alpha 0. The inspector offers them on **Color Lifetime** only, and `particle.set_property` (so `--set-particle-property` too) refuses `fire`, `smoke`, `magic` and `magicblue` for `startgradient`, `startcolorgradient` and `startcolorpreset`. The default effect, **Fire Loop** and **Smoke Puff** put these gradients in **Color Lifetime** with a white start colour (`ParticleEmitterPresets`). A `.particle` made before this correction is not repaired: set **Start Gradient** to **White**, give **Color Lifetime** the preset gradient, and set the **Alpha Curve** to **Reset** (the gradient carries the alpha fade; with `Alpha` blending that alpha does not dim the colour, which is not premultiplied). See [the review](../audits/retrodoc-review-particles.md).
- **D12.** The Inspector shows the version a save writes (11, or 12 with a parameter or a link), not the one the file declares. A file of an older version is converted without a message and stays unchanged until it is saved; one with no version is read as version 2. See [the review](../audits/retrodoc-review-particles.md).
- **D9.** The preview rebuilds its metrics text (a formatted string and a local layout) on almost every frame while an effect plays, which `AGENTS.md` §9.3 forbids in an update path. The cost was not measured. See [the review](../audits/retrodoc-review-particles.md).
- An emitter with no texture is drawn with the fallback texture of the renderer, a magenta and white pattern (seen, before the merge of `main`, in the capture of the Sparks effect, whose emitter has no texture).
- `particle.create` catches only `IOException` and `UnauthorizedAccessException` (`GameEditor.Remote.cs`).
- The toolbar of a curve or a gradient and the **T**/**V** rows are wider than the Inspector at its default width and are cut at the right; widen the panel.
- Nothing was built or driven after the merge of `main`. Not driven before it either, so `manual check missing`: every click on a button or a field, the Content Browser folder menu, the drag and drop on an entity or on the viewport, **Save** and `Ctrl+S`, the search box, the title with ` *` after a hand edit (the modified title was seen after a remote edit), and the close, quit and project-change questions. The curve and gradient editors were read in the code only, and no capture shows them.

## Screenshots

- `particles-editor-document.png` (shown above): the `Sparks` effect of a copy of `SpriteCutsceneSample` as it opens, paused on the first visible particle, drawn with the fallback texture. Loop is on in the playback bar; a looping preview shows no duration.
- `particles-editor-stack.png`: the module stack of `Sparks` in a copy, with a vortex used twice and the second one switched off and selected.
- No screenshot shows a curve, a gradient, a burst group or an effect on an entity in a world. Manual screenshots to take: the Inspector on a **Size over Life** module and on a **Color over Life** module, on a **Bursts** module with a burst, and a world viewport with a selected entity that carries an effect (shape wire and bounding box).

## Links

- Engine guide: [particles.md](../engine/particles.md)
- Architecture: [particles.md](../architecture/particles.md)
- Tutorial: [particles.md](../tutorials/particles.md)
- Editor history: [editor-history.md](editor-history.md)
- Save questions on close, quit and project change: [editor-message-boxes.md](editor-message-boxes.md)
- Inspector control (search, reset button, folding): [editor-inspector.md](editor-inspector.md)
- Remote control and start-up options: [editor-remote-control.md](editor-remote-control.md)
- Viewport camera controls: [viewport-camera-controls.md](viewport-camera-controls.md)
- Other asset documents of the editor: [asset-documents.md](asset-documents.md)
- Review of the particle system: [retrodoc-review-particles.md](../audits/retrodoc-review-particles.md)
- ADR: [ADR-0093](../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md), [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md), [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md)
