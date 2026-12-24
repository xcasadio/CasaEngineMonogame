# Particles editor

> **Status:** Implemented
> **Verified against:** `bbb01da66`; format version 7 and the HDR colour keys against `ee5e82177`
> **Verification:** code, manual check missing
> **Summary:** The document of a `.particle` asset: a live preview of the effect with playback buttons, and a "Particle Inspector" to edit its emitters, bursts, curves and gradients, with undo, redo and save. The guide also covers asset creation, putting an effect on an entity, and the `particle.*` remote commands.
> **Code:** `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorParticleOverlayCollector.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorParticleWireOverlayRenderer.cs`, `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs`, `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs`, `CasaEngine.EditorServices/Particles/EditorParticleSystemComponentService.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenParticleAsset`, `CreateParticleAssetInFolder`, `SaveDirtyParticleInspectors`, `TrySaveParticleDocument`), `CasaEngine.Editor/GameEditor.Remote.cs` (`CreateParticleAsset`), `CasaEngine.Editor/Controls/EntitiesPanel.cs` and `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (`DropParticleAssetOnEntity`)

**Limitation first.** The default effect and the **Fire Loop** and **Smoke Puff** presets give every particle an alpha of 0: the preview opens with no visible particle. See [Limitations](#limitations) (D17) and [the review](../audits/retrodoc-review-particles.md).

## Objective

Make a particle effect without leaving the editor. An effect is a list of emitters. Each emitter says when particles are born (a rate, bursts), where (a shape), with which starting values, how they change over their life (curves and gradients) and how they are drawn (texture, blend mode, flipbook). The tool plays the effect in a preview, lets you change these values and keeps the changes in the editor history until you save. What the fields mean at runtime, and the `.particle` format, are in the [engine guide](../engine/particles.md).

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

- Central tab: the playback buttons **Play**, **Pause**, **Stop**, **Restart** and **Frame effect**, a preview status line, and a 3D view of the preview world (`ParticlePreviewViewport.CreatePlaybackToolbar`). The view is the standard editor viewport. Next to it the tab has the **System Overview** of the emitters (`ParticleAssetInspectorPanel.CreateWorkspaceContent`).
- Right side, **Inspector** tab: the Particle Inspector (`ParticleAssetInspectorPanel.CreateContent`), top to bottom:
  - the name of the effect in bold, then `Source: <relative path>` and `Id: <guid>  Version: <n>`, then a status line (`Asset: <path>` or `Modified <path>`);
  - the buttons **Save** and **Reload**;
  - the preview status: a metrics text (`Alive`, `Dead`, `Emit/Kill`, `Max`, `State`, `Speed`), a status message (for example `Preview ready. Emitters: 1.`), the **Loop** check box and the **Sim Speed** slider;
  - a search box and the inspector tree with the categories **Asset**, **Emitters (n)** and **Problems**.
- Left side: the **Hierarchy** tab lists the emitters of the effect; the **Toolbox** tab shows only a text.
- A **Particle Timeline** tool panel goes with the tab. System Overview, the timeline, the seeking transport and **Frame effect** are described in [particle-system-features.md](../engine/particle-system-features.md#editor).

The preview view is the editor camera. The lights of the preview have no icon and no helper. A click in the view selects the effect, and the shapes of its emitters are then drawn highlighted; the effect cannot be moved (`EnablePreviewSelection`, `EnablePreviewGizmo = false`). When the asset is loaded, the preview plays for at most two seconds and pauses on the first visible particles; when there are none it stops and says so (`ParticlePreviewViewport.OpenOnRepresentativeFrame`). The view is framed on the effect when the tab opens and when the asset is loaded again; `F` frames the selection again (`WorldViewportPanel`, ADR-0089). The preview entity sits at the origin of the preview world.

The capture below was taken before the merge of `main`: it shows neither **Frame effect**, the System Overview, the **Seed** row nor the current Hierarchy.

![The Sparks effect open in the editor: tab "Sparks *", playback buttons, preview view with the shape wires of the emitter and large quads of the fallback texture, and the Particle Inspector with its metrics, Loop, Sim Speed, Asset and Emitters categories](../images/editor/particles-editor-document.png)

## Panels

| Panel | What it shows for a particle effect | Code |
|---|---|---|
| Document tab (effect name) | The playback buttons, the preview view and the System Overview. When the preview cannot be built it reads "Particle preview unavailable.". | `ParticleAssetInspectorPanel.CreateWorkspaceContent`, `CreateDocumentContent` |
| Inspector | The Particle Inspector described above. Without an asset it reads "Particle Inspector", "No particle asset loaded." and "Open a .particle asset from the Content Browser.". | `ParticleAssetInspectorPanel.CreateContent`, `RefreshInspector` |
| Hierarchy | The emitters of the effect, or "No emitters in this particle system.". | `GameEditor.GetOrCreateParticleHierarchyContent` |
| Toolbox | "Particle assets do not use toolbox controls. Use the preview mouse wheel to zoom and Inspector to manage playback." | `GameEditor.GetOrCreateParticleToolboxContent` |

In a world, a selected entity (or a selected particle component) with an effect shows two overlays in the **World Viewport**: the wire of the shape of each enabled emitter (a circle, a box, three circles for a sphere, a cone, or a small cross for a point) and the bounding box of the effect (`EditorParticleOverlayCollector`, `EditorParticleWireOverlayRenderer`). An entity that is not selected, or hidden, shows none.

## Actions

| Action | Where | Effect |
|---|---|---|
| **Play**, **Pause**, **Stop**, **Restart**, **Frame effect** | Toolbar above the preview | Plays, pauses, stops and clears, or restarts the preview; frames the view on the effect. They are not history entries. |
| **Loop** check box | Inspector, preview status | Overrides the looping of the emitters in the preview, then restarts it. Until it is clicked, each emitter follows its own **Looping**; at load the box is ticked when at least one emitter loops. |
| **Sim Speed** slider | Inspector, preview status | Speed of the preview, 0 to 3. |
| **Background** list | Inspector, preview status | `Dark` (default), `Medium` or `Light` background of the preview. A `Subtractive` or `Multiply` emitter shows only on a light one. A state of the view: the asset stays unmodified. |
| **Save** | Inspector, under the status | Writes the asset when it is modified (see "Saving"). |
| **Reload** | Inspector, under the status | Reads the file again into the panel. Refused while the panel holds unsaved changes: the status then ends as "Unable to reload particle asset.". |
| **Add Emitter** | **Emitters** category | Appends an emitter named `Emitter <n>` with the default values of a new emitter. |
| **Move up**, **Move down** | Top of each emitter group | Changes the order of the emitters. |
| **Remove** | Top of each emitter group | Removes that emitter. |
| **Add Burst** | **Bursts (n)** group of an emitter | Appends a burst with the default values of `ParticleBurst`. |
| **Remove** | End of each burst group | Removes that burst. |
| **Add Key** | Toolbar of a curve | Appends a key at time 1 whose value is the value of the last key (1 when there is none). |
| **Constant**, **Fade In**, **Fade Out**, **Bell**, **Pulse**, **Ease Out**, **Pop**, **Reset** | Toolbar of a curve | Replaces the curve by a preset. **Reset** gives the same constant 1 as **Constant**. |
| **White**, **Fire**, **Smoke**, **Magic**, **Spark**, **Ember**, **Reset** | Toolbar of a gradient | Replaces the gradient by a preset. **Reset** gives the same as **White**. |
| **Add Color** | "Color Keys" row of a gradient | Appends a colour key at time 1 with the colour and the intensity of the last key (white, intensity 1, when there is none). |
| **Add Alpha** | "Alpha Keys" row of a gradient | Appends an alpha key at time 1 with the alpha of the last key (1 when there is none). |
| **Remove** | End of each key row | Removes that key. |
| Edit a field | Inspector | Changes the value; see "Editable properties". |
| Search | Inspector search box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md); its filtering was not driven here. |

### Putting an effect on an entity

Activate the **World Viewport** tab first: while a particle tab is active, the **Hierarchy** panel lists the emitters of the effect, not the entities (`GameEditor.GetOrCreateParticleHierarchyContent`). Then drag a `.particle` file from the Content Browser and drop it on:

- the name of an entity in the **Hierarchy** panel (`EntitiesPanel.DropParticleAssetOnEntity`), or
- the **World Viewport** while an entity is selected (`WorldViewportPanel.DropAssets`). With no entity selected, the drop creates a new entity named after the file, with a particle system component as its root, at the camera pivot (the target of the viewport camera, plus 2.5 units per dropped item along the camera's right axis: `WorldViewportPanel.GetDropSpawnPosition`), not at the point where the mouse was released.

If the entity has no particle system component, one named `Particle System` is added: it becomes the root component when the entity has none, otherwise a child of the root component. Its defaults are play on start, looping, simulate in editor (`EditorParticleSystemComponentService.CreateParticleComponent`). The history entry is **Add Particle System Component**. If the entity already has one, it takes the new asset and the entry is **Update Particle System Component**. Both are entries of the world history, undone with the world `Edit > Undo`. The remote command `particle.drop` does the same for an entity id.

## Editable properties

Numbers typed or stepped are brought back into their range. The column "History label" is what follows `Set ` in the Edit menu (see "Undo and redo"). A reset button, shown when a value differs from the default of a new emitter, writes that default back (the **Reset** button of the Inspector control, see [editor-inspector.md](editor-inspector.md)); the default is the value of `ParticleEmitterDefinition` and `ParticleBurst` as constructed, which is also what **Add Emitter** and **Add Burst** create.

**Asset category**

| Row label | History label | Type and range |
|---|---|---|
| Name | Name | text; an empty text becomes "Particle Effect" |
| Seed | Seed | integer, 0 or more |

**Emitters category.** One group per emitter, titled `<n>. <emitter name>`.

| Row label | History label | Type and range |
|---|---|---|
| Emitter Name | Emitter Name | text |
| Enabled | Enabled | check box |
| Duration | Duration | float, 0.01 to 3600 |
| Looping | Looping | check box |
| Max Particles | Max Particles | integer, 1 to 100000 |
| Rate | Rate | float, 0 to 100000 (particles per second) |
| Shape | Shape | list: `Point`, `Circle`, `Box`, `Sphere`, `Cone` |
| Lifetime Min, Lifetime Max | Lifetime Min, Lifetime Max | float, 0.001 to 3600 (seconds) |
| Speed Min, Speed Max | Speed Min, Speed Max | float, 0 to 100000 |
| Size Min, Size Max | Size Min, Size Max | two floats (X, Y), each 0 to 100000 |
| Color | Color | one colour; it replaces the start gradient by a constant gradient of that colour. The row shows the colour of the gradient at time 0. |
| Texture | Texture | selector of the texture assets of the catalog; the reset button clears it |
| Blend | Blend | list: `Alpha`, `Additive`, `Multiply`, `Subtractive` |
| Flipbook Columns, Flipbook Rows | same | integer, 1 to 64 |
| Flipbook Frames | Flipbook Frames | integer, 1 to 4096 |
| Random Frame | Random Frame | check box |
| Flipbook FPS | Flipbook FPS | float, 0 to 240 |
| Bursts (n) group, per burst (group `Burst <n>`): Time | Burst <n> Time | float, 0 up to the duration of the emitter; step 0.05 |
| Bursts, per burst: Min, Max | Burst <n> Min, Burst <n> Max | integer, 0 to 100000 |
| Flipbook Curve, Size Curve, Alpha Curve, Velocity Curve | same | curve editor: keys with **T** (0 to 1) and **V** (-100000 to 100000) |
| Start Gradient, Color Lifetime | same | gradient editor: colour keys (**T** 0 to 1, an HDR colour with an intensity, see [particle-system-features.md](../engine/particle-system-features.md#hdr-colour)) and alpha keys (**T** 0 to 1, **A** 0 to 1) |

A burst fires at its **Time** in seconds from the start of the emitter's cycle, as the runtime reads it; the class comment of `ParticleBurst` says "normalized" (see "Limitations", D11).

The tables above do not list every row. The Inspector also has rows for the start delay, shape arc, rotation and direction, added start velocity, uniform size, discrete grids, damping, gravity and its factor, **Simulation Space**, **Forces**, collision, sub-emitters, **Render Mode**, static model and [mesh rotation](../engine/particle-system-features.md#mesh-rotation) (shown in Mesh mode), the length and end colours of a [stretched billboard](../engine/particle-system-features.md#stretched-billboards) (shown in StretchedBillboard mode), **Trail**, flipbook rows, flip probabilities, camera offset and billboard pivot; see [particle-system-features.md](../engine/particle-system-features.md#editor).

### Forces

The **Forces** group of an emitter lists its [forces](../engine/particle-system-features.md#forces). **Add Force** adds an attraction; **Type** changes what it does, and the rows below show only what the type reads, with the unit of the strength. **Move up**, **Move down** and **Remove** change the list. While a force or one of its rows is selected, the preview draws its centre, its axis with an arrow at the tip and, for a vortex or an orbit, a circle with arrows in the direction of the turn. The marks keep their size on the screen and never appear in a thumbnail.

### Trail

**Enabled** in the **Trail** group gives each particle a [ribbon](../engine/particle-system-features.md#ribbons); turning it off removes the module. The rows below set its lifetime, points, width, colour, texture, side and jitter; **Width Axis** shows with the **Axis** alignment only. **Total Points** is the number of ribbons times **Max Points**, in error above 65,536: lower **Max Points** or **Max Particles**. A new trail on an emitter with many particles starts with fewer points, to stay under that limit. When a ribbon loses points before their lifetime, the preview figures say "Trails are shortened by their Max Points".

**Not editable in this tool.** The drag, the shape radius, angle, size and shell option, the initial rotation and angular velocity, the sort mode, depth options, render queue, layer and the "always visible" flag have no row. They are kept as they are when the asset is saved, and a preset sets some of them. `particle.set_property` accepts only the keys `particle.get` lists, and that list has no key for the simulation space or for most of the newer rows (D16, see [the review](../audits/retrodoc-review-particles.md)).

## Workflow

1. In the Content Browser, right-click a folder and choose **Create Particle Preset - Fire Loop**. The asset is created and opens.
2. Watch the preview. The **Fire Loop** preset draws no visible particle (D17, see [Limitations](#limitations)): the preview stops with "No visible particles within the opening preview. Play to continue from the start." Setting **Blend** to `Alpha` (step 6) then **Play** should make it visible, as for the smoke of the demo; this was not looked at. **Stop** clears it, **Restart** plays it again. Untick **Loop** or lower **Sim Speed** to read an effect.
3. Change **Rate**, **Lifetime Min**, **Lifetime Max** and **Size Max** in the emitter group. After each change the preview is rebuilt and brought back to the same time.
4. Open **Size Curve**, click **Fade Out**, then **Add Key**, then edit the **T** and **V** of the new key.
5. Open **Color Lifetime** and click **Smoke**, then **Add Color** and **Add Alpha** to add keys.
6. Pick a **Texture** and a **Blend** mode.
7. `Edit > Undo` or `Ctrl+Z` to step back, `Edit > Redo` or `Ctrl+Y` to step forward.
8. Save with `File > Save`, `Ctrl+S` or the **Save** button.
9. Drag the `.particle` from the Content Browser onto an entity.

Replay, made before the merge of `main` and not repeated. Steps 1, 2 and 4 to 9 were not driven: no click on a button was made, because the automation has no click command. What was replayed, through remote commands on a temporary copy of `Projects/SpriteCutsceneSample`: `particle.create` with the preset `fire`; `asset.open`; `particle.get`; `particle.set_property` on `rate`; `history.undo` and `history.redo` in the context of the asset; `particle.drop` on an entity and its undo. The Save, the file menu and the Content Browser menu were not driven (`manual check missing`).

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

Each change made through the Inspector is one entry of the editor history, in the history context of the particle tab (`EditorHistoryContextKind.Particle`; see [editor-history.md](editor-history.md)). The entry keeps two snapshots of the whole asset, before and after; undo and redo load the snapshot as a new asset object, rebuild the preview at the same time and rebuild the Inspector rows. **Loop**, when it was clicked, and **Sim Speed** are kept. Loading the asset into the panel (also **Reload**) sets them back to the looping of the emitters and 1, and clears the history of the tab.

- Undoable: every field edit, **Add Emitter**, **Remove** and **Move** of an emitter, **Add Burst**, **Remove** of a burst, and every change of a curve or a gradient (a preset button, **Add Key**, **Add Color**, **Add Alpha**, an edit of a key, **Remove** of a key).
- The label of an entry is formed by `BuildParticleCommandDescription`: a label that starts with `Add `, `Remove `, `Move ` or `Resize ` is kept (`Add Emitter`, `Remove Burst`), any other gets `Set ` in front (`Set Rate`, `Set Size Curve`). Remote check, before the merge of `main`: after `particle.set_property` on `rate`, `history.undo` with the asset id as context answered `Set Rate` and the rate went back to its previous value; `history.redo` answered `Set Rate`.
- A save does not drop the entries: before the merge of `main`, after `particle.save`, `history.undo` still answered `Set Rate` and the panel became modified again.
- A change that leaves the serialized asset identical records no entry.
- When the panel has no history context, the change is applied without an entry (`ApplyChange`).
- The playback buttons, **Loop**, **Sim Speed** and **Background** are not part of the history.
- A drop on an entity is an entry of the world history, not of the particle history: before the merge of `main`, `history.undo` with no context answered `Add Particle System Component` and removed the component.

## Limitations

- **D4.** A `.particle` that cannot be read does not open and nothing is logged: `ParticleAssetInspectorPanel.TryLoadAsset` catches every exception and returns `false`, and a file with no `emitters` array returns `false` silently. The remote commands answer "could not be opened: see logs.read", but the log has nothing from this path. **Reload** shows only "Unable to reload particle asset.". See [the review](../audits/retrodoc-review-particles.md).
- **D5.** The thumbnail of a `.particle` in the Content Browser is made from the file after `ParticleEffectAsset.Validate`; an invalid file, or an exception while reading or writing, gives no thumbnail and no message (`ParticleSceneThumbnailRenderer`). See [the review](../audits/retrodoc-review-particles.md).
- **D6.** `particle.set_property` can answer success when the change itself threw: `ApplyChange` catches the exception, logs it and shows "Failed to update <label>: ...", then the command answers `{ asset_id, property }`. The bounds checked before the change make this rare. See [the review](../audits/retrodoc-review-particles.md).
- **D2.** Loading an asset does not call `Validate`: most missing fields take a silent default and an emitter that is not an object is skipped. The preview does validate and then reads "Particle preview blocked." with the problems, for example for `max_particles` 0, except for an asset with no emitter; a zero `max_particles` still throws when the effect enters a world. See [the review](../audits/retrodoc-review-particles.md).
- **D7.** The **Looping** row of an emitter has no effect in a world: `ParticleSystemComponent.RebuildRuntime` writes the component's `Looping` into every emitter. The preview follows it until the **Loop** check box is clicked. See [the review](../audits/retrodoc-review-particles.md).
- **D8.** The **Enabled** row has no effect on the simulation or the drawing: a disabled emitter still emits and is drawn; only its wire in the viewport overlay disappears. The same review item lists `AlwaysVisible` and the sort mode `Layer`, which have no effect and no row in this tool (its third field, the render mode, is now drawn and has a row). See [the review](../audits/retrodoc-review-particles.md).
- **D13.** Only the colour of **Start Gradient** at time 0 is used when a particle is born; the other keys have no effect. The gradient presets are offered all the same. See [the review](../audits/retrodoc-review-particles.md).
- **D17 (blocking).** The gradients behind the presets **Fire**, **Smoke** and **Magic** (`ColorGradient.Fire`, `Smoke`, `MagicBlue`) all start with an alpha key of 0 at time 0. Used as **Start Gradient**, the only time read is 0 (D13), so every particle is born with alpha 0 and keeps it (`FixedParticleEmitterRuntimeModules.Initialize` and `Update`); the vertex colour reaches the shader with that alpha (`ParticleRenderPacketExtractor`, `TexturedPrimitive.fx`). The same happens with the remote key `startcolorpreset` and with the effect presets that use them: **Fire Loop** (`Fire` gradient, `Additive`), **Smoke Puff** (`Smoke`, `Alpha`) and the default effect (`MagicBlue`, `Alpha`) (`GameEditor.cs` preset builders). Observed before the merge of `main`: with `Additive` nothing visible is drawn (the capture of the Fire Loop preset shows `Alive: 17` and no quad); with `Alpha` the particle is drawn but occults nothing behind it. The blend formulas of MonoGame were not checked in the repository. See [the review](../audits/retrodoc-review-particles.md).
- **D11.** The comment of `ParticleBurst` says its time is "normalized"; the runtime reads it in seconds, and the **Time** row is clamped to the emitter's duration in seconds. See [the review](../audits/retrodoc-review-particles.md).
- **D12.** The Inspector shows `Version: 7` for any loaded file, whatever version it declares. A file of version 1 is read without any transformation and without a message; one with no version is read as version 2. See [the review](../audits/retrodoc-review-particles.md).
- **D9.** The preview rebuilds its metrics text (a formatted string and a local layout) on almost every frame while an effect plays, which `AGENTS.md` §9.3 forbids in an update path. The cost was not measured. See [the review](../audits/retrodoc-review-particles.md).
- An emitter with no texture is drawn with the fallback texture of the renderer, a magenta and white pattern (seen, before the merge of `main`, in the capture of the Sparks effect, whose emitter has no texture).
- `particle.create` catches only `IOException` and `UnauthorizedAccessException` (`GameEditor.Remote.cs`).
- Nothing was built or driven after the merge of `main`. Not driven before it either, so `manual check missing`: every click on a button or a field, the Content Browser folder menu, the drag and drop on an entity or on the viewport, **Save** and `Ctrl+S`, the search box, the title with ` *` after a hand edit (the modified title was seen after a remote edit), and the close, quit and project-change questions. The curve and gradient editors were read in the code only, and no capture shows them.

## Screenshots

- `particles-editor-document.png` (shown above), taken before the merge of `main` and no longer matching the current tab: the `Sparks` effect of the copy of `SpriteCutsceneSample`, taken after a remote edit of **Rate** to 30 (tab `Sparks *`, status `Modified Particles\Sparks.particle`). The preview shows large magenta and white quads (the fallback texture, drawn big by the sizes 4 to 7 of this effect), thin wires of the emitter shape and a bounding box. The metrics read `Alive: 60  Dead: 4  Emit/Kill: 1/0`, `Max: 64`, `State: Playing  Speed: 1x`. The Inspector shows **Save**, **Reload**, **Loop**, **Sim Speed**, **Search**, **Asset** with **Name**, **Emitters (1)** with **Add Emitter** and the start of the group `1. Sparks` (**Remove**, **Emitter Name**, **Enabled**). The rest of the group is below the visible part. The state of the **Loop** and **Enabled** boxes is not readable on the capture.
- No screenshot shows the System Overview, the Particle Timeline, a curve, a gradient, a burst group or an effect on an entity in a world: the Inspector cannot be scrolled by automation. Manual screenshots to take: the Inspector scrolled to a **Size Curve** group and a **Color Lifetime** group, a **Bursts** group with a burst, and a world viewport with a selected entity that carries an effect (shape wire and bounding box).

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
