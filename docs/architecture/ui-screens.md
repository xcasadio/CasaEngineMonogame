# UI screens architecture

> **Status:** Implemented
> **Verified against:** `6ca39ee7d`; parameters of a screen: the change `add-ui-screen-open-parameters`, 2026-12-23; class of a screen: the change `add-ui-screen-class`, 2026-12-23; the removal of the frame fade (ADR-0392) against `5a4351c74`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How the runtime hosts MGUI: one `UIRoot` per view with a `ScreenStack`, the CasaEngine-owned MonoGame backend under `Backend/MonoGame/`, the order of UI update and draw in a frame, the state of the `GraphicsDevice` around the UI, who owns and disposes what, how a `.uiscreen` loads, and where the code breaks the rules of `AGENTS.md` section 9.
> **Code:** `CasaEngine/Framework/UI/`, `CasaEngine/Framework/UI/MGUI/`, `CasaEngine/Framework/UI/Backend/MonoGame/` (`CasaDesktopRuntime`, `CasaDrawTransaction`, `CasaDrawStateController`, `CasaMonoGameRenderInterop`, `CasaClipManager`, `CasaRuntimeBackendServices`, `CasaRenderSurfaceAdapter`, `CasaGameRenderHost`, `Assets/CasaUIAssetProvider`, `Primitives/`), `CasaEngine/Framework/Application/CasaEngineGame.cs`, `CasaEngine/Framework/Application/GameManager.cs`, `CasaEngine/Framework/Rendering/RenderPipeline.cs`, `CasaEngine/Framework/Rendering/DefaultUICompositionService.cs`, `CasaEngine.AposShapes/`

The guide for people who make a game is [UI screens](../engine/ui-screens.md); the guide of the editor tool is [UI screen editor](../editor/ui-screens-editor.md). The commands a `.uiscreen` declares are specified in [`ui-screen-commands`](../../openspec/specs/ui-screen-commands/spec.md), and the editor in [`screen-editor`](../../openspec/specs/screen-editor/spec.md). This page does not repeat them. Defects of the system are in [the review](../audits/retrodoc-review-ui-screens.md); where one touches a behaviour below, its identifier follows the sentence.

Verification note: the demo check was two launches with a screenshot capture (`UIOverlayDemo`, `WorldSpaceUIDemo`), which showed a HUD window drawn over a 3D scene and on a world quad. The pause menu, the dialogue and the mouse projection on the quad were not run, and the points marked "not measured" or "Not checked" below were not verified, hence `manual check missing`.

## Solutions and projects

| Project | Role in this system | Solutions |
|---|---|---|
| `CasaEngine` | All runtime code: `Framework/UI/` (stack, roots, screens, navigation, world UI), `Framework/UI/MGUI/` (asset, loader), `Framework/UI/Backend/MonoGame/` (the MonoGame backend of MGUI) | `CasaEngine.MonoGame.sln`, `CasaEngine.Editor.MonoGame.sln` |
| `MGUI/MGUI.Core`, `MGUI.Shared`, `MGUI.FontStashSharp` | The UI framework: desktop, windows, controls, XAML parser, rendering contracts, text engine. Referenced by `CasaEngine.csproj`. A git submodule with its own rules | both |
| `CasaEngine.EditorServices`, `CasaEngine.Editor` | The screen editor: document, commands, preview, save (`ScreenEditor/`, `Controls/UIScreen*Panel.cs`) | `CasaEngine.Editor.MonoGame.sln` |
| `CasaEngine.AposShapes` | Optional `IShapeRenderer2D` on `Apos.Shapes`. Its `.csproj` references `CasaEngine`. No solution lists it, and no `.csproj` references it | none |
| `CasaEngine.Demos` | `UIOverlayDemo` and `WorldSpaceUIDemo` | `CasaEngine.MonoGame.sln` |
| `CasaEngine.Tests` | `CasaEngine.Tests/UI/`. Neither solution lists it; it is built and run through its own `.csproj` | none |

`CasaMguiBackendOwnershipTests` states two rules in code: `CasaEngine` does not reference the MGUI MonoGame project, and `MGUI.Shared` and `MGUI.Core` do not reference Apos or NvgSharp.

```mermaid
flowchart LR
    Game[CasaEngineGame] -->|ViewAdded| Root[UIRoot per view]
    Root --> Desktop[MGDesktop - MGUI.Core]
    Root --> Stack[ScreenStack]
    Root --> Backend[CasaDesktopRuntime - Backend/MonoGame]
    Backend --> Tx[CasaDrawTransaction]
    Tx --> Shapes[IShapeRenderer2D]
    Tx --> Clip[CasaClipManager]
    Backend --> Assets[CasaUIAssetProvider]
    Stack --> Screens[IUIScreen: UIScreenBase, XamlUIScreenBase, DataDrivenScreen]
    Screens --> Loader[UIScreenLoader - XAMLParser Strict]
```

## Runtime and editor boundary

The runtime does not use the editor. `rg "CasaEngine.Editor|EditorServices"` over `CasaEngine/Framework/UI/` finds nothing.

- **Runtime:** `CasaEngine/Framework/UI/**`. It reads the whole envelope, including two fields only the editor uses (`preview_resolution`, `design_time_data_file`) and one nobody uses (`resource_files`).
- **Editor and tooling:** `CasaEngine.EditorServices` holds the document, the commands, the preview builder, `UIScreenPreviewFonts` and `EditorAssetJsonSerializer.SaveUIScreenAsset`, the only code that writes a whole envelope. `CasaEngine.Editor` holds the panels. The editor builds its own MGUI backend with `CasaMonoGameBackendBootstrap.Create(new CasaGameRenderHost<GameEditor>(this), ...)` (`GameEditor`) and its own `MGDesktop.Update()`; it does not use `UIRoot`.
- **Shared types:** the editor uses `UIScreenAsset`, `UIFontRegistry` and `XamlUIScreenBase`-side helpers from the runtime. Save and export of assets stay on the editor side, as `AGENTS.md` section 9.9 asks.
- **Who writes the `.uiscreen`:** `UIScreenAsset` has `Load` only. `SaveUIScreenAsset` writes the whole envelope. The screen editor's `UIScreenPreviewPanel.TrySaveDocument` writes the XAML file (`UIScreenDocumentFileWriter`) and, when the attachments to the world changed, the `world_attachments` key of the `.uiscreen` on disk (`UIScreenWorldAttachmentFileWriter`, ADR-0435). Which path saves the other fields from the editor is an open question for the author (D24).

The three readers of the envelope inside the editor (`UIScreenEditorSession`, `UIScreenPreviewPanel.ReadAssetFromFile`, `GameEditor.TryLoadUIScreenAsset`) and the four resolutions of the XAML path (the runtime `UIScreenLoader`, the session, the preview panel and the design-time data loader) are duplicates listed by the review as X1 to X3. See Patterns in use.

## Dependencies

- **`CasaEngine/Framework/UI` depends on:** MGUI (`MGDesktop`, `MGWindow`, `XAMLParser`, `IUIDesktopRuntime`, `IRenderHost`, `IRawInputSource`, `IUIAssetProvider`, `IUIDrawTransaction`, clipping contracts), MonoGame, `MonoGame.Extended.VectorDraw` (`PrimitiveBatch`), `FontStashSharp` through `MGUI.FontStashSharp`, the asset manager (`AssetContentManager`, `AssetCatalog`), audio (`AudioService`, `SoundAsset`), the video player (`MdecVideoPlayer`), screen effects (`ScreenEffectService`), and the render types (`RenderView`, `ViewManager`, `GraphicsStateGuard`).
- **What depends on it:** `CasaEngineGame` (creates and updates the roots), `GameManager` (first screen, action context, `ScreenManager`), `RenderPipeline` and `DefaultUICompositionService` (draw), `World` (`RegisterWorldUI`, `DrawWorldUIToTextures`), `InputRouter` (reads `IUIViewRuntime.InputState` to decide who gets the input), `Dialogue/UI/DialogueScreen`, the cutscene actions `OpenScreen` and `PlayVideo`, and the editor.
- **Graph limit:** this section comes from reading the code and `rg`; no graph query was run for the Dependencies list. A dependency absent here is not proof of absence.

## Responsibilities

| Type | Duty |
|---|---|
| `UIRoot` | Per-view root. Builds the backend, the `MGDesktop`, the text engine and the `ScreenStack`. Runs one UI frame (`RunFrame`), lays out and draws (`Draw`). Publishes `UIViewInputState` |
| `ScreenStack` | Order of the screens, modal rule, push and pop with registration of the windows on the desktop, navigation pause |
| `GameScreenManager` | Façade per game: push or remove a screen on a view by id or on the active view. Its state machine (`RegisterFactory`, `TransitionTo`, `ClearState`) has no caller (D12) |
| `IUIScreen`, `UIScreenBase`, `XamlUIScreenBase`, `DataDrivenScreen` | The screen contract and its three bases. `XamlUIScreenBase` loads a window from XAML and follows the view bounds. `DataDrivenScreen` runs commands, focus, markers, scale and holds sounds, fonts and videos |
| `ScreenInputBindingRows` | The `input_binding_rows` of a `DataDrivenScreen` (ADR-0464): takes and exchanges the buttons of a player, and plays the animations of an exchange. `DataDrivenScreen.ReportCancel` gives it the cancel while a row is taken, and `IsCommandSuspended` is true while an exchange plays |
| `ScreenSelectors`, `ScreenMemory` | The `selectors` of a `DataDrivenScreen`, bound to the player settings or to a state of the screen, and what a screen with `remember_state` finds again (ADR-0463). `UIRoot.RunFrame` gives left and right to the focused selector through `UINavigationInput.IsHorizontalCaptured` |
| `UIScreenActionContext` | Delegates through which a `DataDrivenScreen` acts on the game. Lets tests stand in for the game |
| `UIScreenAsset`, `UIScreenCommandData` | The envelope and its commands, read from JSON, with a list of format errors instead of exceptions |
| `UIScreenLoader` | Resolves the XAML path, parses it in strict mode, applies the theme |
| `UINavigationInput` | Reads keys and the chosen gamepads from a `ButtonsMapping`, repeats directions, sends `InputAction` events to the desktop |
| `ViewRenderHost` | `IRenderHost` and `IRawInputSource` of one view: view-local bounds and mouse, game events forwarded to the backend |
| `UIScaler`, `UIViewMetrics` | Scale and safe area of a view from its viewport and a reference resolution |
| `UIFontRegistry` | Reference-counted bitmap fonts shared by the text engines of all roots |
| `WorldUIComponent` | Renders a UI runtime into a render target for a world quad |
| `CasaDesktopRuntime` | The backend: host, surface, `SpriteBatch`, `PrimitiveBatch`, services, input tracker, one draw transaction |
| `CasaDrawTransaction` | One draw session: batching contexts (sprites, primitives), draw settings, scissor, stencil and mask clips, render-target changes, text and shapes |
| `CasaDrawStateController`, `CasaMonoGameRenderInterop` | Draw settings become MonoGame states and batch begin and end |
| `CasaClipManager` and three executors | Choose and run a clip strategy: scissor, stencil, mask |
| `CasaRuntimeBackendServices` | Content manager, font manager, asset provider, render-target pool, adapter registry, texture cache |
| `CasaUIAssetProvider` | Resolves images (sprite assets, animations), videos and textures for MGUI by name or id |
| `IShapeRenderer2D` | Contract for strokes and fills. `CasaLegacyShapeRenderer2D` is the default, `CasaAposShapeRenderer2D` the optional one |

## Entry points

- **Creation of a root:** `CasaEngineGame.OnViewAddedCreateUIRuntime` calls `UIViewRuntimeFactory.Create` (`MguiViewRuntimeFactory` returns `new UIRoot(game, surface, runtimeContext)`).
- **First screen:** `GameManager.UpdateWorld`, after `WorldLoaded`, calls `OpenFirstScreen(policy, FirstScreenName, CreateDataDrivenScreen)`.
- **Screens from data:** `GameManager.CreateDataDrivenScreen` calls `DataDrivenScreen.Create` with `CreateScreenActionContext`, which creates the class named by `screen_class_name` or a plain `DataDrivenScreen`, then gives it the envelope (ADR-0480); the `open_screen` action, the `OpenScreen` and `PlayVideo` cutscene actions go through it. The first two can give values to the parameters of the screen (ADR-0474); `GameManager.ReadScreenParameters` reads the declaration to check them.
- **Screens from code:** `IUIViewRuntime.PushScreen`, `GameScreenManager.PushScreenToActiveView`.
- **World UI:** `World.RegisterWorldUI`.
- **Window UI:** `CasaEngineGame.SetWindowUI`.
- **Backend alone:** `CasaMonoGameBackendBootstrap.Create(host, ...)`.

## Lifecycles

**`UIRoot`.** The constructor builds, in order: `ViewRenderHost`, the backend through `CasaMonoGameBackendBootstrap.Create` (a `CasaDesktopRuntime`), `MGDesktop`, a `FontStashSharpTextEngine` (the default font system of the game, sized like the `SpriteFont` path), the `ScreenStack`, and attaches the text engine to the game's `UIFontRegistry`. If the game has a `UIInputMapping`, it builds a `UINavigationInput`, which throws `InvalidOperationException` for a mapping it refuses (ADR-0080), so the first view stops the game. `Dispose` is idempotent: it clears the stack, detaches the fonts and disposes the asset provider. See Memory and ownership for what it leaves.

**A screen.** `Push` calls `Initialize(root)` once (only if the screen is not already in the list), registers its windows on the desktop, adds it to the list, calls `Show`. `Pop`, `Remove` and `Clear` remove it from the list, call `Hide`, then take its windows off the desktop. A `XamlUIScreenBase` builds its window in `OnInitialize` through `BuildWindow(desktop)`, which loads the XAML and calls `OnWindowLoaded`.

**A `DataDrivenScreen`.** `LoadWindow` holds the fonts (before the XAML loads, because a text element resolves its family during the load), opens a video creation scope when the provider offers one, and loads the XAML. `OnWindowLoaded` then, in order: collects the `Video` elements, refuses an envelope with format errors, resolves the values of its parameters and shows their markers (`ScreenParameters`), registers the commands (checking each action), resolves the cancel, move and open commands, finds what the screen remembers, collects the focus candidates, checks the buttons and videos, resolves the focus markers, reads the selectors and the input binding rows, prepares the design scale or the fill, sets the wrap pending, calls `OnLoaded` of the class, and starts the open command. A failure anywhere throws `InvalidOperationException` naming the envelope; `GameManager.PushNewScreen` or the code that built the screen disposes it. After the push, `Hide` disposes it (or the end of the running command does, when the command itself closed the screen).

**The draw transaction.** `CasaDesktopRuntime` creates its `CasaDrawTransaction` on the first `BeginDrawTransaction` and reuses it: `Rearm` puts it back in the state of a new one (ADR-0097). One transaction is open at a time; a second request throws. `Dispose` of the transaction ends the open batch and closes it, also when the end throws.

## Update and render order

Fixed by `CasaEngineGame.Update`, `UIRoot.RunFrame`, `RenderPipeline.Render` and the game's `Draw`.

```mermaid
sequenceDiagram
    participant G as CasaEngineGame.Update
    participant R as UIRoot (each view)
    participant W as World and GameManager
    participant P as RenderPipeline.Render
    participant D as CasaEngineGame.Draw
    G->>G: PreviewUpdate (backend refreshes input)
    G->>R: SyncUIViewMetrics, Update
    Note over R: Desktop.Update, UINavigationInput.Update, NotifyScreenBounds, ScreenStack.Update, set IsNavigationInputSuspended
    G->>G: window UI Update
    G->>W: UpdateWorldUI (WorldUIComponent.Update), UpdateWorld (first screen, world update)
    G->>G: base.Update (components), EndUpdate
    D->>P: Render
    P->>P: DrawWorldUIToTextures (each world, own guard)
    P->>P: each view: world, then UICompositionService.Compose
    Note over P: Compose = UIRoot.Draw (ValidateLayout, Desktop.Draw), then post-UI overlays
    D->>D: window UI Draw (own guard)
```

- **Update.** `CasaEngineGame.Update` fires `PreviewUpdate` (each `CasaDesktopRuntime` refreshes `UpdateArgs`, drains text input and calls `Input.Update`; the first `FrameElapsed` counts from the `StartTime` its `UIRoot` gave it, the time of the Update that created the view), then for each view calls `SyncUIViewMetrics` and `UIRoot.Update`, then the window UI, then each world's `UpdateWorldUI`, then `GameManager.UpdateWorld`, then the components, then `EndUpdate` (the backend calls `UpdateHandlers`). So the UI sees the input first and gameplay second.
- **Inside a UI frame (`UIRoot.RunFrame`).** `Desktop.Update()`; then, with a mapping, `IsSuspended` is set from the stack and `UINavigationInput.Update`; then `NotifyScreenBounds`; then `ScreenStack.Update`; then `Desktop.IsNavigationInputSuspended` is set from the stack. The comment says the last one goes between two desktop updates, as MGUI asks (ADR-0081).
- **Inside `ScreenStack.Update`.** The topmost screen whose `BlocksViewsBelow` is true sets the start index. Screens below it that are `DataDrivenScreen` get `FollowFocusWhileFrozen`; the screens from the start index to the top get `Update`, bottom to top. A comment in that method says "lowest blocking screen" while the code takes `TopBlockingScreen`, the topmost one (D25 in [the review](../audits/retrodoc-review-ui-screens.md)). `ScreenStack` walks a live list by index: a screen removed during the walk shifts the following ones (D10). `IUIScreen.Layer` and `UILayer` do not take part (D11).
- **Draw.** `RenderPipeline.Render` first draws each world's UI components into their render targets, each under its own `GraphicsStateGuard` (`WorldUIComponent.DrawToTexture`), then each view. The UI of a view is composed through `view.UICompositionService` (the default is `DefaultUICompositionService`): `UIRoot.Draw`, which calls `LayOutBeforeDraw` (`MGDesktop.ValidateLayout`, ADR-0312) then `Desktop.Draw()`, and then every post-UI overlay of the view. `Compose` has three callers. `RenderPipeline.RenderHdrView` calls it after the tonemapping, the FXAA pass when it is enabled, and the post-tonemap renderers, only when the view renders through the HDR target (`useHdr` in `RenderPipeline.Render`; otherwise `pipeline.RenderView` runs) and its pipeline is an `IScenePhaseViewPipeline` whose `SupportsScenePhase` is true. `DefaultViewPipeline.RenderView` calls it at the end of its single pass. The editor's `OverlayViewPipeline` calls it too (`CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs`). `SupportsScenePhase` is `true` by default in the interface, and `SkyBackgroundViewPipeline` follows its inner pipeline; no other override was found by `rg`. The game then draws the remaining components, and last the window UI on its own surface under a `GraphicsStateGuard`.
- **Draws outside this order.** `WorldUIComponent.DrawToTexture` (before the views), the window UI (after everything), and the editor, which runs its own `MGDesktop.Update` and draw and does not use `UIRoot`.
- **The order inside `Desktop.Draw()`** (z-order of windows, `BringToFront`) belongs to MGUI. `DataDrivenScreen.KeepModalWindowInFront` raises a modal window each `Update` while it is at the top, because MGUI raises a clicked window.

### State of the `GraphicsDevice` around the UI

- **Before.** `RenderPipeline.Render` opens a `GraphicsStateGuard` for the view (`using var guard`) before it draws the world, and the composition of the UI runs inside it. A resize resets the device scissor to the whole back buffer (`UiDeviceScissor.ResetToBackBuffer`, from `CasaEngineGame.OnWindowClientSizeChanged`, ADR-0054). The window UI and each `WorldUIComponent` open their own guard.
- **During.** `CasaDrawStateController.Begin` starts a `SpriteBatch` or a `PrimitiveBatch` with the blend, sampler, depth-stencil, rasterizer and effect of the current `DrawSettings`. The primitives path also writes those four states straight on the device. Every rasterizer of the map has `CullMode.None`. A clip changes the scissor and the rasterizer type and restores them on release. A mask clip changes the render target and renders into a pooled target.
- **After.** `CasaDrawTransaction.Dispose` ends the batch and does not restore the device states. The doc of `Rearm` says what the previous use left on the device stays. The caller's `GraphicsStateGuard` restores the state when it is disposed, which is after the post-UI overlays of the same view. The backend and the compositor do not restore between the UI and those overlays: the overlays start from what the UI left. Whether the caller alone owns the restore or each pass must leave a clean state (`AGENTS.md` section 9.4) is an open question for the author (D23). The code does the first. The page [CasaEngine extensible MonoGame backend](../engine/casaengine-mgui-backend-extensibility.md) used to state the second reading; its checkpoint now follows the code.

## Data flows

**Input to action.**

1. `CasaEngineGame.Update` fires `PreviewUpdate`. `ViewRenderHost` forwards it and `CasaDesktopRuntime` builds `UpdateBaseArgs` from `ViewRenderHost.GetMouseState()` (view-local, or virtual pixels through the presenter of a buffered view) and the keyboard state of the window input source.
2. `Desktop.Update()` dispatches to controls. With a `UIInputMapping`, `UINavigationInput.Update` reads the held inputs from the desktop's input tracker, and the other gamepads of `UIGamePads` from MonoGame (ADR-0460), fires edges and repeats, and calls `Desktop.TryHandleInputAction(InputActionEvent)`. Without it, MGUI reads its own tables (`UseRawNavigationInput` stays true).
3. A button with a `CommandName` runs the command that `RegisterCommands` added to the window resources, which only calls `Remember(command)`.
4. `DataDrivenScreen.Update` moves the remembered command to running and calls `RunCommand` / `RunUntilWait`, which calls `UIScreenActionContext` delegates, which `GameManager` implements (`PushNewScreen`, `SetWorldToLoad`, `PlaySound`, `StartScreenFade`, `Quit`).
5. The pointer and keyboard state of each view is read back by `InputRouter` from `IUIViewRuntime.InputState` (`IsPointerOverUI`, `IsPointerCaptured`, `IsKeyboardCaptured`, `HasModalInput`) to decide whether gameplay gets the input.

**Asset to window.** The catalogue entry of a `.uiscreen` gives a file; `AssetLoader<UIScreenAsset>` parses the JSON and calls `UIScreenAsset.Load` (registered in `AssetLoaderRegistry`); `XamlUIScreenBase.AcquireScreenAsset` takes a counted handle; `UIScreenLoader.Load` resolves the XAML file and calls `XAMLParser.LoadRootWindow(desktop, source, XamlLoaderMode.Strict)`; the window comes back unregistered; `ScreenStack.Push` registers it.

**Draw.** `Desktop.Draw()` asks the backend for `BeginDrawTransaction`; MGUI calls the transaction (text, textures, shapes, clips); `CasaDrawTransaction.Dispose` flushes.

## Memory and ownership

- **`UIRoot` owns** its backend (`CasaDesktopRuntime`, with a `SpriteBatch`, a `PrimitiveBatch(1024)` and, in `CasaRuntimeBackendServices`, a `ContentManager(host, "Content")`, a `FontManager`, a render-target pool, an adapter registry, a texture cache and the `CasaUIAssetProvider`), its `MGDesktop`, its text engine and its `ScreenStack`.
- **What `UIRoot.Dispose` frees:** it clears the stack, detaches the text engine from `UIFontRegistry`, disposes the asset provider (which gives back the sprite handles, animated images and videos it holds). That is all.
- **What it does not free (D5).** `CasaDesktopRuntime`, `SpriteBatch`, `PrimitiveBatch` and the content manager are not disposed, and `CasaDesktopRuntime` is not `IDisposable`. `ViewRenderHost` adds handlers to `CasaEngineGame.PreviewUpdate` and `EndUpdate` in its constructor and has no `Dispose`. `CasaDesktopRuntime` adds two lambdas to `Host.PreviewUpdate` and `Host.EndUpdate` and never removes them. `CasaTextureCache` disposes its textures only when the `SpriteBatch` raises `Disposing`, which does not happen. `CasaEngineGame` creates a `UIRoot` for each view added and disposes it when the view is removed (also at a world change, ADR-0087), so each disposed root stays reachable from the game and keeps being called each frame. By contrast `CasaGameRenderHost` removes its three handlers in `Dispose`. The visible effect of a dead root on a running game was not measured.
- **Screens (D20).** `ScreenStack.Clear` only calls `Hide`. A `DataDrivenScreen` disposes itself in `Hide`. A `XamlUIScreenBase` of another kind keeps its data bindings (in a static MGUI registry) and its asset handle until its owner calls `Dispose`; nothing in the code says who the owner is.
- **Screen holds.** A `DataDrivenScreen` holds the sound assets it plays (`AssetHandle<SoundAsset>`), the bitmap fonts of `fonts` (through `UIFontRegistry.Acquire`), the envelope (`AssetHandle<UIScreenAsset>`) and its `Video` players, and gives them back in `Dispose`.
- **`UIFontRegistry`.** Counts holders per font. When the last holder leaves, the asset handle is disposed and the font stays on the text engines until the asset manager frees it. `OnFontDisposed` keeps an entry that still has holders (D16).
- **Providers.** `CasaUIAssetProvider.TryResolveImage` adds to `_heldSprites` and `_heldSpriteData` at each call and has no cache; the lists are released at `Dispose` or `ReleaseHeldAssets` (D14). Animations and videos are cached by name.
- **Pools and buffers.** `CasaRenderTargetPool` pools render targets for mask clips (at most 16 in all, 4 per key). `CasaDrawTransaction` keeps its textured-triangle buffers and its clip slots across uses. `DataDrivenScreen` keeps its lists and clears them.
- **Class of a screen.** The asset keeps its name, never its type, and no engine code caches an instance. A closed screen lets the gameplay assembly unload: MGUI keeps neither the assemblies loaded while it reads XAML nor the elements removed from a window (ADR-0051 of MGUI). The editor opens no data-driven screen, in play mode either, and its preview does not create the class.
- **Values of the parameters.** They belong to the `DataDrivenScreen`, not to the envelope, which two open screens can share. `ScreenMemory` keys what `remember_state` keeps by the id of the asset and these values.
- **Static state.** `CasaMonoGameRenderInterop` keeps static dictionaries of states; `CustomDepthStencilMap` has no bound.
- **`WorldUIComponent`** owns its `RenderTargetSurface` and disposes it. It does not own the `UIView` set on it: the demo's `Clean` disposes the component but not the `UIRoot` it created.

## Threading

No threading found. `rg` for `Thread`, `Task`, `lock`, `Interlocked`, `async` and `Parallel` over `CasaEngine/Framework/UI/` returns nothing. All calls run on the game thread from `Update` and `Draw`.

## Events

| Event or callback | Declared in | Subscribers |
|---|---|---|
| `CasaEngineGame.PreviewUpdate`, `EndUpdate` | `CasaEngineGame` | `ViewRenderHost` (one pair per `UIRoot`, never removed), `CasaGameRenderHost` (removed in `Dispose`) |
| `IRenderHost.PreviewUpdate`, `EndUpdate` | `ViewRenderHost`, `CasaGameRenderHost` | `CasaDesktopRuntime` (lambdas, never removed) |
| `CasaDesktopRuntime.EndUpdate`, `TextEngineChanged` | `CasaDesktopRuntime` | Not checked: the subscribers are on the MGUI side |
| `ViewManager.ViewAdded`, `ViewRemoved` | `ViewManager` | `CasaEngineGame` (creates and disposes the roots) |
| `UINavigationInput.CancelNotHandled`, `SubmitOrCancelPressed` | `UINavigationInput` | `UIRoot` (reports a Cancel to the top `DataDrivenScreen`, skips its videos) |
| `BitmapFont.Disposed` | `BitmapFont` | `UIFontRegistry` |
| `SpriteBatch.Disposing` | MonoGame | `CasaTextureCache` |
| Window `WindowClosed`, button command handlers | MGUI | screens written in code (see the demos) |

`DataDrivenScreen` reads the focus every `Update` and does not subscribe to `MGDesktop.FocusedKeyboardHandlerChanged`: the event also fires for a frozen screen, which gets no `Update` (comment of `ShowFocusMarkers`).

## Serialization

A `.uiscreen` is a JSON object read by `UIScreenAsset.Load`. Keys: `source_xaml_file`, `screen_class_name`, `theme_name`, `preview_resolution`, `design_time_data_file`, `resource_files`, `is_modal`, `fill_view`, `default_focus`, `fonts`, `ui_commands` (`name`, `actions`: `type`, `target`, and for `fade_screen` `layer`, `blend_mode`, `from`, `to`, `duration_seconds`), `focus_wrap`, `cancel_command`, `move_command`, `on_open_command`, `focus_markers` (`element`, `marker`), `parameters` (`name`, `default`, `options`: `value`, `markers`). `default_focus`, `on_open_command`, the `setting` of a selector or of `input_binding_rows` and the `target` of `reset_setting` also take `{ "parameter", "values" }`, and `open_screen` takes `parameters`.

- Base fields are read directly; a wrong JSON type throws and `AssetLoader` logs it without the field name (D15).
- Every other field is read with a type check. A wrong type adds a sentence to `CommandFormatErrors`, and `DataDrivenScreen` refuses the envelope at load. A value left out keeps its default.
- An action of an unknown `type` keeps its JSON in `UnknownData`, is written back as it was, and is refused at load.
- Enum fields (`layer`, `blend_mode`) accept the exact name of the enum only. Colours are `[r, g, b]` or `[r, g, b, a]` with whole numbers from 0 to 255 (`UIScreenAsset.ReadColor`); the cutscene serializer has a second copy of these readers with a different integer test (X5).
- The writer is `EditorAssetJsonSerializer.SaveUIScreenAsset`: it always writes `source_xaml_file`, `theme_name`, `preview_resolution` and `resource_files`, and writes the other fields only when set. A field refused at read time is not kept, except an unknown action (D24).
- The XAML is MGUI's format, parsed by `XAMLParser`. Its serialization in the editor is outside this page.

The specs [`ui-screen-commands`](../../openspec/specs/ui-screen-commands/spec.md) and [`screen-editor`](../../openspec/specs/screen-editor/spec.md) hold the requirements on these formats.

## Asset pipeline

- `.uiscreen` files are catalogued with the asset type `uiscreen` (`Constants.FileNameExtensions.UIScreen`); `GameManager.IsScreenAsset` tests that type before an action opens a screen.
- Loading: `AssetLoaderRegistry` registers `AssetLoader<UIScreenAsset>`. A screen acquires its envelope through `AssetContentManager.Acquire<UIScreenAsset>(id)`; a name is turned into an id with `AssetCatalog.Get`.
- The XAML file is not an asset of the catalogue. `UIScreenLoader.ResolveSourceXamlPath` finds it by path: absolute, then relative to the envelope, then relative to `EngineEnvironment.ResolveProjectPath(EngineEnvironment.ProjectPath)`. It tests that each candidate exists and names the paths it tried when none does (the editor session, the preview panel and the design-time data loader have their own resolutions; X1).
- Images named in XAML (`SourceName`) go through `CasaUIAssetProvider`: `TryResolveImage` accepts a sprite asset by id or name, `TryCreateAnimatedImage` an animation, `TryCreateVideo` an `mdecvideo` asset. The provider needs the game's `AssetContentManager`, passed by `CasaMonoGameBackendOptions` (the editor attaches it later with `AttachAssetContentManager`).
- Fonts: `fonts` names `.fnt` assets, held through `UIFontRegistry` for the lifetime of the screen.

## Errors

- **Invalid data throws at load.** An envelope error is an `InvalidOperationException` that starts with `UIScreen asset '<file>':`. A XAML error is a `XamlLoaderException` (strict mode), with file, line and column; a failure MGUI only finds while attaching the tree is wrapped the same way (`UIScreenLoader.Load`). A missing XAML file is a `FileNotFoundException` that lists the candidates. The `UIScreenLoader` message for a missing path says `SourceXamlFile` where the key is `source_xaml_file` (D22).
- **Strict mode** is the point of the loader: an unknown element or a name declared twice fails at load rather than breaking a later lookup by name.
- **No exception per frame.** The commands are checked at load. An action that throws at run time ends its list and is not resumed (`RunCommand`).
- **Silent paths.** `CasaUIAssetProvider.TryLoadTexture` catches every exception and returns `false` (D8). `CasaUIAssetProvider` logs one warning per unresolvable image, animation or video name. The mistyped `FontFamily` of a text element falls back to the default font without a message (MGUI does not report it).
- **Programming errors.** `ScreenStack.Push` throws `ArgumentNullException` for a null screen and nothing for a duplicate or disposed one (D13). `CasaDesktopRuntime.BeginDrawTransaction` throws when a transaction is already open.
- **`NotImplementedException` and `NotSupportedException` in the backend** are guards. `CasaDrawTransaction` throws `NotImplementedException` in `FillTrianglePrimitiveCore`, `FillTriangleCore`, `DrawTexturedTriangleList` and `FillQuadrilateralLinearClampCore` when the rasterizer culls faces; `CasaDrawStateController.Begin`, `CasaMonoGameRenderInterop` (sort mode and depth-stencil type) throw it for an unknown enum value; `CasaClipManager.Push` throws `NotSupportedException` for a strategy with no executor. Every rasterizer of `CasaMonoGameRenderInterop` has `CullMode.None`, so the first group is not reached. Two `TODO` comments at the top of `CasaDrawTransaction` and before the ellipse methods describe work that exists (`SetEffect`, `FillEllipse`, `StrokeEllipse`, `StrokeAndFillEllipse`) (D17).
- **Mapping errors** stop the game at the first view (`UINavigationInput`, message starting `UI input mapping '<file>':`).

## Extension points

- **A screen:** implement `IUIScreen`, or derive `UIScreenBase` or `XamlUIScreenBase` (`OnWindowLoaded`, `OnScreenBoundsChanged`, the protected `LoadWindow` that `DialogueScreen` overrides to try a project replacement first).
- **A UI runtime:** `IUIViewRuntime` and `IUIViewRuntimeFactory` (`CasaEngineGame.UIViewRuntimeFactory`, from `EngineRuntimeContext`). `UIRoot` is the only implementation found in the engine.
- **The backend:** `CasaMonoGameBackendOptions` has `AssetProvider`, `AssetContentManager`, `AudioService`, `TextEngine`, `ConfigureAdapters` (register image and render-target adapters in `CasaBackendAdapterRegistry`) and `CreateShapeRenderer` (an `IShapeRenderer2D` factory).
- **Shapes:** `CasaMonoGameBackendOptions.CreateAposShapeRendererFactory()` creates `CasaAposShapeRenderer2D` by reflection from the `CasaEngine.AposShapes` assembly, and throws `InvalidOperationException` if the assembly is not there. No caller of that factory was found by `rg`, and no solution builds the assembly (see [the backend extensibility page](../engine/casaengine-mgui-backend-extensibility.md)).
- **Action types:** a new `UIScreenActionType` needs a name in `UIScreenActionTypeNames`, a check in `DataDrivenScreen.PrepareAction`, a delegate in `UIScreenActionContext`, a case in `DataDrivenScreen.Execute` and a case in the writer; the spec `ui-screen-commands` lists the existing types.
- **Navigation:** a `.buttonsMapping` through `UIInputMapping`; no hook beyond the two callbacks of `UINavigationInput`.

## Performance constraints

Rules: `AGENTS.md` section 9.3 (no LINQ, closures, per-frame lists or strings in `Update`, `Draw`, layout, input) and 9.4 (no allocation while rendering).

**Followed.** `UINavigationInput` keeps its delegate (`_isHeldOnDevices`) and uses bit masks for held inputs. `ScreenStack.NotifyScreenBounds` and `Update` use indexed loops. `DataDrivenScreen` keeps its focus and marker lists and writes a marker only when the focus changes. The draw transaction is reused (ADR-0097), the shape renderer is created once, the scissor scopes are re-armed, and a real frame at rest allocates nothing according to [the backend page](../engine/casaengine-mgui-backend.md#allocation-free-desktop-frame) and its test `DesktopFrameGpuAllocationTests`. `DataDrivenScreen.ApplyDefaultFocus` polls until the target can take the focus and then clears its list.

**Broken, from the review.**

- `ViewRenderHost.GetMouseState` runs `Views.FirstOrDefault(v => ReferenceEquals(v.Surface, _surface))`, a LINQ call with a lambda that captures `this`, at each read by MGUI (D6).
- `CasaDrawTransaction.FillQuadrilateralLinearClampCore` builds `CurrentSettings with { SamplerType = ... }` at each gradient fill (D7). `CasaLegacyShapeRenderer2D.StrokeCircle` and `StrokeEllipse` build arrays and lists. The mask clip makes three settings copies and a closure at each push. `StrokeAndFillPolygon` makes a list when its vertices are not already an `IReadOnlyList` (D7). `DrawSettings` is a `sealed record class` (`MGUI/MGUI.Shared/Rendering/DrawSettings.cs`), so each `with` allocates.
- `UIRoot.IsPointerOverUI` and `IsPointerCaptured` run `Windows.Any(...)` at each read, and `InputRouter` reads them several times per frame (D18).
- `CasaDrawTransaction.DrawTexturedTriangleList` looks up two effect parameters by name at each call (D21).
- `CasaDrawTransaction` and the backend still allocate for a stencil clip, `SetDrawSettingsTemporary` and `SetTransformTemporary`, according to the backend page.
- `CasaEngineGame.Update` takes `GameManager.ViewManager.Views.ToArray()` and builds `Views.Select(...).Distinct().ToList()` on every call, before the world update (`CasaEngineGame.cs`, around lines 633 and 645-648). `CasaEngineGame.Draw` also builds a list from `Components.Where(...).Cast<IDrawable>().OrderBy(...).ToList()` at each call (around lines 720-724). This is D4 of [the review of the application and game loop](../audits/retrodoc-review-application-and-game-loop.md).
- `ViewMouseViewport` is a public class with no reference in the solution found by `rg`.

## Patterns in use

- **Façade:** `GameScreenManager` over the `ViewManager` and the per-view `IUIViewRuntime`. Its state machine is dead code (D12).
- **Template method:** `UIScreenBase.Initialize` calls `OnInitialize`; `XamlUIScreenBase.BuildWindow` calls `LoadWindow` and `OnWindowLoaded`.
- **Delegate context for testability:** `UIScreenActionContext`, and the internal `ScreenStack.PushBuilt`, `UIRoot.RunFrame` and `UIRoot.LayOutBeforeDraw`, which exist because a `UIRoot` needs a graphics device.
- **Counted handles:** `AssetHandle<T>` for the envelope and the sounds, `UIFontRegistry` holders for fonts.
- **Reusable transaction and slots:** one `CasaDrawTransaction` per runtime, `ClipSlots` and `GenerationSlots` for temporary changes, with generation counters in the handles.
- **Strategy:** `IShapeRenderer2D` (two implementations), clip executors chosen by `ClipStrategy`.
- **Bootstrap and options:** `CasaMonoGameBackendBootstrap.Create` with `CasaMonoGameBackendOptions`.
- **Duplicates listed by the review.** X1: four resolutions of the XAML path. X2: three readers of the envelope in the editor. X3: `UIScreenEditorSession` and `UIScreenPreviewPanel` both open a screen. X4: two validations of document properties (`UIScreenValidator` has no caller in the editor). X5: `ReadEnum` and `ReadColor` copied between the envelope and the cutscene serializer. X6: `GetCircleVertices` and `GetEllipseVertices` do the same calculation. Candidates: C1, `CasaDrawTransaction` and the MGUI `DrawTransaction` share an error message and not yet compared; C2, the screen `fade_screen` and the cutscene `FadeScreenFrames` were two full-screen fades with different units, until [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md) removed `FadeScreenFrames`; C3, the two shape renderers. All are in [the review](../audits/retrodoc-review-ui-screens.md).

## Related ADRs

- [ADR-0038](../decisions/0038-game-screens-are-assets-bound-to-view-models.md): screens are assets.
- [ADR-0048](../decisions/0048-virtual-resolution-with-integer-fit-and-black-bands.md): virtual resolution.
- [ADR-0054](../decisions/0054-mgui-clip-rectangles-are-local-to-the-view.md): clip rectangles are view-local, device scissor reset.
- [ADR-0070](../decisions/0070-view-layout-area-and-window-ui.md): the window UI.
- [ADR-0078](../decisions/0078-ui-screens-declare-commands-in-data.md), [0079](../decisions/0079-data-driven-screens-follow-the-design-resolution-and-hold-their-fonts.md), [0080](../decisions/0080-data-driven-navigation-through-a-ui-input-mapping.md), [0081](../decisions/0081-screen-fades-and-waits-in-data-driven-commands.md), [0082](../decisions/0082-screens-run-a-command-on-open-and-mark-the-focus.md): data-driven screens.
- [ADR-0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md): a world's design resolution, the root disposed at a world change.
- [ADR-0097](../decisions/0097-desktop-runtime-owns-its-draw-transaction.md): one transaction per runtime.
- [ADR-0277](../decisions/0277-the-screen-preview-shows-a-screen-at-the-chosen-window-size-and-design-scale.md), [0278](../decisions/0278-a-screen-may-fill-the-view-in-design-pixels.md), [0279](../decisions/0279-the-screen-preview-holds-the-bitmap-fonts-a-screen-declares.md): preview and fill.
- [ADR-0309](../decisions/0309-a-ui-frame-lays-out-the-screens-changes-before-it-is-drawn.md), [0312](../decisions/0312-the-ui-is-laid-out-just-before-it-is-drawn.md): place of the layout pass.
- [ADR-0474](../decisions/0474-a-data-driven-screen-declares-the-parameters-it-is-opened-with.md): parameters of a data-driven screen.
- [ADR-0480](../decisions/0480-a-data-driven-screen-names-its-game-class.md): class of a data-driven screen.
