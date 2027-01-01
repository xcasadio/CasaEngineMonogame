# CasaEngine UI Screen Authoring Conventions

> **Status:** Implemented
> **Verified against:** `531d3c42`
> **Verification:** manual check missing
> **Summary:** How to author a CasaEngine UI screen: the `.uiscreen` envelope and its XAML, naming, structure, image sources, bindings, design-time data, and the editor workflow.
> **Code:** `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine/Framework/UI/XamlUIScreenBase.cs`, `CasaEngine.EditorServices/ScreenEditor/`, `CasaEngine.Editor/Controls/UIScreen*Panel.cs`

This guide defines the conventions for creating, naming, and structuring UI screens
in CasaEngine. Following them gives a correct editor import, consistent runtime behaviour, and maintainable XAML assets.

---

## 1. Asset Structure

Every UI screen is represented by two files:

| File | Purpose |
|------|---------|
| `*.uiscreen` | JSON asset descriptor (name, id, source reference), catalogue type `uiscreen` |
| `*.xaml` | MGUI XAML markup defining the visual tree |

> **Not to be confused with `*.screen`.** That extension belongs to a different, legacy format from an older
> widget toolkit: an entity envelope plus a flat list of absolutely positioned widgets. No code loads it
> (`Constants.FileNameExtensions.Screen`). The editor still routes the extension to the screen editor, which refuses a
> file that has no `source_xaml_file` (`GameEditor.TryLoadUIScreenAsset`). See ADR-0035.

The `.uiscreen` file must contain:

```json
{
  "id": "<uuid>",
  "name": "MainMenu",
  "source_xaml_file": "Screens/MainMenu.xaml"
}
```

It may also declare these optional fields (all read by `UIScreenAsset.Load`):

| Field | Purpose |
|-------|---------|
| `theme_name` | Name of an `MGTheme` applied to the window by `UIScreenLoader.Load`. An empty name keeps the theme the document itself declares; an unknown name falls back to MGUI's default theme (`MGResources.GetThemeOrDefault`). The editor preview does not read it. |
| `preview_resolution` | `{ "x": <int>, "y": <int> }`. Defaults to 1920x1080. Read and written by `UIScreenAsset`. The editor applies it as the preview resolution when a screen is opened (`UIScreenPreviewPanel.LoadAsset`, ADR-0277); the presets of the preview panel change it afterwards for that panel only and nothing writes it back. The `screen-editor` spec says the preview does not use this field (D4 in the [review](../../audits/retrodoc-review-ui-screens.md)). |
| `fill_view` | Boolean, false by default, written back only when true (ADR-0278). When true, the screen fills the view in design pixels instead of keeping the size its XAML declares; the editor preview applies it at the chosen preview resolution. |
| `resource_files` | List of extra file names. Read and written by `UIScreenAsset`; no editor or runtime code reads the list (the only other use is `EditorAssetJsonSerializer.SaveUIScreenAsset`, which writes it back). |
| `design_time_data_file` | Path (same resolution rules as `source_xaml_file`) of a JSON document naming a view-model type and giving it property values. The editor preview instantiates that type from the loaded gameplay assembly, populates it, and uses it as the preview's data context; a missing or invalid file is logged and reported in the preview, which then renders without a data context (ADR-0038). The runtime never reads this field. |

`UIScreenAsset` also carries the fields of a data-driven screen (`is_modal`, `default_focus`, `ui_commands`, `fonts`, `focus_wrap`, `cancel_command`, `move_command`, `on_open_command`, `focus_markers`, `ui_animations`, `input_commands`), read by `DataDrivenScreen`: see ADR-0078 to ADR-0082 and ADR-0345. The formats of the last two are in [data-driven-screens.md](../../engine/data-driven-screens.md#screen-animations-and-input-commands).

The `.uiscreen` format is additive: an envelope written before a field existed loads with that field at its default.
`EditorAssetJsonSerializer.SaveUIScreenAsset` always writes `theme_name`, `preview_resolution` and `resource_files`; the other fields are written only when set (non-empty, or true for `is_modal`). The screen editor keeps `ui_animations` and `input_commands` on save, with the same animations, names, completed commands and input bindings; an animation document is rewritten as it was read. A screen with neither field is saved without them.

The `source_xaml_file` path may be:
- Absolute, or
- Relative to the `.uiscreen` file (preferred), or
- Relative to the project root (`EngineEnvironment.ProjectPath`).

The runtime loader (`UIScreenLoader`) requires the path it picks to exist on disk; when none does, loading fails with a `FileNotFoundException` that names the paths it tried.

> **Decisions: see ADR-0038** (`docs/decisions/0038-game-screens-are-assets-bound-to-view-models.md`) for why
> screens are catalogued assets and how design-time data is consumed.

---

## 2. Naming Conventions

### Assets and files
- Screen asset name: `PascalCase` without spaces (e.g. `MainMenu`, `InventoryHUD`, `PauseMenu`).
- File names match the asset name plus extension (e.g. `MainMenu.uiscreen`, `MainMenu.xaml`).
- Store screens under `Content/Screens/` or a sub-folder that mirrors their category.

### XAML control names
- All named controls use a three-letter type hint in lower case, followed by a number or a role, as `UIScreenNodeNames.GetPrefix` assigns it:
  - `btn` — Buttons: `btnConfirm`, `btnCancel`
  - `lbl` — Text blocks / labels: `lblTitle`, `lblScore`
  - `img` — Images: `imgAvatar`, `imgBackground`
  - `inp` — Text boxes: `inpSearch`, `inpPlayerName`
  - `lst` — List boxes: `lstInventory`, `lstOptions`
  - `cmb` — Combo boxes: `cmbDifficulty`
  - `chk` — Check boxes: `chkFullscreen`
  - `rdo` — Radio buttons: `rdoEasy`
  - `sld` — Sliders: `sldVolume`
  - `prg` — Progress bars: `prgLoading`
  - `wnd` — Windows: `wndPause`
  - `pnl` — Panels and containers (StackPanel, DockPanel, Grid, UniformGrid, ScrollViewer, Border, Expander, OverlayPanel): `pnlHeader`, `pnlFooter`
- A type is read with or without the `MG` prefix. A type that is not in the list takes its name without `MG`, first letter in lower case (`contextMenu`).
- Every element has a `Name` that is unique in the screen (the strict runtime loader fails on a name declared twice). The editor gives one at creation (`UIScreenNodeFactory`), duplication (`DuplicateNodeCommand`) and paste (`PasteNodeCommand`): the prefix and the smallest free number (`img1`, `btn2`), and a copied name gets a number (`btnPlay` becomes `btnPlay2`).

> **Decisions: see ADR-0122** (`docs/decisions/0122-the-editor-names-the-elements-and-components-it-creates.md`).

---

## 3. XAML Structure Best Practices

### Root element
- A screen that `UIScreenLoader` loads must have a `Window` root: it parses the root as a window and only accepts a `Window` root.
- The editor preview wraps a non-`Window` root in a preview `Window` (`UIScreenPreviewBuilder.CreatePreviewMarkup`), so a non-`Window` root previews but is not a loadable runtime screen.
- The editor does not duplicate a `Window` root: the root and its copy would be wrapped in a `StackPanel` that becomes the root (`UIScreenRootWrapperTests`).

### Layout hierarchy
- Favour `MGDockPanel` for header/footer/sidebar layouts.
- Favour `MGStackPanel` for lists of vertically or horizontally arranged controls.
- Favour `MGCanvas` (absolute positioning) only when nothing else works; absolute layouts break on different screen resolutions.

### Margins and padding
- Use `Margin` for spacing between siblings: `Margin="8"`
- Use `Padding` for internal insets inside a container: `Padding="16,8,16,8"` (left, top, right, bottom).
- Avoid mixing hardcoded pixel positions with layout-driven containers in the same parent.

---

## 4. Themes and Styling

- Apply shared styles via MGUI's `Style` resources when styling the same control type in many places.
- Prefer palette-level color constants over inline `Color` literals.
- Define a project-wide colour scheme in a shared resource dictionary if multiple screens share the same look.

### The look of the element that has the focus

The keyboard and the gamepad act on the element that has the focus, so a screen must show which one it is (MGUI ADR-0062).

| The button of the screen | What the focus looks like |
|---|---|
| Sets no `Background` | A frame of 2 pixels, from the theme. Nothing to do. |
| Sets `Background`, or a style does | **Nothing.** `Background` also fills the focused state, so such a screen keeps the appearance it had. |
| Sets `FocusedBackground` | That brush, while the button has the focus. |

- In the Inspector, `Focused Background` is in the Appearance rows of a `Button`. It takes a color (`Orange`, `rgb(255,160,0)`) or a gradient (`Red|Black`).
- A frame is an element, written in the XAML. The editor keeps it as it is. A color typed in the Inspector replaces it.

```xml
<Button Background="Maroon">
  <Button.FocusedBackground>
    <BorderedFillBrush BorderThickness="2" BorderBrush="White" FillBrush="Maroon" />
  </Button.FocusedBackground>
</Button>
```

- One style gives the mark to every button of a screen, those with their own `Background` too: `<Setter Property="FocusedBackground" Value="Orange" />`.
- In the screen of the dialogue box, the button named `btnChoice` gives its look, this mark included, to every answer: see [the look of the answers](../../engine/dialogue-choices-and-bitmap-fonts.md#the-look-of-the-answers).
- Every element takes the attribute, with `SelectedBackground` and `DisabledBackground`. A disabled element shows its disabled look, and a selected or checked one its selected look, whether it has the focus or not.
- `BackgroundFocusedColor` is not the focus: it is the veil laid under the mouse.
- A focus given by the keyboard, the gamepad or code stays shown when the mouse moves. A click gives the focus without showing it, until the next key. A modifier, a function key or a shortcut such as Ctrl+S does not count.
- When a screen closes, the button that opened it gets the focus back, with its mark only if it showed it or if the keyboard or the gamepad was used to close: a player who only uses the mouse does not see it.
- The frame of the theme is 2 pixels thick and the default vertical padding of a button is 1, so it can touch the letters of a font with no space above them. A vertical padding of 3 (`Padding="4,3"`) keeps them apart.

---

## 5. Resource References

- A text element names the `face` of a `.fnt` bitmap font asset in its `FontFamily` (ADR-0079). A family nobody holds silently falls back to the default font. A data-driven screen holds its fonts through the envelope's `fonts` list.
- `CasaUIAssetProvider.LoadImage` loads a texture by name through the MonoGame `ContentManager` (`Content.Load<Texture2D>`), i.e. a Content pipeline key. An `Image`'s `SourceName` is resolved first as a catalogued sprite or 2D animation (below).

### Image sources: project sprites and 2D animations

An `Image`'s `SourceName` can also name a **sprite** or a **2D animation** (`.anim2d`) of the project, by its asset
id or its catalogue name; the engine's host (`CasaUIAssetProvider`) resolves it and holds what it loaded until the
UI root is released (ADR-0038, ADR-0037). A name it cannot resolve is logged once (`cannot resolve UI image`) and
the image shows nothing. MGUI also asks the host for some of its own optional textures: the title bar's
`DockClose`, for one, which only `MGDesktop.LoadDefaultResources` registers and the game runtime does not call.
That logs the same warning once, while MGUI draws the icon itself.

A 2D animation plays on the UI clock, in real time, not on the game's logic ticks:

| Property | Behaviour |
|---|---|
| `AnimationStartOffset` (`TimeSpan`) | The point of the timeline to restart at. Changing it restarts the animation there. |
| `IsAnimationPlaying` (`bool`, default true) | False restarts the animation at `AnimationStartOffset` and holds that frame; true resumes playing from it. |

Both are bindable, so a view model can start an animation in phase with the game (for example, a HUD restarts its
magic pips at the frame the original's counter gives). A collapsed element is not updated (MGUI ADR-0016), so its animation pauses until it shows again.

An image whose visible area is entirely clipped (a zero-size `ActualLayoutBounds`) is not updated either: `MGElement.Update` returns before `UpdateSelf` in that case, unless the element is hidden and can handle inputs while hidden (`MGUI/MGUI.Core/UI/MGElement.cs`, the "fully clipped" fast path of `Update`).

A frame's part position shifts the image in the element's own pixels, **X to the right and Y downward**
(`MGImage` translates its destination bounds by `_AnimatedDrawOffset`, taken from
`CasaUIAssetProvider.CasaUIAnimatedImage.CurrentDrawOffset`, the rounded part position). A world animation's part positions are Y **up**
(`Animation2dBoundsCalculator`: a sprite's top corner is at `+Origin.Y`): author a UI animation in screen
pixels. A clip with several parts shows its first part in draw order only (`TryGetCurrentPart`).

Not declarable in XAML: an image's filtering when it is scaled down (`MGImage.UseLinearFilteringWhenDownscaling`, gap G8
of `docs/audits/mgui-gaps-from-xaml-screens.md`, still open: the XAML `Image` element has no such attribute). A pixel-art screen sets it in `OnWindowLoaded`.

---

## 6. Bindings (Design-time vs Runtime)

### Bound screens

A game screen is bound to an observable view model (ADR-0038). The markup declares a binding on every property
that changes, `{dataBinding:MGBinding Path=...}` (nested paths such as `IconSlot3.SourceName` work); the screen
sets its view model as the window's data context once, in `OnWindowLoaded`; the game's code writes the view
model, never the elements.

```csharp
protected override void OnWindowLoaded(MGWindow window)
    => window.WindowDataContext = ViewModel;
```

```xml
<Image Name="MoneyDigit0" Stretch="None"
       SourceName="{dataBinding:MGBinding Path=MoneyDigit0.SourceName}"
       CanvasLeft="{dataBinding:MGBinding Path=MoneyDigit0.Left}"
       CanvasTop="{dataBinding:MGBinding Path=MoneyDigit0.Top}"
       Visibility="{dataBinding:MGBinding Path=MoneyDigit0.Visibility}" />
```

- **Notify only what changed.** A setter compares before raising `PropertyChanged`; pushing the same state again
  must notify nothing.
- **Match the target's type.** A binding whose source property has the same declared type as its target copies
  the value through compiled, typed accessors, without allocating (MGUI ADR-0016). A converter, a string format or
  a type conversion takes the general path. An element's canvas coordinates are bindable through its
  `CanvasLeft` and `CanvasTop` properties, as `int?` (`MGCanvas.GetLeft` returns `int?`).
- **A `RenderTransform`'s translation and scale are bindable** through the `RenderTransformTranslation` and `RenderTransformScale` attributes (gap G9, fixed by MGUI ADR-0020). An image's downscale filtering is not (gap G8): the screen applies it in code.
- **Dispose the screen.** `XamlUIScreenBase.Dispose` takes the window's bindings out of MGUI's static registry
  (`RemoveDataBindings`). A screen that is rebuilt, for example at every world change, must be disposed, or the registry keeps
  its previous window and view model reachable.
- **Tests.** MGUI's binding registry is static and single-threaded: a test class that loads bound XAML or sets a
  data context joins a serial xUnit collection (`MguiDataBindingCollection` in `CasaEngine.Tests`).

A screen that has little to update may still push values in code, as below.

### Loading a screen at runtime

Derive from `XamlUIScreenBase` (`CasaEngine/Framework/UI/`). It loads the document, then calls
`OnWindowLoaded` once so the screen can find its controls and keep them in fields. Never look a control up by
name from `Update` — that runs every frame.

```csharp
internal sealed class ScoreScreen : XamlUIScreenBase
{
    private MGTextBlock _score;

    public override UILayer Layer => UILayer.HUD;

    // Acquires "ScoreScreen" through the asset manager and holds the handle for the screen's lifetime
    // (ADR-0037, ADR-0038). assetIdOrName may be the asset's id or its catalogue name, resolved the same
    // way an MGUI Image's SourceName resolves an image (CasaUIAssetProvider).
    public ScoreScreen(AssetContentManager assetContentManager)
        : base(assetContentManager, "ScoreScreen") { }

    protected override void OnWindowLoaded(MGWindow window)
        => _score = FindControl<MGTextBlock>("lblScore");

    public override void Update(GameTime gameTime)
        => _score.Text = Game.Score.ToString();
}
```

The owner must call `Dispose()` on the screen once it is done with it (typically where it already removes the
screen from its `ScreenStack`), to give the handle back; a `CollectUnreferenced()` at the next world change
then frees the envelope if nobody re-acquired it. A screen built once from a caller-supplied `UIScreenAsset` and
its file path, or from an embedded `XamlDocumentSource`, holds nothing here and disposing it is a no-op.

A screen with no catalogued asset passes a `XamlDocumentSource` instead. `FindControl<T>` throws — naming the
control and the document — when the name is absent or belongs to another kind of control, rather than handing
back a null that is tripped over later.

The window comes back **unregistered**: `ScreenStack` adds it to the desktop on push and removes it on pop.

A project can also replace the markup of the engine's **dialogue box** with its own `.uiscreen`, named by the
project setting `DialogueScreenAsset`; the element names that markup must keep are listed in
[dialogue-choices-and-bitmap-fonts.md](../../engine/dialogue-choices-and-bitmap-fonts.md).

`UIScreenLoader` parses in `XamlLoaderMode.Strict`, which is **stricter than the editor's preview**: the preview loads through `XAMLParser.LoadRootWindow(MGDesktop, string)`, which parses in `Compatibility`, where no validation runs. A document the editor previews happily can still be refused at
runtime, for an unknown element or a name declared twice. See ADR-0035.

### Design-time data file (`design_time_data_file`)

The file is a JSON document of the shape:

```json
{
  "view_model_type": "InventoryViewModel",
  "values": {
    "WeaponName": "Poignard",
    "Slot0": { "SourceName": "hud-heart" }
  }
}
```

- `view_model_type` names the view model's type by its **full name** (namespace included, exact case), as for every
  script object (ADR-0075); a simple name no longer resolves. It must be a public top-level type with a public
  parameterless constructor, found in the project's registered gameplay assembly only
  (`ElementFactory.RegisterScriptAssembly`). A name that does not resolve, or that is in two registered assemblies,
  makes the preview fail with a message citing the key, the data file and a hint.
- `values` is populated onto the instance with `Newtonsoft.Json.JsonConvert.PopulateObject`, so it follows
  the same property-name matching and nested-object rules as any other Newtonsoft.Json deserialization.
- The preview builder (`CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenDesignTimeDataLoader.cs`) sets
  the populated instance as the preview window's `WindowDataContext`, so every `{dataBinding:MGBinding
  Path=...}` in the markup binds against it exactly as it would against a real game view model.

At design time (`UIDesignModeContext.IsDesignTime == true`):
- `UIDesignModeContext.EnterDesignTime()` is called by `UIScreenPreviewPanel.RefreshPreviewOnly` and `LoadDocumentDirectly` after they build a preview, and not by `LoadAsset`; nothing resets it (`ExitDesignTime` has no caller). The flag is static and global: the first rebuild of the session has no mock data, and every build after it has, including the `LoadAsset` of another screen opened later.
- The preview builder (`UIScreenPreviewBuilder.InjectMockData`) fills the text of a `TextBlock` or `TextBox` that has no `Text`, and the `Content` of every `Button` that has no child element, with `UIScreenMockDataContext.GetText(key)`. For a `Button` the test is on child elements only: a `Content` attribute that is set is overwritten, so a `Button Content="Play"` previews as `(btnPlay)` once design time is on (observed in the editor; D28 in the [review](../../audits/retrodoc-review-ui-screens.md)). The key is the element's `Name` (or the control type, or `Label` for a `Button`, when it has no name).
- `UIScreenMockDataContext` registers bare keys: `Title` gives `"Screen Title"`, `Score` gives `"12,500"`, and so on. An element named `Title` or `Score` gets that text; an element named `lblScore` gets `"(lblScore)"`, the fallback for an unregistered key.
- Register custom mock values via `UIScreenMockDataContext.Register(key, value)` for project-specific content.

---

## 7. Screen Categories

| Category | Examples |
|----------|---------|
| **Menu** | `MainMenu`, `PauseMenu`, `SettingsMenu` |
| **HUD** | `HealthBar`, `MinimapOverlay`, `QuestTracker` |
| **Popup** | `ConfirmDialog`, `ErrorMessage`, `LevelUp` |
| **Inventory** | `InventoryScreen`, `EquipmentPanel`, `TradeWindow` |
| **Cutscene** | `DialogueBox`, `SubtitleOverlay` |

Place each category in a matching sub-directory under `Content/Screens/`.

---

## 8. Editor Workflow

1. Create the `.uiscreen` envelope and its `.xaml` file by hand (section 1); no command of the editor creates a UI screen. The runtime acquires a screen through the asset catalogue, by id or name.
2. Open the `.uiscreen` file in the screen editor (`GameEditor.TryOpenUIScreenAsset`, routed by file extension from the Content Browser).
3. Use the **Toolbox** to add controls: clicking a control button appends it as the last child of the selected node when that node can hold children, otherwise as the last child of its parent (`GameEditor.OnToolboxControlRequested`, `UIScreenNodeFactory`); the toolbox has no drag and drop. The root node cannot be deleted or cut: a screen always keeps a root.
4. Edit properties in the **Inspector** panel.
   An `Image`'s **Source** row edits its `SourceName`: type an asset id or name (or a binding), or use the
   browse button under it to pick a sprite or 2D animation from the catalogue, which writes that asset's id
   and updates the preview (ADR-0038).
5. Adjust visual position with the drag handles in the preview surface: dragging an element moves it (`Margin`, or its position in a `StackPanel`), dragging a corner handle resizes it; optional 32 px grid snapping.
6. Switch resolution presets (1280×720, 1920×1080, 375×667, 768×1024) to verify responsiveness.
7. Save with **File > Save** or **Ctrl+S**: every modified screen writes its XAML back, losslessly (only the edited
   attributes change), and loses its `*`; the screen keeps its selection and undo history. Closing a modified screen,
   or quitting the editor with one, asks whether to save it first. A XAML file changed on disk by another program
   reloads an unmodified screen automatically and clears its undo history; a modified screen keeps its unsaved edits and a message says the file changed. Saving it then asks first, with No as the default (refused without a question under automation or remote control). A save writes no other key of the `.uiscreen` envelope than `world_attachments`, and only when it changed (ADR-0435, D24).
8. A screen that declares `ui_animations` shows them in the preview: pick an animation, play it and reset it. Playing advances the animation with the elapsed time at its real duration and runs no command, so its `completed_command` does not start. Reset stops it and rebuilds the preview from the document, so the animated elements take back the values the document declares. An animation that is invalid, for example one that names an element absent from the XAML, is reported by name in the preview and cannot be played. The editor does not edit animations: they are written in the JSON (ADR-0345).
9. All edits are undoable with `Ctrl+Z` / `Ctrl+Y` (or `Ctrl+Shift+Z` to redo).

---

## 9. Performance Notes

Authoring guidance, not checked against the code:
- Avoid deeply nested layout containers (limit to ~5 levels).
- Prefer `IsHitTestVisible=false` on purely decorative elements to reduce hit-testing cost.
- Large background images should use `Stretch` alignment rather than being scaled in code.
