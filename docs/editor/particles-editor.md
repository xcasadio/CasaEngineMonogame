# Particles editor

> **Status:** Implemented
> **Verified against:** `4696b8f74`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.particle` asset: a live preview of the effect with playback buttons, and a "Particle Inspector" to edit its emitters, bursts, curves and gradients, with undo, redo and save. The guide also covers asset creation, putting an effect on an entity, and the `particle.*` remote commands.
> **Code:** `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorParticleOverlayCollector.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorParticleWireOverlayRenderer.cs`, `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs`, `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs`, `CasaEngine.EditorServices/Particles/EditorParticleSystemComponentService.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenParticleAsset`, `CreateParticleAssetInFolder`, `SaveDirtyParticleInspectors`, `TrySaveParticleDocument`), `CasaEngine.Editor/GameEditor.Remote.cs` (`CreateParticleAsset`), `CasaEngine.Editor/Controls/EntitiesPanel.cs` and `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (`DropParticleAssetOnEntity`)

**Limitation first.** An emitter whose simulation space is `Local` is drawn around the origin of the world, not around its entity, and this tool has no row to change the simulation space. **Add Emitter** makes a `Local` emitter. See [Limitations](#limitations) (D1) and [the review](../audits/retrodoc-review-particles.md).

## Objective

Make a particle effect without leaving the editor. An effect is a list of emitters. Each emitter says when particles are born (a rate, bursts), where (a shape), with which starting values, how they change over their life (curves and gradients) and how they are drawn (texture, blend mode, flipbook). The tool plays the effect in a preview, lets you change these values and keeps the changes in the editor history until you save. What the fields mean at runtime, and the `.particle` format, are in the [engine guide](../engine/particles.md).

## Prerequisites

- A project is open in the editor.
- A `.particle` file of the project, or a project folder to create one in. The file must hold an `emitters` array; otherwise the editor does not open it (`ParticleAssetInspectorPanel.TryLoadAsset`).
- To show the effect in a world, an entity of the current world and a world that is open.
- Saving needs a loaded project and no running Play session (`GameEditor.SaveCurrentProject`).

## Access

- **Open an existing asset.** In the Content Browser, open a `.particle` file. `GameEditor.TryOpenEditorAsset` routes the `.particle` extension to `TryOpenParticleAsset`. The remote command `asset.open` and the start-up option `--open-asset` reach the same method (see [editor-remote-control.md](editor-remote-control.md)).
- **Create an asset from the Content Browser.** Right-click a folder. The folder menu has six **Create ...** entries (see [content-browser.md](content-browser.md)); four of them create a particle asset: **Create Particle Effect**, **Create Particle Preset - Fire Loop**, **Create Particle Preset - Smoke Puff** and **Create Particle Preset - Spark Burst** (`GameEditor.GetOrCreateContentBrowserContent`). The first makes `NewParticleEffect.particle`; the others make `FireLoop.particle`, `SmokePuff.particle` and `SparkBurst.particle`. When the name is taken, `_2`, `_3` and so on are added. The file is written, the asset is added to the catalog, the Content Browser refreshes and the new asset opens (`CreateParticleAssetInFolder`).
- **Create an asset by command line or by remote control.** `CasaEngine.Editor.exe --project <project>.json --create-particle-asset <folder>`, with the optional `--create-particle-preset <name>`, creates and opens an asset (`EditorAutomationOptions`). The remote command `particle.create` takes a name, an existing folder and an optional preset. The accepted preset names are `default`, `fire`/`fireloop`, `smoke`/`smokepuff` and `spark`/`sparkburst` (`TryParseParticlePreset`). Unlike the folder menu, the remote command uses the name it is given and refuses a name already in the catalog.
- **Reopening an open asset** activates its existing tab and keeps its unsaved changes: `TryOpenParticleAsset` loads the file into the panel only when the panel is created.

## Interface

The effect opens as a document tab in the central dock group, next to **World Viewport**. The tab is titled with the name of the asset, followed by ` *` when the document is modified (`GameEditor.GetParticleDocumentTitle`).

- Central tab: the four playback buttons **Play**, **Pause**, **Stop** and **Restart** above a 3D view of the preview world (`ParticlePreviewViewport.CreatePlaybackToolbar`). The view is the standard editor viewport.
- Right side, **Inspector** tab: the Particle Inspector (`ParticleAssetInspectorPanel.CreateContent`), top to bottom:
  - the name of the effect in bold, then `Source: <relative path>` and `Id: <guid>  Version: <n>`, then a status line (`Asset: <path>` or `Modified <path>`);
  - the buttons **Save** and **Reload**;
  - the preview status: a metrics text (`Alive`, `Dead`, `Emit/Kill`, `Max`, `State`, `Speed`), a status message (for example `Preview ready. Emitters: 1.`), the **Loop** check box and the **Sim Speed** slider;
  - a search box and the inspector tree with the categories **Asset** and **Emitters (n)**.
- Left side: the **Hierarchy** and **Toolbox** tabs show only a text.

The preview view is the editor camera. A click in the view selects the effect, and the shapes of its emitters are then drawn highlighted; the effect cannot be moved (`EnablePreviewSelection`, `EnablePreviewGizmo = false`). The view is framed on the effect when the tab opens and when the asset is loaded again; `F` frames the selection again (`WorldViewportPanel`, ADR-0089). The preview entity sits at the origin of the preview world, so a `Local` emitter looks correct there; the problem of the Limitations section shows only in a world.

![The Sparks effect open in the editor: tab "Sparks *", playback buttons, preview view with the shape wires of the emitter and large quads of the fallback texture, and the Particle Inspector with its metrics, Loop, Sim Speed, Asset and Emitters categories](../images/editor/particles-editor-document.png)

## Panels

| Panel | What it shows for a particle effect | Code |
|---|---|---|
| Document tab (effect name) | The playback buttons and the preview view. When the preview cannot be built it reads "Particle preview unavailable.". | `ParticleAssetInspectorPanel.CreateDocumentContent` |
| Inspector | The Particle Inspector described above. Without an asset it reads "Particle Inspector", "No particle asset loaded." and "Open a .particle asset from the Content Browser.". | `ParticleAssetInspectorPanel.CreateContent`, `RefreshInspector` |
| Hierarchy | "Particle assets do not expose a hierarchy tree. Use Inspector to edit the active particle system." | `GameEditor.GetOrCreateParticleHierarchyContent` |
| Toolbox | "Particle assets do not use toolbox controls. Use the preview mouse wheel to zoom and Inspector to manage playback." | `GameEditor.GetOrCreateParticleToolboxContent` |

In a world, a selected entity (or a selected particle component) with an effect shows two overlays in the **World Viewport**: the wire of the shape of each enabled emitter (a circle, a box, three circles for a sphere, a cone, or a small cross for a point) and the bounding box of the effect (`EditorParticleOverlayCollector`, `EditorParticleWireOverlayRenderer`). An entity that is not selected, or hidden, shows none.

## Actions

| Action | Where | Effect |
|---|---|---|
| **Play**, **Pause**, **Stop**, **Restart** | Toolbar above the preview | Plays, pauses, stops and clears, or restarts the preview. They are not history entries. |
| **Loop** check box | Inspector, preview status | Sets the looping of the preview component, then restarts the preview. At load it is ticked when at least one emitter loops. |
| **Sim Speed** slider | Inspector, preview status | Speed of the preview, 0 to 3. |
| **Save** | Inspector, under the status | Writes the asset when it is modified (see "Saving"). |
| **Reload** | Inspector, under the status | Reads the file again into the panel. Refused while the panel holds unsaved changes: the status then ends as "Unable to reload particle asset.". |
| **Add Emitter** | **Emitters** category | Appends an emitter named `Emitter <n>` with the default values of a new emitter. |
| **Remove** | Top of each emitter group | Removes that emitter. |
| **Add Burst** | **Bursts (n)** group of an emitter | Appends a burst with the default values of `ParticleBurst`. |
| **Remove** | End of each burst group | Removes that burst. |
| **Add Key** | Toolbar of a curve | Appends a key at time 1 whose value is the value of the last key (1 when there is none). |
| **Constant**, **Fade In**, **Fade Out**, **Bell**, **Pulse**, **Ease Out**, **Pop**, **Reset** | Toolbar of a curve | Replaces the curve by a preset. **Reset** gives the same constant 1 as **Constant**. |
| **White**, **Fire**, **Smoke**, **Magic**, **Spark**, **Ember**, **Reset** | Toolbar of a gradient | Replaces the gradient by a preset. **Reset** gives the same as **White**. |
| **Add Color** | "Color Keys" row of a gradient | Appends a colour key at time 1 with the colour of the last key (white when there is none). |
| **Add Alpha** | "Alpha Keys" row of a gradient | Appends an alpha key at time 1 with the alpha of the last key (1 when there is none). |
| **Remove** | End of each key row | Removes that key. |
| Edit a field | Inspector | Changes the value; see "Editable properties". |
| Search | Inspector search box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md); its filtering was not driven here. |

### Putting an effect on an entity

Activate the **World Viewport** tab first: while a particle tab is active, the **Hierarchy** panel shows only a text and lists no entity (`GameEditor.GetOrCreateParticleHierarchyContent`). Then drag a `.particle` file from the Content Browser and drop it on:

- the name of an entity in the **Hierarchy** panel (`EntitiesPanel.DropParticleAssetOnEntity`), or
- the **World Viewport** while an entity is selected (`WorldViewportPanel.DropAssets`). With no entity selected, the drop creates a new entity named after the file, with a particle system component as its root, at the camera pivot (the target of the viewport camera, plus 2.5 units per dropped item along the camera's right axis: `WorldViewportPanel.GetDropSpawnPosition`), not at the point where the mouse was released.

If the entity has no particle system component, one named `Particle System` is added: it becomes the root component when the entity has none, otherwise a child of the root component. Its defaults are play on start, looping, simulate in editor (`EditorParticleSystemComponentService.CreateParticleComponent`). The history entry is **Add Particle System Component**. If the entity already has one, it takes the new asset and the entry is **Update Particle System Component**. Both are entries of the world history, undone with the world `Edit > Undo`. The remote command `particle.drop` does the same for an entity id.

## Editable properties

Numbers typed or stepped are brought back into their range. The column "History label" is what follows `Set ` in the Edit menu (see "Undo and redo"). A reset button, shown when a value differs from the default of a new emitter, writes that default back (the **Reset** button of the Inspector control, see [editor-inspector.md](editor-inspector.md)); the default is the value of `ParticleEmitterDefinition` and `ParticleBurst` as constructed, which is also what **Add Emitter** and **Add Burst** create.

**Asset category**

| Row label | History label | Type and range |
|---|---|---|
| Name | Name | text; an empty text becomes "Particle Effect" |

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
| Blend | Blend | list: `Alpha`, `Additive`, `Multiply` |
| Flipbook Columns, Flipbook Rows | same | integer, 1 to 64 |
| Flipbook Frames | Flipbook Frames | integer, 1 to 4096 |
| Random Frame | Random Frame | check box |
| Flipbook FPS | Flipbook FPS | float, 0 to 240 |
| Bursts (n) group, per burst (group `Burst <n>`): Time | Burst <n> Time | float, 0 up to the duration of the emitter; step 0.05 |
| Bursts, per burst: Min, Max | Burst <n> Min, Burst <n> Max | integer, 0 to 100000 |
| Flipbook Curve, Size Curve, Alpha Curve, Velocity Curve | same | curve editor: keys with **T** (0 to 1) and **V** (-100000 to 100000) |
| Start Gradient, Color Lifetime | same | gradient editor: colour keys (**T** 0 to 1, a colour) and alpha keys (**T** 0 to 1, **A** 0 to 1) |

A burst fires at its **Time** in seconds from the start of the emitter's cycle, as the runtime reads it; the class comment of `ParticleBurst` says "normalized" (see "Limitations", D11).

**Not editable in this tool.** The simulation space, the gravity and its scale, the drag, the start delay, the shape radius, angle, size and shell option, the initial rotation and angular velocity, the render mode, sort mode, depth options, render queue, layer and the "always visible" flag have no row. They are kept as they are when the asset is saved, and a preset sets some of them. The remote command refuses these keys too: `particle.set_property` accepts only the keys `particle.get` lists. For the simulation space this is D16 (see [the review](../audits/retrodoc-review-particles.md)).

## Workflow

1. In the Content Browser, right-click a folder and choose **Create Particle Preset - Fire Loop**. The asset is created and opens.
2. Watch the preview. The **Fire Loop** preset draws no visible particle (D17, see [Limitations](#limitations)): the metrics show particles alive, but no quad is drawn. Setting **Blend** to `Alpha` (step 6) should make it visible, as for the smoke of the demo; the preview was not looked at in that state. **Stop** clears it, **Restart** plays it again. Untick **Loop** or lower **Sim Speed** to read an effect.
3. Change **Rate**, **Lifetime Min**, **Lifetime Max** and **Size Max** in the emitter group. The preview restarts after each change.
4. Open **Size Curve**, click **Fade Out**, then **Add Key**, then edit the **T** and **V** of the new key.
5. Open **Color Lifetime** and click **Smoke**, then **Add Color** and **Add Alpha** to add keys.
6. Pick a **Texture** and a **Blend** mode.
7. `Edit > Undo` or `Ctrl+Z` to step back, `Edit > Redo` or `Ctrl+Y` to step forward.
8. Save with `File > Save`, `Ctrl+S` or the **Save** button.
9. Drag the `.particle` from the Content Browser onto an entity.

Replay. Steps 1, 2 and 4 to 9 were not driven: no click on a button was made, because the automation has no click command. What was replayed, through remote commands on a temporary copy of `Projects/SpriteCutsceneSample`: `particle.create` with the preset `fire`; `asset.open`; `particle.get`; `particle.set_property` on `rate`; `history.undo` and `history.redo` in the context of the asset; `particle.drop` on an entity and its undo. The Save, the file menu and the Content Browser menu were not driven (`manual check missing`).

## Shortcuts

The tool has no shortcut of its own. It uses the editor-wide ones, handled in `GameEditor.Update`:

| Shortcut | Action |
|---|---|
| `Ctrl+Z` | Undo |
| `Ctrl+Shift+Z`, `Ctrl+Y` | Redo |
| `Ctrl+S` | Same as `File > Save` |

In the preview view, the navigation keys of the editor viewport apply, among them `F` to frame the selection; see [viewport-camera-controls.md](viewport-camera-controls.md). The editor-wide shortcuts are ignored while the editor shell captures the keyboard (for example while a text field is being typed in).

## Saving

- **Save** writes the effect to the file it was opened from, through `EditorAssetWriterService.SaveAsset` (`ParticleAssetInspectorPanel.TrySaveLoadedAsset`). A panel that is not modified writes nothing and shows `Already saved <path>`. A save shows `Saved <path>`; a failed write shows `Failed to save <path>: <message>`, logs the exception and leaves the panel modified.
- `File > Save` and `Ctrl+S` run `GameEditor.SaveCurrentProject`, which saves every modified document, among them every modified particle panel (`SaveDirtyParticleInspectors`, then `TrySaveParticleDocument`), then the project and the asset catalog. `TrySaveParticleDocument` logs `Particle asset saved: <path>`. There is no per-asset save command in the menu.
- Closing a modified particle tab asks "Save changes to '<name>' before closing?" (title `Close Particle`). The modified panels are also listed in the question asked when the editor quits or another project is opened. See [editor-message-boxes.md](editor-message-boxes.md).
- The remote command `particle.save` saves one open panel by asset id.
- A save is a hot reload: `GameEditor.HandleSavedParticleAsset` re-reads the open panels of the file saved by another source, and the editor runtime (`ReloadParticleAsset`) refreshes the particle system components of the current world that use the asset (after `particle.save` the editor log showed a `[ParticleHotReload]` line with the counts of refreshed components, here 0 because the world held no component of that asset).

`particle.create` and the folder menu write the new file at once; the asset is not "modified" afterwards.

## Undo and redo

Each change made through the Inspector is one entry of the editor history, in the history context of the particle tab (`EditorHistoryContextKind.Particle`; see [editor-history.md](editor-history.md)). The entry keeps two JSON snapshots of the whole asset, before and after; undo and redo load the snapshot as a new asset object, restart the preview and rebuild the Inspector rows. Loading the asset into the preview (`ParticlePreviewViewport.LoadAsset`, also run by **Reload**) sets **Loop** back to whether at least one emitter loops and **Sim Speed** back to 1.

- Undoable: every field edit, **Add Emitter**, **Remove** of an emitter, **Add Burst**, **Remove** of a burst, and every change of a curve or a gradient (a preset button, **Add Key**, **Add Color**, **Add Alpha**, an edit of a key, **Remove** of a key).
- The label of an entry is formed by `BuildParticleCommandDescription`: a label that starts with `Add ` or `Remove ` is kept (`Add Emitter`, `Remove Burst`), any other gets `Set ` in front (`Set Rate`, `Set Size Curve`). Remote check: after `particle.set_property` on `rate`, `history.undo` with the asset id as context answered `Set Rate` and the rate went back to its previous value; `history.redo` answered `Set Rate`.
- A save does not drop the entries: after `particle.save`, `history.undo` still answered `Set Rate` and the panel became modified again.
- A change that leaves the serialized asset identical records no entry.
- When the panel has no history context, the change is applied without an entry (`ApplyChange`).
- The playback buttons, **Loop** and **Sim Speed** are not part of the history.
- A drop on an entity is an entry of the world history, not of the particle history: `history.undo` with no context answered `Add Particle System Component` and removed the component.

## Limitations

- **D1 (blocking).** An emitter whose simulation space is `Local`, the default of a new emitter, is drawn around the origin of the world, not around its entity. Only the `World` branch of the initial position uses the entity matrix (`FixedParticleEmitterRuntimeModules.Initialize`), the renderer draws with an identity world matrix (`ParticleRendererComponent`) and `ParticleRenderPacketExtractor` copies the position unchanged. The bounds and the viewport overlay of the editor are drawn around the entity, so they disagree with the particles. This tool has no row for the simulation space, and `particle.set_property` refuses it (D16: `ParticleAssetInspectorPanel.BuildEmitterGroup` has no such row, `AddEmitter` creates a default emitter, and the key list of `EditorRemoteParticleCommands` has no space key; see [the review](../audits/retrodoc-review-particles.md)). **Add Emitter** creates a `Local` emitter; the four presets and the demo set `World`. To change an asset's space today, edit the `simulation_space` key of the `.particle` file by hand. The preview does not show the problem: its entity is at the origin. See [the review](../audits/retrodoc-review-particles.md).
- **D4.** A `.particle` that cannot be read does not open and nothing is logged: `ParticleAssetInspectorPanel.TryLoadAsset` catches every exception and returns `false`, and a file with no `emitters` array returns `false` silently. The remote commands answer "could not be opened: see logs.read", but the log has nothing from this path. **Reload** shows only "Unable to reload particle asset.". See [the review](../audits/retrodoc-review-particles.md).
- **D5.** The thumbnail of a `.particle` in the Content Browser is made from the file after `ParticleEffectAsset.Validate`; an invalid file, or an exception while reading or writing, gives no thumbnail and no message (`ParticleSceneThumbnailRenderer`). See [the review](../audits/retrodoc-review-particles.md).
- **D6.** `particle.set_property` can answer success when the change itself threw: `ApplyChange` catches the exception, logs it and shows "Failed to update <label>: ...", then the command answers `{ asset_id, property }`. The bounds checked before the change make this rare. See [the review](../audits/retrodoc-review-particles.md).
- **D2.** Opening an asset checks nothing: a missing field takes a silent default, an emitter that is not an object is skipped, and `Validate` is not called. An asset with no emitter or with `max_particles` 0 opens; a zero `max_particles` throws when the effect enters a world. See [the review](../audits/retrodoc-review-particles.md).
- **D7.** The **Looping** row of an emitter has no effect in a world: `ParticleSystemComponent.RebuildRuntime` writes the component's `Looping` into every emitter. In the preview, the **Loop** check box plays that role. See [the review](../audits/retrodoc-review-particles.md).
- **D8.** The **Enabled** row has no effect on the simulation or the drawing: a disabled emitter still emits and is drawn; only its wire in the viewport overlay disappears. The same review item lists three fields without effect (`RenderMode`, `AlwaysVisible`, the sort mode `Layer`); none has a row in this tool. See [the review](../audits/retrodoc-review-particles.md).
- **D13.** Only the colour of **Start Gradient** at time 0 is used when a particle is born; the other keys have no effect. The gradient presets are offered all the same. See [the review](../audits/retrodoc-review-particles.md).
- **D17 (blocking).** The gradients behind the presets **Fire**, **Smoke** and **Magic** (`ColorGradient.Fire`, `Smoke`, `MagicBlue`) all start with an alpha key of 0 at time 0. Used as **Start Gradient**, the only time read is 0 (D13), so every particle is born with alpha 0 and keeps it (`FixedParticleEmitterRuntimeModules.Initialize` and `Update`); the vertex colour reaches the shader with that alpha (`ParticleRenderPacketExtractor`, `TexturedPrimitive.fx`). The same happens with the remote key `startcolorpreset` and with the effect presets that use them: **Fire Loop** (`Fire` gradient, `Additive`), **Smoke Puff** (`Smoke`, `Alpha`) and the default effect (`MagicBlue`, `Alpha`) (`GameEditor.cs` preset builders). Observed: with `Additive` nothing visible is drawn (the capture of the Fire Loop preset shows `Alive: 17` and no quad); with `Alpha` the particle is drawn but occults nothing behind it. The blend formulas of MonoGame were not checked in the repository. See [the review](../audits/retrodoc-review-particles.md).
- **D11.** The comment of `ParticleBurst` says its time is "normalized"; the runtime reads it in seconds, and the **Time** row is clamped to the emitter's duration in seconds. See [the review](../audits/retrodoc-review-particles.md).
- **D12.** The Inspector shows `Version: <n>`. A file of version 1, or with no version, is read as the current version without any transformation and without a message. See [the review](../audits/retrodoc-review-particles.md).
- **D9.** The preview rebuilds its metrics text (a formatted string and a local layout) on almost every frame while an effect plays, which `AGENTS.md` §9.3 forbids in an update path. The cost was not measured. See [the review](../audits/retrodoc-review-particles.md).
- An emitter with no texture is drawn with the fallback texture of the renderer, a magenta and white pattern (seen in the capture of the Sparks effect, whose emitter has no texture).
- `particle.create` catches only `IOException` and `UnauthorizedAccessException` (`GameEditor.Remote.cs`).
- Not driven, so `manual check missing`: every click on a button or a field, the Content Browser folder menu, the drag and drop on an entity or on the viewport, **Save** and `Ctrl+S`, the search box, the title with ` *` after a hand edit (the modified title was seen after a remote edit), and the close, quit and project-change questions. The curve and gradient editors were read in the code only, and no capture shows them.

## Screenshots

- `particles-editor-document.png` (shown above): the `Sparks` effect of the copy of `SpriteCutsceneSample`, taken after a remote edit of **Rate** to 30 (tab `Sparks *`, status `Modified Particles\Sparks.particle`). The preview shows large magenta and white quads (the fallback texture, drawn big by the sizes 4 to 7 of this effect), thin wires of the emitter shape and a bounding box. The metrics read `Alive: 60  Dead: 4  Emit/Kill: 1/0`, `Max: 64`, `State: Playing  Speed: 1x`. The Inspector shows **Save**, **Reload**, **Loop**, **Sim Speed**, **Search**, **Asset** with **Name**, **Emitters (1)** with **Add Emitter** and the start of the group `1. Sparks` (**Remove**, **Emitter Name**, **Enabled**). The rest of the group is below the visible part. The state of the **Loop** and **Enabled** boxes is not readable on the capture.
- No screenshot shows a curve, a gradient, a burst group or an effect on an entity in a world: the Inspector cannot be scrolled by automation. Manual screenshots to take: the Inspector scrolled to a **Size Curve** group and a **Color Lifetime** group, a **Bursts** group with a burst, and a world viewport with a selected entity that carries an effect (shape wire and bounding box).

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
