# Sprites architecture

> **Status:** Implemented
> **Verified against:** `be615027a`; the unknown profile of a sprite volume against `f70755045` + this change; the circle of the collision overlay against `e0d2a88a6` + this change; the own copy of the sprite effect against `081ae8daa` with the change that adds it; the warning for an unreadable sprite against `4f1365fd7` with the change that adds it; the warnings of the depth sort keys against `8abdf5613` with the change that adds them; the release of the preview sprite against `b971e6064` with the change that adds it; the removal of `DrawDirectly` against `cc2261609` with the change that removes it; the device states of the 2d queues against `a02c3c366` with the change that restores them; the named required fields of a sprite (D6) against `cc9ce1045` + this change; the writers reading private state through `internal` members against `161dcbefc` + this change (tests); the saved collision shapes (ADR-0534) against `0b85ce53d` + this change; the order of the sprites and the translucent meshes against `0a3fd64d9`; the shared order of the translucent sprites and meshes (ADR-0571) against `866f948c3`; the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests)
> **Verification:** code, build, manual check missing
> **Summary:** How a `.sprite` asset becomes pixels: the asset types, the sprite renderer queue and its sort and draw order, the three sprite shaders, the GPU states it sets, who owns what, how the file is read and written, the editor tooling around it, and the defects the review found.
> **Code:** `CasaEngine/Framework/Assets/Sprites/`, `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs`, `CasaEngine/Framework/Application/Components/Renderer2DComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs`, `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs`, `CasaEngine/Framework/Rendering/Depth/`, `CasaEngine/Framework/Rendering/Draw2D/`, `CasaEngine/Framework/Rendering/ScreenTexelGrid.cs`, `CasaEngine/Content/Shaders/SpriteBatch.fx`, `PsxQuad.fx`, `ScreenTexelSprite.fx`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (`SaveSpriteData`), `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs`, `SpritePreviewViewport.cs`, `CasaEngine.Editor/Runtime/EditorSpritePreviewComponent.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorSpriteOverlayRenderer.cs`, `CasaEngine.Editor/ContentBrowser/Services/SpriteSceneThumbnailRenderer.cs`

This document describes the sprite system (S15 of the retrodocumentation audit) as the code stands. The behaviour rules are in the spec [sprite-rendering](../../openspec/specs/sprite-rendering/spec.md) and are not repeated here. The defects quoted below come from the review [retrodoc-review-sprites.md](../audits/retrodoc-review-sprites.md) (D, P, X and C numbers); each was checked again against the code for this document, and nothing is corrected by it.

Out of scope, only named where they call the renderer: the animated sprite (`CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`), the tile map (`TileMapComponent.cs`, `CasaEngine/Framework/Assets/TileMap/Tile.cs`, `CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs`), the background layers (`ScrollingLayerComponent.cs`, `CellularLayerComponent.cs`), the video sprite (`VideoSpriteComponent.cs`), the screen effect (`ScreenEffectComponent.cs`) and the effect quads (`EffectQuadComponent.cs`). The five `Components` files are under `CasaEngine/Framework/Application/Components/` and the video sprite is next to the static sprite.

## Solutions and projects

Both solutions contain the runtime project `CasaEngine/CasaEngine.csproj` (`CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln`). The editor solution adds the two editor projects.

| Project | What it holds for sprites |
|---|---|
| `CasaEngine` (runtime) | Asset types in `Framework/Assets/Sprites/`; the renderer `SpriteRendererComponent` and the screen queue `Renderer2DComponent` in `Framework/Application/Components/`; `StaticSpriteComponent`, `SpriteCollisionHelper` and `DepthSortable2DComponent` in `Framework/Scene/Entities/Components/`; the sort and blend types in `Framework/Rendering/Depth/`; `Line2dRenderer` in `Framework/Rendering/Draw2D/`; `ScreenTexelGrid` in `Framework/Rendering/`; the shaders in `Content/Shaders/` (`SpriteBatch.fx`, `PsxQuad.fx`, `ScreenTexelSprite.fx`, listed in `Content/Content.mgcb`). `SpriteBatch.fx` is also in `BuiltInShaderCatalog` (`SpriteBatchContentName`). |
| `CasaEngine.EditorServices` | The writer: `EditorAssetWriterService`, `EditorAssetJsonSerializer.SaveSpriteData`, and the sprite components in `EditorEntityJsonSerializer` (`SaveStaticSpriteComponent`, `SaveDepthSortable2DComponent`, `SaveCollision2d`). |
| `CasaEngine.Editor` | The sprite document: `SpriteAssetInspectorPanel`, `SpritePreviewViewport`, `EditorSpritePreviewComponent`, `EditorSpriteOverlayRenderer`, `SpriteSceneThumbnailRenderer`, and the routing in `GameEditor`. |
| `CasaEngine.Tests` | Tests that exercise the system, not run for this document: `Rendering/SpriteRendererComponent*Tests.cs` (PSX quad, PSX semi-transparency, draw order, capacity, blend mode), `Assets/SpriteDataPsxSemiTransparencyTests.cs`, `Scene/DepthSortable2DComponentTests.cs`, `Scene/StaticSprite*Tests.cs`, `Scene/SpriteComponentDrawOrderTests.cs`, `Physics/SimulationSpaceLoweringTests.cs`. |

Sample `.sprite` files: `Projects/BufferedResolutionSample/Images/*.sprite`. Samples that use sprites: `Projects/OrientedSpriteSample`, `Projects/SpriteDrawOrderSample`, `Projects/SpriteCutsceneSample`.

## Runtime and editor boundary

The runtime reads a `.sprite` and draws it. The editor and the tooling write it. `SpriteData` has `Load(JObject)` and no save method.

| Side | Files |
|---|---|
| Runtime (`CasaEngine`) | Everything in the project table above, plus the hot reload entry `CasaEngineGame.ReloadSpriteAsset` (`CasaEngine/Framework/Application/CasaEngineGame.cs`), which the editor calls after a save. |
| Tooling (`CasaEngine.EditorServices`) | `.sprite` and sprite component serialization, and the `AssetSaved` event of `EditorAssetWriterService`. |
| Editor (`CasaEngine.Editor`) | The sprite document panel, its preview, the overlay and the thumbnails. |

The save of a `.sprite` happens in the tooling: `SpriteAssetInspectorPanel.TrySaveLoadedAsset` calls `EditorAssetWriterService.SaveAsset`, which serializes through `EditorAssetJsonSerializer` and writes the file under `EngineEnvironment.ProjectPath`. The save of the sprite component of an entity goes through `EditorEntityJsonSerializer.SaveStaticSpriteComponent`, which reads the sprite data through the `internal` property `StaticSpriteComponent.LoadedSpriteData`.

Crossings of the line, as the code has them:

- The editor preview `EditorSpritePreviewComponent` derives from the runtime `SceneComponent` and calls the runtime `SpriteRendererComponent.DrawSprite`.
- The editor overlay uses the runtime `SpriteCollisionHelper.GetDebugColor` and draws through MGUI (`IUIDrawContext`), not through the sprite renderer.
- Runtime code does not refer to editor types (the runtime project does not reference the editor projects).

## Dependencies

What the system uses:

- Assets: `AssetContentManager` (`CasaEngine/Framework/Assets/AssetContentManager.cs`: `Acquire`, `LoadCopy`, `Replace`), `AssetHandle<T>`, `AssetCatalog`, `AssetLoader<T>` registered for `SpriteData` in `AssetLoaderRegistry.RegisterLoaders`, and the `Texture` asset (`CasaEngine/Framework/Assets/Textures/Texture.cs`) that holds the `Texture2D`.
- Scene: `Entity` (`CasaEngine/Framework/Scene/Entities/Entity.cs`), `SceneComponent`, `World` (`CasaEngine/Framework/Scene/World/World.cs`: `World.Draw`, `World.CurrentRenderFrame`, `World.PhysicsWorld`), `CameraComponent`.
- Rendering: `RenderFrame`, `IViewFlushableRenderer`, `IPostTonemapRenderer`, `Line3dRendererComponent` (debug shapes), `ScreenTexelGrid`, `ColorPipeline.fxh` (included by the three shaders), `BuiltInShaderCatalog` (`CasaEngine/Framework/Rendering/Shaders/BuiltInShaderCatalog.cs`), `RenderPipeline` (`CasaEngine/Framework/Rendering/RenderPipeline.cs`), `DefaultViewPipeline` (`CasaEngine/Framework/Rendering/DefaultViewPipeline.cs`), `JsonHelper` (`CasaEngine/Core/Serialization/JsonHelper.cs`, the readers of the `.sprite` keys).
- Physics: `IPhysicsWorld` (`CreateGhostObject`, `SpacePolicy.Lower`), `PhysicsBody`, `GameSettings.PhysicsEngineSettings.CollisionProfiles`.

What uses the sprite renderer (`SpriteRendererComponent`), found with `rg` and CodeGraph; the absence of a caller in these tools is not a proof:

| Caller | Path | Entry used |
|---|---|---|
| `StaticSpriteComponent` | `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs` | `DrawSprite` by world transform |
| `AnimatedSpriteComponent` | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs` | `DrawSprite`, `DrawPsxQuad` |
| `TileMapComponent`, `Tile` | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs`, `CasaEngine/Framework/Assets/TileMap/Tile.cs` | `DrawSprite`, `DrawStaticBatch` |
| `TileMapSurfaceComponent` | `CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs` | `Flush`, on its own surface, outside the view pipeline (the renderer comes from `ResolveSpriteRenderer`) |
| `ScrollingLayerComponent`, `CellularLayerComponent` | `CasaEngine/Framework/Application/Components/` | `DrawSprite` |
| `VideoSpriteComponent` | `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs` | `DrawSprite` of a raw texture |
| `ScreenEffectComponent` | `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs` | `DrawSprite` (through `SubmitOverlay`): in the `BelowUI` layer during its `Update`, flushed by the view pipeline; in the `AboveUI` layer followed by `Flush` in its post-UI `Draw(GraphicsDevice, RenderView, in RenderFrame)` |
| `EffectQuadComponent` | `CasaEngine/Framework/Application/Components/EffectQuadComponent.cs` | `DrawPsxQuad` |
| `EditorSpritePreviewComponent`, `EditorTexturePreviewComponent` | `CasaEngine.Editor/Runtime/` | `DrawSprite` |

Other types named below: `ScreenEffectService` (`CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs`), `SkinnedMaterialCoverage` (`CasaEngine/Framework/Rendering/Models/SkinnedMaterialCoverage.cs`), `NavigationDebugDraw2D` (`CasaEngine/Framework/AI/Navigation/NavigationDebugDraw2D.cs`), `ViewBackgroundRendererComponent` (`CasaEngine/Framework/Rendering/ViewBackgroundRendererComponent.cs`), `OverlayViewPipeline` (`CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs`), `CutsceneActionPropertyEditor` (`CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs`), `GameEditor` (`CasaEngine.Editor/GameEditor.cs`), `ContentBrowserPanel` and `WorldViewportPanel` (`CasaEngine.Editor/Controls/`), `DocumentInspectorHistory` (`CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs`), `PreviewWorldDriver` (`CasaEngine.Editor/Runtime/PreviewWorldDriver.cs`).

Who uses `StaticSpriteComponent` itself: the cutscene actions call `StartMove` and `StartTint` (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`), and `CasaEngineGame` refreshes it on a sprite hot reload.

`DepthSortable2DComponent` is read by `StaticSpriteComponent` and `AnimatedSpriteComponent`; `TileMapComponent` recomputes a similar coordinate itself (see [Patterns in use](#patterns-in-use)).

## Responsibilities

| Type | Path | Duty |
|---|---|---|
| `SpriteData` | `CasaEngine/Framework/Assets/Sprites/SpriteData.cs` | The loaded `.sprite`: sheet id, rectangle in the sheet, hotspot (`Origin`), PSX mode, sockets, collision shapes. Reads the JSON. |
| `Sprite` | `CasaEngine/Framework/Assets/Sprites/Sprite.cs` | A `SpriteData` plus a hold on its sheet `Texture`. Whoever creates it disposes it. |
| `Collision2d`, `Socket` | `CasaEngine/Framework/Assets/Sprites/Collision2d.cs`, `CasaEngine/Framework/Assets/Sprites/Socket.cs` | Authoring volume (pose, shape, collision profile name, tag) and named point of a sprite. The volume has a `Rotation` that nothing applies (see [Data flows](#data-flows), Collisions). |
| `SpriteDataBoundsCalculator` | `CasaEngine/Framework/Assets/Sprites/SpriteDataBoundsCalculator.cs` | Local bounds and visual centre of a sprite; used by the bounding box of the components and by the editor thumbnails. |
| `SpritePsxSemiTransparency` | `CasaEngine/Framework/Assets/Sprites/SpritePsxSemiTransparency.cs` | Enum `None`, `Mode0` to `Mode3`. |
| `StaticSpriteComponent` | `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs` | The sprite of an entity: resolves the asset, holds it, moves and tints over time, builds the physics bodies, submits the draw. |
| `SpriteCollisionHelper` | `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs` | Creates the ghost body of a `Collision2d` and places it; debug colours. |
| `DepthSortable2DComponent` | `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs` | Builds the `RenderSortKey2D` of an entity. Optional. |
| `SpriteRendererComponent` | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs` | The queue of quads, the sort, the vertex upload and the draw loop. Implements `IViewFlushableRenderer`. |
| `Renderer2DComponent` | `CasaEngine/Framework/Application/Components/Renderer2DComponent.cs` | A `SpriteBatch` queue of sprites, texts and lines drawn on the screen (see [Update and render order](#update-and-render-order)). |
| `RenderSortKey2D`, `RenderPass2D`, `DepthSortMode2D` | `CasaEngine/Framework/Rendering/Depth/` | The lexicographic key, the pass values, the way the sort coordinate is computed. |
| `SpriteBlendMode` | `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs` | `Opaque`, `AlphaBlend`, `Additive`, `Subtractive`. |
| `RenderPassDepthOffset` | `CasaEngine/Framework/Rendering/Depth/RenderPassDepthOffset.cs` | Folds a `RenderPass2D` into a Z offset. Used only by `TileMapComponent`. |
| `Line2dRenderer`, `Line2d` | `CasaEngine/Framework/Rendering/Draw2D/` | `Line2dRenderer` draws a line with a stretched 1x1 texture through a `SpriteBatch`; used only by `Renderer2DComponent`. `Line2d` has private fields and no user. |
| `ScreenTexelGrid` | `CasaEngine/Framework/Rendering/ScreenTexelGrid.cs` | Computes the screen grid of a snapped sprite. |
| Shaders | `CasaEngine/Content/Shaders/` | `SpriteBatch.fx` (plain), `PsxQuad.fx` (free quad), `ScreenTexelSprite.fx` (texel snap). |
| `SpriteAssetInspectorPanel` | `CasaEngine.Editor/Controls/` | The sprite document: Inspector rows, load, save, history, cache in the asset manager. |
| `SpritePreviewViewport` | `CasaEngine.Editor/Controls/` | The view of the document in a `WorldViewportPanel`, with the two overlay toggles. |
| `EditorSpritePreviewComponent` | `CasaEngine.Editor/Runtime/` | Draws one `SpriteData` in a preview world. |
| `EditorSpriteOverlayRenderer` | `CasaEngine.Editor/Runtime/Overlays/` | Draws hotspot and collision shapes over the view. |
| `SpriteSceneThumbnailRenderer` | `CasaEngine.Editor/ContentBrowser/Services/` | Renders the content browser thumbnail of a `.sprite` in an offscreen view. |

`Renderer2DComponent` and `Rendering/Draw2D/` are filed under the sprites by the audit; the review judges them misplaced (section 5 of the review). Their real use is described in [Update and render order](#update-and-render-order).

## Entry points

Loading:

- `AssetLoaderRegistry.RegisterLoaders` registers `AssetLoader<SpriteData>` (`CasaEngine/Framework/Assets/AssetLoaderRegistry.cs`).
- `AssetContentManager.Acquire<SpriteData>(id)` gives a counted hold on the shared instance. `Sprite.Create(spriteData, assetContentManager)` then acquires the sheet `Texture` and loads it.
- `StaticSpriteComponent.Load(JObject)` reads the component keys; `InitializeWithWorld` resolves the sprite (by `SpriteAssetId` when the catalog knows it, else by catalog name); the `SpriteAssetId` setter and `TryLoadSpriteData(name)` are the public ways to change it (ADR-0524).

Drawing:

- The renderer is created in `CasaEngineGame` (`new SpriteRendererComponent(this)`) and is the fourth entry of the `IViewFlushableRenderer` list given to `RenderPipeline`.
- `SpriteRendererComponent.DrawSprite` is a family of overloads. They differ by the way the sprite is placed (position, rotation and scale, or a world matrix), the way it is ordered (a `RenderSortKey2D`, or the Z with a `drawOrder`), and the extras (`SpriteBlendMode`, `translucent`, `colorScale`, scissor, PSX mode, `ignoresDepth`, screen texel owner). All of them end in one private `DrawSprite(Texture2D, ...)` that fills a `SpriteDisplayData`.
- Other entries: `DrawPsxQuad` (four free corners), `DrawStaticBatch` (a prepared vertex buffer, used by the tile map; it draws at once, nothing is queued), `Flush` (called by the view pipeline, and directly by `TileMapSurfaceComponent` and `ScreenEffectComponent`).

Editor:

- `GameEditor` registers an `AssetDocumentRoute` for `Constants.FileNameExtensions.Sprite` (`.sprite`) that calls `TryOpenSpriteAsset`, which loads the file with `SpriteAssetInspectorPanel.TryLoadAsset` and docks a panel.
- `ContentBrowserPanel` creates `SpriteSceneThumbnailRenderer`.

## Lifecycles

`SpriteRendererComponent`:

1. The constructor adds the component to `Game.Components`, sets its update and draw orders to `ComponentUpdateOrder.Line3dComponent` and `ComponentDrawOrder.Line3dComponent`, and builds two depth-stencil state objects and one blend state object (the rasterizer states are the MonoGame stock ones). It does not override `Draw(GameTime)`: it draws only inside `Flush`.
2. `LoadContent` creates a `VertexBuffer` of `NbSprites * 4` (40 000) vertices and an `IndexBuffer` of six indices `{0, 1, 2, 0, 2, 3}`, loads `SpriteBatch.fx` through `Game.Content` and keeps a clone of it (`LoadEffect`), and gets the `Line3dRendererComponent`.
3. Per view and per frame: the callers add entries during `World.Draw` (`ScreenEffectComponent` adds its `BelowUI` overlay during its `Update`); `Flush` sorts, uploads and draws them, then `Clear` empties the queue. `Flush` is called by the view pipeline, and also directly by `TileMapSurfaceComponent` and `ScreenEffectComponent` (see [Update and render order](#update-and-render-order)). `DrawStaticBatch` queues nothing.
4. The `PsxQuad` and `ScreenTexelSprite` effects are loaded on the first entry that needs them (`GetPsxQuadEffect`, `GetScreenTexelEffect`), inside the draw loop.
5. `TryReloadBuiltInShader` swaps the `SpriteBatch` effect (shader hot reload) and disposes the one it replaces, its own clone or the effect of the previous reload; the effect the content manager holds stays alive.
6. `Dispose` removes the component from the game (see [Memory and ownership](#memory-and-ownership)).

`StaticSpriteComponent`:

1. `Load` reads the keys and keeps the sprite name as pending (`PendingSpriteDataName`), because the world is not known yet.
2. `InitializeWithWorld` removes the bodies left by a previous entry (ADR-0250), takes the renderer, the `DepthSortable2DComponent` of the entity and the physics world, then either rebuilds the bodies if a sprite is already held, or resolves the sprite. The `DepthSortable2DComponent` is looked up only here.
3. `LoadSpriteData` acquires the new `SpriteData`, creates the new `Sprite`, and only then releases the previous ones, so a sprite that fails to load leaves the current one in place. It then rebuilds the bodies.
4. `OnEnable` builds the bodies and `OnDisable` removes them (ADR-0257). `AddCollisions` does nothing if the bodies exist (ADR-0250).
5. `Update(elapsedTime)` advances a move and a tint in progress, then places every body with `SpriteCollisionHelper.UpdateBodyTransformation`.
6. `Draw` calls `Submit`, which queues the sprite (see [Update and render order](#update-and-render-order)).
7. `Detach` removes the bodies and calls `ReleaseSpriteAssetHandles`, which disposes the `Sprite` and the `SpriteData` hold.
8. `ReloadSpriteAsset(id, spriteData)` replaces the data in place for the editor hot reload (see [Data flows](#data-flows)).

Editor document: `TryOpenSpriteAsset` creates a `SpriteAssetInspectorPanel` per sprite (panel id from the asset id) and calls `LoadAsset`. The panel creates its `SpritePreviewViewport` on `CreateDocumentContent`. `SpritePreviewViewport` builds a `PreviewWorldDriver` world named `SpritePreviewWorld` with one entity whose root component is an `EditorSpritePreviewComponent`, and disposes the viewport, the overlay and the world in `Dispose`. `SpriteSceneThumbnailRenderer` keeps one preview world and one offscreen view for all its thumbnails and processes one request at a time.

## Update and render order

**Submission.** `World.Draw(frame)` sets `CurrentRenderFrame`, queries the world index with the frustum, and calls `Entity.Draw` on each visible entity. `Entity.Draw` skips an entity that is not active in the world or hidden in the hierarchy, then calls `RootComponent.Draw`, the drawable components and the children. The order of the entities is the order of the index query; nothing in the sprite code fixes it (ADR-0131 states that it depends on the index cells).

**Flush order.** `CasaEngineGame` gives `RenderPipeline` this renderer list, and `DefaultViewPipeline.FlushRenderers` flushes it in this order for each view, after `World.Draw`:

1. `ViewBackgroundRendererComponent`
2. `StaticMeshRendererComponent`
3. `SkinnedMeshRendererComponent`
4. `SpriteRendererComponent`, with the transparent mesh queue drawn after its opaque entries, in one order with its translucent ones
5. `ParticleRendererComponent`
6. `Line3dRendererComponent`
7. `LensFlareRendererComponent`
8. `Renderer2DComponent`

The sprites queued during `World.Draw` are therefore drawn after the opaque meshes of the view. When the view has transparent meshes or particles, the sorted queue is cut once: `FlushOpaque` draws the entries up to the last opaque one that precedes the first entry that ignores depth, the transparent meshes and the particle effects ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)) are drawn, merged with the translucent entries that follow (`GetSharedRunEnd`, `IsDrawnBefore`, `FlushRun`), then `FlushFrom` draws the rest and clears the queue ([ADR-0570](../decisions/0570-opaque-sprites-are-drawn-before-translucent-meshes.md), [ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)). The cut (`_opaqueEntryEnd`) is found while the vertices are written; the queue is not reordered. A blended entry that is not `Translucent` stays on its side of the cut, so it is drawn before the transparent meshes when an opaque entry follows it.

Three paths do not follow this order:

- `TileMapSurfaceComponent` calls `SpriteRendererComponent.Flush` itself after `TileMapComponent.DrawTileMap`, on its offscreen surface. Its comment says the flush paints the dynamic tiles and empties the sprite queues.
- `ScreenEffectComponent`, in the `AboveUI` layer, submits its overlay with `DrawSprite` and calls `Flush` at once in its post-UI `Draw(GraphicsDevice, RenderView, in RenderFrame)`, after the interface of the view; in the `BelowUI` layer it submits the overlay during its `Update` and the view pipeline flushes it in the order above (the comment of `SpriteRendererComponent.Flush` names this post-UI hook). `Flush` draws the whole queue, not only the overlay.
- `DrawStaticBatch` draws its vertex buffer inside the call, with `DrawIndexedPrimitives`, and adds nothing to the queue. `TileMapComponent.TryDrawStaticChunkBatch` calls it during `TileMapComponent.Draw`, that is during `World.Draw`, so the static chunks are drawn before any renderer of the list above is flushed.

**Inside `SpriteRendererComponent.Flush`.** It saves four device states (depth-stencil, rasterizer, sampler 0, blend), sorts the queue with `List<T>.Sort` and `CompareSpriteDisplayData`, writes four vertices per entry, uploads them, runs the draw loop, restores the four states and clears the queue. The scissor rectangle is saved and restored by the draw loop itself. The loop does one `DrawIndexedPrimitives` per entry, at vertex offset `index * 4`, and applies the effect passes for each one. The loop changes the device state per contiguous run of entries that share a value, and never reorders for state:

| State | Value per entry | Set |
|---|---|---|
| Blend | `SpriteBlendMode` through `GetBlendState` (`AlphaBlend` is `BlendState.NonPremultiplied`; `Additive` and `Subtractive` are two cached static states; `Opaque` is the component's own state) | on a change of mode |
| Depth | `IgnoresDepth` gives `DepthStencilState.None`; `Translucent` gives the no-write state (test only); otherwise test and write with `LessEqual` | on a change of either flag |
| Cull | `NoCull` (free quads) gives `CullNone`, otherwise `CullCounterClockwise` | on a change |
| Alpha window | `AlphaMin`, `AlphaMax` posed on the effect | on a change on the plain path; `DrawScreenTexelEntry` and `DrawPsxQuadEntry` pose it for every entry |
| Effect | `ScreenTexelOwner` with a screen grid selects `ScreenTexelSprite.fx`; `PsxQuad` selects `PsxQuad.fx`; otherwise `SpriteBatch.fx` | per entry |

An entry that repeats (`LayerSprite.fx`, [ADR-0612](../decisions/0612-a-parallax-layer-component-moves-the-sprite-of-its-entity-for-each-view.md)) is one quad that covers what the view sees of the plane of the sprite. The shader brings each pixel back into one cell, rejects what is outside the image and reads the texel inside the rectangle of the image. `StaticSpriteComponent` computes the quad when it submits, from the volume of the view cut by its plane (`CasaEngine/Framework/Rendering/ParallaxLayers/`), and submits nothing when they do not meet. The entry is sorted from the place of the sprite, not from the centre of the quad. A layer that does not repeat is an ordinary entry with a moved matrix.

An entry whose owner asked for the screen texel snap but has no screen grid is drawn on the plain path after one warning per owner (`WarnNoScreenGrid`).

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the average, additive and subtractive semi-transparency blends of the PSX GPU, used as the three non-opaque `SpriteBlendMode` values). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S15-P4.

The review notes that these modes are also generic: only their naming ties them to the PSX.

**Sort order.** The comparator (`SpriteRendererComponent.CompareSpriteDisplayData`) orders two entries as follows:

```mermaid
flowchart TD
    start["Compare two queued entries"] --> keyed{"Do the RenderSortKey2D values differ? An entry without key counts as RenderSortKey2D.Default"}
    keyed -- yes --> keycmp["Smaller key first"]
    keyed -- no --> transl{"Do the Translucent flags differ?"}
    transl -- yes --> translcmp["The non translucent entry first"]
    transl -- no --> both{"Are both translucent?"}
    both -- yes --> prio["Smaller DrawOrder first, then smaller ViewDepth (the farthest in the view)"]
    both -- no --> zorder["Larger world Z first, then smaller DrawOrder"]
    prio -- equal --> sub["Earlier Submission first"]
    zorder -- equal --> sub
```

`RenderSortKey2D.CompareTo` is lexicographic over seven integers: `RenderPass`, `SortingLayer`, `OrderInLayer`, `Elevation`, `SortCoordinate`, `LocalSortOffset`, `StableId`. `RenderPass2D` values are `Background` 0, `Ground` 100, `GroundDetails` 200, `YSortedWorld` 300, `Foreground` 400, `Effects` 500, `ScreenEffects` 750, `UI` 1000. `RenderSortKey2D.Default` is `YSortedWorld` with six zeros.

`StaticSpriteComponent.Submit` picks the branch: with a `DepthSortable2DComponent` it passes `BuildSortKey(Position, Owner.World.CurrentRenderFrame)`; without one it passes the world transform and `DrawOrder`, and the entry has no key. `Translucent` is passed on both branches; without a key, a `BlendMode` other than `Opaque` sets it too. `ViewDepth` is computed for the translucent entries just before the sort (`ComputeViewDepths`), from the matrix they are drawn with. `DepthSortable2DComponent` computes `SortCoordinate` from the sort anchor by `DepthSortMode2D`: `None` gives 0, `TopDownYDown` and `TopDownYUp` round `±Y × 100`, `IsometricAxis` rounds `(X − Y) × 100`, `ScreenProjected` projects the anchor with the frame (`−Y` when there is no frame). `StableId` is the `StableId` property or an FNV-1a hash of the entity id taken in `Attach`.

The depth buffer is not the order: the sorted draw is a painter's order, and entries that test depth use `LessEqual`, so entries of equal Z pass over each other in the sorted order (a comment of `Draw` says the sorted participants share a coplanar Z).

The order is only partly fixed by the data:

- The comparator is a total order within a frame, for any mix of entries with and without a key ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md), which fixes D22 and D29 of [the review](../audits/retrodoc-review-sprites.md)): `List<T>.Sort` is not stable, but the last comparison on `Submission` leaves no tie. `CompareTo` also gives a place to a position that is not a number.
- From one frame to the next, the submission rank can change when entities are added or removed (it follows their places in the spatial index of the world, [ADR-0574](../decisions/0574-the-world-sorts-its-entities-in-a-flat-array-tested-with-simd.md)), so two entries equal on every other criterion can swap.

**`Renderer2DComponent`.** It is not a world renderer. It is flushed by `Flush` (depth test on) in the list order above, or, in a view that renders through the linear HDR target with a pipeline that implements `IScenePhaseViewPipeline` (`CasaEngine/Framework/Rendering/IScenePhaseViewPipeline.cs`) and has `SupportsScenePhase` true (`DefaultViewPipeline`, `SkyBackgroundViewPipeline` in `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs` over such a pipeline), it is skipped there and flushed by `RenderPipeline.FlushPostTonemapRenderers` with `FlushPostTonemap` (depth test off), after the tone curve and before the interface (ADR-0107). A view whose pipeline is not such a pipeline, as the editor `OverlayViewPipeline`, goes through `RenderView`, which flushes the list in order (`RenderPipeline` logs one warning per pipeline type). Its queue holds sprites, texts and lines, drawn in one `SpriteBatch.Begin` and `End` with the settings of `GameSettings.GraphicsSettings`; the order inside the batch is the `SpriteBatch` sort mode, with `ZOrder` as layer depth. It overrides `Draw(GameTime)` as a fallback that calls `Flush(default)`. In the code read, its sprite overloads have no caller; the users found are `NavigationDebugDraw2D` (`DrawRectangle`, `DrawLine`), `CasaEngine.Demos/Demos/ColorPipelineDemo.cs` (`DrawText`) and demos that take its `SpriteBatch` property. See [the review](../audits/retrodoc-review-sprites.md) (X4).

`Renderer2DComponent.FlushQueues` saves the depth-stencil, rasterizer, blend and sampler 0 states before it draws and puts them back after the `SpriteBatch`, as `SpriteRendererComponent.Flush` does.

## Data flows

From the file to the pixel:

```mermaid
flowchart TD
    file[".sprite file in the project"] --> loader["AssetLoader of SpriteData calls SpriteData.Load"]
    loader --> acquire["AssetContentManager.Acquire of SpriteData, one shared instance per id"]
    acquire --> create["Sprite.Create acquires the sheet Texture and loads it"]
    create --> submit["StaticSpriteComponent.Draw then Submit"]
    submit --> queue["SpriteRendererComponent.DrawSprite adds a SpriteDisplayData to the queue"]
    queue --> flush["RenderPipeline flushes SpriteRendererComponent.Flush for the view"]
    flush --> fill["FillVertices sorts the queue and writes four vertices per entry"]
    fill --> loop["Draw loop sets blend, depth and cull per run, then one DrawIndexedPrimitives per entry"]
    loop --> fx["SpriteBatch.fx, PsxQuad.fx or ScreenTexelSprite.fx"]
```

Steps and symbols:

1. `AssetLoader<SpriteData>.LoadAsset` reads the file text, parses it and calls `SpriteData.Load` (`CasaEngine/Framework/Assets/AssetLoader.cs`). `AssetContentManager.LoadNew` then copies the catalog id, name and file name into the instance.
2. `Sprite.Create` acquires `SpriteSheetAssetId` as a `Texture` and calls `Texture.Load`; `Sprite.Texture.Resource` is the `Texture2D`.
3. `StaticSpriteComponent.Submit` calls the world-transform overload of `DrawSprite` with `WorldMatrixWithScale`, colour, `ColorScale`, `BlendMode` and either a key or the draw order (ADR-0151).
4. The private `DrawSprite(Texture2D, ...)` computes four texture corners from the source rectangle, flips them for `SpriteEffects`, builds the quad matrix from the size, the origin and the Z, multiplies it by the world transform, and adds the entry. A sprite quad is a unit square scaled by the matrix; the vertex positions in the entry are the same four unit-square corners for every sprite.
5. `Flush` sorts and uploads; the effect gets `ViewProj` once, then `Texture`, `Color`, `World` per entry. `Color` is the entry colour with its red, green and blue scaled by `ColorScale` (`ToShaderColor`); `ColorScale` is checked to be from 0 to 2 (`ValidateColorScale`).
6. `SpriteBatch.fx` samples the texel, discards it outside the alpha window, multiplies it by `Color`, discards the product when its alpha is `<= 0.01`, and returns it through `DecodeColor4`. That function comes from `ColorPipeline.fxh`, which was not read for this document; the renderer poses `ColorPipelineIsLinear` on each effect at every flush from `RenderFrame.Environment.LinearColorActive` (ADR-0106).

**Two entries per PSX sprite.** A sprite or a raw texture drawn with a `SpritePsxSemiTransparency` other than `None` is queued as two entries with the same key and Z: the opaque texels (raw alpha in `(0.75 ; 1]`) with the opaque blend state, then the texels flagged STP (raw alpha in `(0.25 ; 0.75]`) with the blend state of the mode (`GetPsxBlendMode`: `Mode0` average, `Mode2` subtractive, `Mode1` and `Mode3` additive). `Mode3` replaces the colour of the second entry with `(64, 64, 64)`. The alpha window is tested in the pixel shader on the sampled alpha, with the point sampling the renderer sets. The mode is read from the `psx_semi_transparency` key of the `.sprite`. The same split is written in three places: `DrawSprite(Sprite, ..., SpritePsxSemiTransparency)`, `DrawPsxQuadCore`, and the internal `DrawSprite(Texture2D, ..., SpritePsxSemiTransparency)`. See [the review](../audits/retrodoc-review-sprites.md) (X7).

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the four semi-transparency rates ABR 0 to 3, applied to the texels flagged STP and stored at alpha 128). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S15-P1.

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (mode 3 draws the front colour at a quarter, with no tint per entity). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S15-P2.

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the per-texel semi-transparency of the background layers of the original, through the internal raw-texture overload used by the layers). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S15-P5.

`StaticSpriteComponent` does not use this path: `Submit` passes no PSX mode, so a `.sprite` that carries `psx_semi_transparency` is drawn by a `StaticSpriteComponent` on the plain path. Whether this is intended is an open question of the review (D11). The entries that use the PSX modes are those of the animated sprite, the background layers and the effect quads.

**Free quads.** `DrawPsxQuad` queues a quad of four free corners (top-left, top-right, bottom-left, bottom-right of the texture window) with the `PsxQuad` flag and `NoCull`. `QueuePsxQuad` stores the corners in the vertex slots so that the shared index buffer draws the triangles along the top-right to bottom-left diagonal, shifts the texture coordinates by `PsxQuadTexelShift` (half a texel plus 1/4096), and centres the quad on the mean of its corners. `PosePsxQuadFrame` gives `PsxQuad.fx` the view-projection, a half-pixel offset and the factor `Scale` read from the projection and the viewport width. The pixel shader chooses the texel itself with `floor`, and reads at the texel centre, so the sampler does not decide.

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free textured quad `POLY_FT4` of the PS1, its top-left coverage rule and its texel rule `floor(u + 1/2)`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S15-P3.

**Screen texel snap.** When `StaticSpriteComponent.ScreenTexelSnap` is set, `Submit` passes the component as `screenTexelOwner`. At draw time `TryComputeScreenGrid` calls `ScreenTexelGrid.TryCompute` (along the component chain and the camera when the owner is a `SceneComponent`), and `DrawScreenTexelEntry` gives `ScreenTexelSprite.fx` the grid origin and texel size; the shader chooses the texel from the pixel centre with `floor(... + 1/4096)` and reads it with `tex2Dlod`. The mechanism is described by ADR-0301.

**Collisions.** The `collisions` of a `SpriteData` become ghost bodies: `SpriteCollisionHelper.CreateCollisionBody` lowers the shape with `physicsWorld.SpacePolicy.Lower` and creates the body with the profile of `Collision2d.ProfileName` (the `Trigger` profile when it is empty); `StaticSpriteComponent` places it where the sprite is drawn: the centre of the volume, `LocalPosition − origin + half size` on X and its opposite on Y (the half size of the rectangle, or the radius for a circle, which is placed by its bounding square), goes through `WorldMatrixWithScale`, and the body takes the `Orientation` of the sprite without scale, with or without a spatial parent ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)); under a mirroring parent it takes the axes of the drawn matrix, and a sprite that has lacked a size reshapes its bodies when its local scale changes ([ADR-0458](../decisions/0458-bodies-and-images-under-a-mirror-or-no-size.md)). The public world-axis overload of `UpdateBodyTransformation` still applies `position + centre × scale` without turning the centre; no engine component calls it. The debug draw of the same volumes is written again in `SpriteRendererComponent.DrawCollision`, `Renderer2DComponent.DrawCollision` and `EditorSpriteOverlayRenderer`; the placement formula is therefore computed in four places. For a sprite drawn by its world matrix, `SpriteRendererComponent.DrawCollisions` draws the box of the body, turned and mirrored with the sprite; its size takes the scale of the parents, which the body does not. The other debug outlines (`DrawCollision` by position and scale, `Renderer2DComponent`, the overlay of the editor) stay where the sprite is drawn without turning with it. See [the review](../audits/retrodoc-review-sprites.md) (X3).

The `orientation` of a volume (`Collision2d.Rotation`) is read by `Collision2d.Load`, written by `EditorEntityJsonSerializer.SaveCollision2d` and edited by the inspector row `Collision Rotation` (-360 to 360). It turns a rectangle volume around its centre, in degrees, clockwise on the image ([ADR-0443](../decisions/0443-a-rectangle-collision-volume-turns-around-its-centre.md)): `UpdateBodyTransformation` adds it to the body it places (`TryGetTurnedBox`), and the overlay and the two `DrawCollision` methods draw the corners of `Collision2d.GetRectangleCorners`. When a new angle changes the size of a body (uneven scale), `StaticSpriteComponent.Update` gives it another shape in place (`PhysicsBody.Reshape`, internal), so its contacts are kept. A circle volume ignores it.

The overlay of the editor places a circle and a rectangle as `UpdateBodyTransformation` does: the centre of a circle is `LocalPosition − origin + radius` (`EditorSpriteOverlayRenderer.GetCircleCenter`).

The runtime debug draw (`SpriteRendererComponent.DrawCollision`, `Renderer2DComponent.DrawCollision`) draws rectangles only: the `Circle`, `Line`, `Polygone` and `Compound` cases are empty. See [the review](../audits/retrodoc-review-sprites.md) (D8).

**Editor edit, save and hot reload:**

```mermaid
flowchart TD
    edit["Inspector edit, SpriteAssetInspectorPanel.ApplyChange"] --> hist["DocumentInspectorHistory records the change"]
    hist --> refresh["RefreshPreviewState, CacheLoadedSpriteAsset then SpritePreviewViewport.LoadAsset"]
    save["TrySaveLoadedAsset"] --> writer["EditorAssetWriterService.SaveAsset"]
    writer --> json["EditorAssetJsonSerializer.SaveSpriteData fills a JObject"]
    json --> file["EditorAssetWriterService.SaveDocument writes the file"]
    file --> evt["AssetSaved event"]
    evt --> handler["GameEditor.HandleSavedSpriteAsset"]
    handler --> reload["CasaEngineGame.ReloadSpriteAsset"]
    reload --> comps["ReloadSpriteAsset on StaticSpriteComponent and AnimatedSpriteComponent, then InvalidateAllViews"]
```

- Every change goes through `ApplyChange` and `DocumentInspectorHistory` (undo and redo restore a snapshot made with `TrySerializeAsset`, replacing the `SpriteData` instance, `RestoreSnapshot`). After each change `RefreshPreviewState` puts the edited instance in the `AssetContentManager` with `Replace` (`CacheLoadedSpriteAsset`) and reloads the preview, so unsaved edits are visible to the manager.
- `HandleSavedSpriteAsset` also refreshes the open sprite panels, the animation 2D preview panels and the thumbnail of the file. `CasaEngineGame.ReloadSpriteAsset` takes the saved instance (or a `LoadCopy` of the file), replaces it in the manager (`CacheSpriteAssetForHotReload`), calls `ReloadSpriteAsset` on every static and animated sprite component of the current world and of the worlds of the views (`RefreshLoadedSprites`), and invalidates all views.

## Memory and ownership

| Object | Created by | Held by | Released by |
|---|---|---|---|
| `SpriteData` | `AssetContentManager` (loader) | A counted `AssetHandle<SpriteData>` in `StaticSpriteComponent` (ADR-0036, ADR-0037); after `ReloadSpriteAsset` the component holds the instance it was given and has no counted hold on it | `ReleaseSpriteAssetHandles` (`Detach`, a reload through `LoadSpriteData`); `ReloadSpriteAsset` disposes the handle and sets it to `null` |
| `Sprite` | `Sprite.Create`, by the component that uses it | That component | Its creator, by `Dispose`, which gives back the hold on the sheet texture |
| Sheet `Texture` and its `Texture2D` | The asset manager | A hold in each `Sprite`; the `Texture` holds its `Texture2D` through a handle | Freed by `CollectUnreferenced` once nobody holds it |
| Collision bodies | `SpriteCollisionHelper.CreateCollisionBody` | `_collisionObjects` in `StaticSpriteComponent` | `RemoveCollisions`, which removes the body and disposes it |
| Queue entries | `SpriteRendererComponent` | `_spriteDatas`; recycled in `_freeSpriteDatas` | Cleared after each `Flush` |
| Vertex and index buffers, effects, state objects | `SpriteRendererComponent` | Fields of the component | Not disposed (see below) |

Buffers and pools of the renderer:

- `_spriteDatas` (list) and `_freeSpriteDatas` (stack) are created with room for 10 000 entries, and `_vertices` for 40 000 vertices. `FillVertices` grows `_vertices` to the larger of the needed size and twice its length; `UpdateBuffer` creates a new `VertexBuffer` when the array is larger than the buffer. The queue itself has no cap.
- The pool holds `SpriteDisplayData` structs by value: `Pop` returns a copy, every field is assigned again by the callers, and the stack keeps what the entries referenced.
- `DrawStaticBatch` uses the vertex and index buffers of the caller and restores the device state in a `finally`; it sets the vertex buffer to `null` instead of restoring the previous one. See [the review](../audits/retrodoc-review-sprites.md) (D23).

Where the code does not follow the ownership rule or the reuse it describes:

- `EditorSpritePreviewComponent` disposes its `Sprite` before it builds a new one and in `Detach`, so the preview holds one sheet texture at a time and none once detached.
- `SpriteRendererComponent` keeps the textures and owners of past entries in `_freeSpriteDatas`, and `_screenTexelWarnedOwners` is only added to and never emptied. See [the review](../audits/retrodoc-review-sprites.md) (D12).
- `SpriteRendererComponent.Dispose` only removes the component from the game: the vertex and index buffers, the three depth and blend state objects and the effects are not disposed; `Line2dRenderer` creates a 1x1 texture and has no disposal. See [the review](../audits/retrodoc-review-sprites.md) (D15).
- `SpriteRendererComponent.TryReloadBuiltInShader` calls `Dispose` on the current `_effect`, which `LoadContent` loaded through `Game.Content`, then keeps the effect it receives. See [the review](../audits/retrodoc-review-sprites.md) (D30).
- `AdditiveBlendState` and `SubtractiveBlendState` are `static` fields shared by every renderer instance. Whether MonoGame accepts one state object on several devices was not checked. See [the review](../audits/retrodoc-review-sprites.md) (D14).
- `QueuePsxQuad` does not assign `QuadMatrix`, although its comment says every field is assigned; the field is read only for entries that have an owner, and quad entries have none. See [the review](../audits/retrodoc-review-sprites.md) (D13).
- `StaticSpriteComponent.ReloadSpriteAsset` disposes `_spriteDataHandle`, sets it to `null` and keeps the instance it receives in `_spriteData`: the component has no counted hold on that instance afterwards. Its comment gives the reason for the release: not to keep pinning a stale instance the manager may have replaced. See [the review](../audits/retrodoc-review-sprites.md) (D28).
- `StaticSpriteComponent.ReloadSpriteAsset` matches a sprite by id and also by name; when the component has no asset manager it replaces `_spriteData` but keeps the old `_sprite`, and the draw uses `_sprite`. See [the review](../audits/retrodoc-review-sprites.md) (D18).
- The thumbnail renderer and the inspector both call `AssetContentManager.Replace` for the sprite they load: a thumbnail loads the file again and replaces the instance held by the manager, including the instance of a document being edited. `Replace` does not dispose the old instance. See [the review](../audits/retrodoc-review-sprites.md) (D17).

## Threading

No threading found in the sprite files read. `rg` for `Thread`, `Task`, `async`, `Interlocked`, `Concurrent`, `Parallel` and `lock` in `Framework/Assets/Sprites/`, the two renderer components, `StaticSpriteComponent`, `DepthSortable2DComponent`, `SpriteCollisionHelper`, `ScreenTexelGrid`, `EditorAssetWriterService` and the five editor sprite files returned nothing, except `lock (this)` around `Game.RemoveGameComponent` in `Dispose` of `SpriteRendererComponent` and `Renderer2DComponent`. The renderer state (queue, pool, effect parameters) is used by the thread that draws; which thread that is was not traced. The editor thumbnails are processed by requests across frames (pending queue, active request, `RenderStats.RenderedThisFrame`), not by a worker.

## Events

The runtime sprite types declare no event. The one delegate is `SpriteRendererComponent.AlphaWindowWriter`, an `internal` test seam that receives the alpha window instead of the effect parameter.

Editor side:

| Event or callback | Declared in | Raised by | Subscribed by |
|---|---|---|---|
| `EditorAssetWriterService.AssetSaved` (static event) | `CasaEngine.EditorServices/EditorAssetWriterService.cs` | `SaveDocument`, after the file is written | `GameEditor.OnEditorAssetSaved` (subscribed and unsubscribed in `GameEditor`), which routes `.sprite` files to `HandleSavedSpriteAsset` |
| `SpriteAssetInspectorPanel.DirtyStateChanged` | `SpriteAssetInspectorPanel.cs` | The panel when the dirty flag changes | `GameEditor.OnSpriteInspectorDirtyStateChanged`, subscribed in `TryOpenSpriteAsset` |
| `OnCheckStateChanged` of the two toolbar check boxes | MGUI | The check box | `SpritePreviewViewport.CreateCheckBox` |

The frame data does not travel by event: `World.Draw` stores `CurrentRenderFrame`, and components read it in `Submit`.

## Serialization

A `.sprite` is a JSON object. Keys read by `SpriteData.Load` (and written by `EditorAssetJsonSerializer.SaveSpriteData`):

| Key | Content | Note |
|---|---|---|
| `id`, `name` | `ObjectBase` fields | Read by `ObjectBase.Load`, written by `SaveObjectBase` |
| `sprite_sheet_asset_id` | Guid of the sheet `Texture` asset | |
| `location` | `x`, `y`, `w`, `h`: the rectangle in the sheet | |
| `hotspot` | `x`, `y`: the origin, in texels from the rectangle corner | |
| `psx_semi_transparency` | Name of a `SpritePsxSemiTransparency` value | Written only when the mode is not `None`; an unknown name is logged and read as `None` |
| `collisions` | Array of `Collision2d` | Each: `location` (x, y), `orientation` (degrees, turns a rectangle volume: see [Data flows](#data-flows)), `collision_profile`, `tag`, then the shape: `shape_type` with `w` and `h` (rectangle), `radius` (circle), `start` and `end` (line) or `isABox` and `points` (polygon); a compound shape is refused at save and at load ([ADR-0534](../decisions/0534-every-collision-shape-is-saved-or-refused.md)) |
| `sockets` | Array of `Socket` | Each: `name`, `position` (x, y) |

Example, the content of `Projects/BufferedResolutionSample/Images/layer-back-plain.sprite` (the points are written on one line here):

```json
{
  "id": "3715d0a7-ecd1-4802-bade-c865f1b1dd9e",
  "name": "layer-back-plain",
  "sprite_sheet_asset_id": "4138a320-9cd6-4f59-8f99-27776a69b574",
  "location": { "x": 0, "y": 0, "w": 64, "h": 64 },
  "hotspot": { "x": 32, "y": 32 },
  "collisions": [],
  "sockets": []
}
```

The loader reads no version number. `FileName`, `AssetId` and `Name` of the loaded instance come from the catalog, not from the file. `SpriteData` has no runtime writer; the saved shape is the one the tooling writes.

The sprite component keys (`spriteDataName`, `color`, `blend_mode`, `draw_order`, `translucent`, `color_scale`, `screen_texel_snap`) are described in [static-sprite-component.md](../engine/static-sprite-component.md) and checked by the spec. `StaticSpriteComponent.Load` throws `InvalidDataException` for a malformed value of these keys; `SaveStaticSpriteComponent` always writes `spriteDataName` (`"null"` when there is no name) and writes the other keys only when they differ from their default. `DepthSortable2DComponent.Load` reads `render_pass`, `sorting_layer`, `order_in_layer`, `elevation`, `sort_anchor` (nested), then `sort_anchor_x` and `sort_anchor_y` (which override the nested value component by component), `local_sort_offset`, `sort_mode` and `stable_id`; the saver writes the nested form only.

Behaviours of the readers that differ between the two components:

- `DepthSortable2DComponent.Load` replaces a value of the wrong type, out of range or an undefined enum name with the default and logs a warning with the key and the value.
- `SpriteData.Load`, `Collision2d.Load` and `Socket.Load` read their required keys with `JsonHelper.ReadRequired` (ADR-0500): a missing or wrong key throws an `InvalidDataException` that names it, and `SpriteData.Load` adds the name of the sprite to the errors of its volumes and sockets. The keys that the shapes read themselves (`ShapeLoader`) are not checked this way, `SpriteData.Load` also checks `name` before `ObjectBase.Load`, which already names a missing `id`. See [the review](../audits/retrodoc-review-sprites.md) (D6).
- `psx_semi_transparency` is parsed with `Enum.TryParse`, which in .NET also accepts a number written as a string. See [the review](../audits/retrodoc-review-sprites.md) (D16).
- The sprite inspector shows four categories (Texture Rectangle, Origin, Sockets, Collisions): `PsxSemiTransparency` and the sheet id cannot be edited there, and the save keeps them. See [the review](../audits/retrodoc-review-sprites.md) (D21).

Spec: [sprite-rendering](../../openspec/specs/sprite-rendering/spec.md).

## Asset pipeline

- A `.sprite` is a catalogued asset: `AssetCatalog` maps an id, a name and a file name (`Get(Guid)`, `Get(string)`, `GetByFileName`). `StaticSpriteComponent` resolves its sprite by name through `AssetCatalog.Get(name)`, then acquires it by id. How the catalog is built is not described here.
- Load: `AssetContentManager.Acquire<SpriteData>` loads once per id and counts holds; `LoadCopy<SpriteData>` reads a fresh uncached copy (used by the hot reload); `Replace` swaps the shared instance without disposing the old one; `CollectUnreferenced` frees the assets nobody holds, at the start of a world change.
- The sheet is a `Texture` asset; its `Texture2D` is a shared image held through a handle (ADR-0037). The import of the image into the project is not part of the sprite system.
- Content shaders: the three `.fx` files are in `CasaEngine/Content/Content.mgcb`; the renderer loads them with `Game.Content.Load<Effect>` (`SpriteBatch` in `LoadContent`; `PsxQuad` and `ScreenTexelSprite` by name on first use).
- Editor: `SpriteAssetInspectorPanel.TryLoadAsset` bypasses the asset manager. It parses the file itself, requires `sprite_sheet_asset_id`, `location` and `hotspot` to be present, calls `SpriteData.Load`, and fills `Name`, `AssetId` and `FileName` from the catalog entry (or sets `AssetId` to the id of the file). It is also the loader of the thumbnails.
- Thumbnails: `SpriteSceneThumbnailRenderer` loads the file, puts it in the manager, shows it in its preview world through a perspective camera framed on `SpriteDataBoundsCalculator.CalculateLocalBounds`, renders to a render target, saves a PNG and crops the transparent border.

## Errors

| Case | What happens |
|---|---|
| Loader failure (`AssetLoader<T>`) | The exception is logged with the file name (`Can't load asset <file>`) and the loader returns `null`; `AssetContentManager.LoadNew` then throws `InvalidOperationException` (`IAssetLoader can't load <file>`). |
| A key is missing in a `.sprite` | `InvalidDataException` that names the sprite and the key (D6); the shape keys (`w`, `h`, `radius`) are not named. Through the runtime loader the file name is in the log; a direct call to `Load` has no file name. |
| Unknown `psx_semi_transparency` name | `Logs.WriteError` with the sprite and the value, read as `None`. |
| Sprite name not in the catalog (`StaticSpriteComponent`) | The component removes its bodies, releases its handles, clears `_spriteData` and throws `InvalidDataException`. |
| Malformed component key | `InvalidDataException` naming the key and the expected form. |
| `DepthSortable2DComponent` key of the wrong type | Default value, with a warning that gives the key and the value. |
| Null or disposed texture in `DrawSprite` or `DrawPsxQuad` | `ArgumentNullException`, or `ArgumentException` (`... is disposed`). |
| `colorScale` outside 0 to 2 or NaN | `ArgumentOutOfRangeException` (`ValidateColorScale`; `StaticSpriteComponent.ColorScale` setter). |
| Sprite asks for the screen texel snap without a screen grid | One warning per owner, then the plain path. |
| Collision shape other than rectangle or circle | `SpriteCollisionHelper.UpdateBodyTransformation` throws `NotSupportedException`. `SpriteRendererComponent.DrawCollision` ignores the shapes it does not draw and throws `ArgumentOutOfRangeException` for an unknown `Shape2dType`. The inspector creates rectangles and circles only. |
| Unknown collision profile name | The body is created on the `Trigger` profile and a warning names the unknown profile, once for each body created (`SpriteCollisionHelper.CreateCollisionBody`). `ResolveProfileId` and `GetDebugColor` give the `Trigger` profile and its color. |
| `SpriteAssetInspectorPanel.TryLoadAsset` fails | Returns `false` for a missing file or a wrong extension without a message; for a missing key among the three it tests, or any exception, it returns `false` and logs a warning with the file and the cause. The thumbnail then fails and a document does not open. |
| `TrySaveLoadedAsset` fails | The exception is logged (`Logs.WriteException`) and its message is returned. The private `SaveLoadedAsset` and `ReloadLoadedAsset` of the panel have no caller, and `SaveLoadedAsset` tests its result the wrong way round. See [the review](../audits/retrodoc-review-sprites.md) (D19). |

## Extension points

Sites where the code takes a new case; none is an interface made for plugins:

- A new `SpriteBlendMode`: add the enum value and a case in `SpriteRendererComponent.GetBlendState`; `StaticSpriteComponent.ReadBlendMode` already enumerates the enum names (`Enum.GetValues`). Other files use the enum and need the same check (`ScreenEffectService`, the layer definitions, the cutscene action data, `CutsceneActionPropertyEditor`).
- A new `RenderPass2D` or `DepthSortMode2D`: add the value, then `DepthSortable2DComponent.ComputeSortCoordinate` (the sort mode) and `RenderPassDepthOffset.DeriveDepthOffset` (the pass, for the tile map). `RenderPassDepthOffset` returns 0 for an unknown pass.
- A new `.sprite` field: `SpriteData.Load`, `EditorAssetJsonSerializer.SaveSpriteData`, and the inspector (`SpriteAssetInspectorPanel.RefreshInspector`). The format has no version key.
- A new draw path in the renderer: a new field in `SpriteDisplayData`, assigned in every entry writer (the pool does not reset entries), and a branch in the `Draw` loop. The two existing alternatives (`PsxQuad`, `ScreenTexelOwner`) are the pattern.
- A new effect for the sprite path: loaded by content name like `PsxQuad`, with its frame parameters posed once in the loop.
- A new caller: use a `DrawSprite` overload from a component of the world, during `Draw`; entries are flushed by the view pipeline, unless the caller flushes itself as `TileMapSurfaceComponent` and `ScreenEffectComponent` do.
- A new editor panel for an asset in the same style: an `AssetDocumentRoute` in `GameEditor`, as for `.sprite`.

## Performance constraints

Hot paths: the private `DrawSprite(Texture2D, ...)` (once per sprite per frame), `CompareSpriteDisplayData`, `FillVertices`, and the loop in `Draw`.

Followed, in the code read:

- No LINQ, no closure and no `foreach` over an allocating type in these paths; the comparison delegate is a cached static (`SpriteDisplayDataComparison`); the loop uses `for`.
- Entries come from a pool of structs, the list, the stack and the vertex array are sized once, and the blend states are cached (`AdditiveBlendState`, `SubtractiveBlendState`, `_blendState`); `AlphaWindow` is a cached `EffectParameter`.
- State changes are made once per run of equal values, never by reordering.
- The screen texel warning formats its string once per owner.
- `Flush` restores the four device states it changes (AGENTS.md §9.4); `Draw` also binds the vertex buffer and the index buffer and `Flush` does not restore them.

Costs and breaks:

- One `DrawIndexedPrimitives` and one pass application per queued entry: nothing is batched by texture or state. A PSX sprite costs two entries.
- `_effect.Parameters["Texture"]`, `["Color"]`, `["World"]` and the equivalent in `DrawScreenTexelEntry` and `DrawPsxQuadEntry` look the parameter up by name for every entry; only `AlphaWindow` of `_effect` is cached. See [the review](../audits/retrodoc-review-sprites.md) (D20).
- The comparator takes its two entries by value, and the draw loop copies each entry out of the list.
- `List<T>.Sort` runs on the whole queue at every flush, once per view.
- The `PsxQuad` and `ScreenTexelSprite` effects are loaded from content inside the draw loop at the first entry that uses them.
- The sprite path of `Renderer2DComponent.FlushQueues` computes `hotspot` wrongly for `FlipVertically`, ignores the rotation and the scissor, and `DrawRectangle` passes the device scissor instead of its parameter; the sprite overloads have no caller outside the class. See [the review](../audits/retrodoc-review-sprites.md) (D9).
- The scissor rectangle is set per entry from the entry; the rasterizer states used are the MonoGame stock `CullCounterClockwise` and `CullNone`. Whether those states enable the scissor test was not verified.

## Patterns in use

- Submit-then-flush queue: components queue entries during `World.Draw`, and the renderer draws them in `IViewFlushableRenderer.Flush` (`SpriteRendererComponent`, `Renderer2DComponent`; `IPostTonemapRenderer` for the second flush).
- Per-run state change in a sorted list (`Draw` in `SpriteRendererComponent`).
- Lexicographic composite key (`RenderSortKey2D`, with `IComparable` and `IEquatable`).
- Struct pool by `Stack<T>` (`_freeSpriteDatas`, and one stack per kind in `Renderer2DComponent`).
- Counted asset handles with creator-disposes ownership (`AssetHandle<T>`, `Sprite`).
- Component copy constructor and `Clone`, JSON `Load(JObject)` on the objects, and a separate tooling serializer (`EditorEntityJsonSerializer`).
- Lazy effect load with `??=` (`GetPsxQuadEffect`, `GetScreenTexelEffect`).
- Test seam as an `internal` delegate (`AlphaWindowWriter`).
- Editor document: panel plus `DocumentInspectorHistory` (snapshot of the serialized asset), a preview world through `PreviewWorldDriver`, the standard `WorldViewportPanel` (ADR-0307).

Duplications found by the review, as facts:

- The additive and subtractive blend state objects are defined in `SpriteRendererComponent` and again, with the same values, in `SkinnedMaterialCoverage` (X1).
- The alpha-window test, the `0.01` rejection and the colour decode are written in the three shaders; only the texel choice differs (X2). `PsxQuad.fx` and `ScreenTexelSprite.fx` both choose the texel in the shader with a 1/4096 margin, by different rules (C1).
- The placement of a sprite collision volume is computed in four places (X3).
- `SpriteRendererComponent` and `Renderer2DComponent` declare the same debug flags and the same entry pool pattern (X4).
- `TileMapComponent.ComputeDynamicSortedTileSortCoordinate` repeats `DepthSortable2DComponent.ComputeSortCoordinate`; for `DepthSortMode2D.None` the first returns `−Y × 100` and the second 0 (X5).
- The preview scene creation and the manager caching are written in `SpritePreviewViewport` / `SpriteAssetInspectorPanel` and in `SpriteSceneThumbnailRenderer` (X6).
- The two-entry PSX split is written in three places (X7, above).

See [the review](../audits/retrodoc-review-sprites.md) for each.

Why: the code shows how these paths work; it does not state why they are duplicated. No intent is recorded here.

## Related ADRs

- [ADR-0033](../decisions/0033-screen-effect-above-ui-layer.md): the screen effect above the UI (the `RenderPass2D.ScreenEffects` value).
- [ADR-0034](../decisions/0034-screen-effect-alpha-and-depthless-veil.md): screen effect alpha and a veil that ignores depth (`IgnoresDepth`).
- [ADR-0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md): counted asset handles.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted handles replace `Load` and asset categories (`Sprite` disposes its hold).
- [ADR-0048](../decisions/0048-virtual-resolution-with-integer-fit-and-black-bands.md): virtual resolution with an integer factor (the factor of the free quads).
- [ADR-0051](../decisions/0051-psx-semi-transparency-of-sprites-as-two-disjoint-passes.md): PSX semi-transparency of sprites as two disjoint passes.
- [ADR-0053](../decisions/0053-background-layers-draw-per-texel-psx-semi-transparency.md): the background layers draw the per-texel PSX semi-transparency.
- [ADR-0068](../decisions/0068-free-psx-quads-draw-at-the-screen-resolution.md): free PSX quads at the screen resolution.
- [ADR-0106](../decisions/0106-display-colours-are-decoded-to-linear-light-for-a-view-that-really-renders-through-the-hdr-target.md): display colours decoded to linear light in an HDR view.
- [ADR-0107](../decisions/0107-screen-sprites-and-text-are-flushed-after-the-tonemapping-in-the-linear-pipeline.md): screen sprites and text flushed after the tone curve.
- [ADR-0129](../decisions/0129-cutscene-actions-drive-named-sprite-entities-over-time.md): cutscene actions drive named sprite entities (`StartMove`, `StartTint`).
- [ADR-0130](../decisions/0130-a-world-video-component-and-an-any-key-input.md): cited by the code for the `ignoresDepth` overload of raw textures; its title concerns the video component.
- [ADR-0131](../decisions/0131-sprites-of-equal-depth-follow-a-draw-order.md): sprites of equal depth follow a draw order, then their submission.
- [ADR-0151](../decisions/0151-a-sprite-is-drawn-with-the-world-transform-of-its-component.md): a sprite is drawn with the world transform of its component.
- [ADR-0170](../decisions/0170-translucent-sprites-are-drawn-after-the-others-farthest-first.md): translucent sprites after the others, farthest first, without writing depth.
- [ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md): one order for the translucent sprites and the transparent meshes, by view depth.
- [ADR-0171](../decisions/0171-a-static-sprite-scales-its-colour-up-to-twice.md): a static sprite scales its colour up to twice.
- [ADR-0226](../decisions/0226-backfill-oriented-sprites.md): oriented sprites, decisions of the plan (backfill).
- [ADR-0238](../decisions/0238-backfill-sprite-viewer-and-thumbnails.md): sprite viewer and engine-rendered thumbnails (backfill).
- [ADR-0240](../decisions/0240-backfill-tilemap-depth-integration.md): the 2D depth foundations (`RenderSortKey2D`, `DepthSortable2DComponent`), decisions of the plan (backfill).
- [ADR-0250](../decisions/0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md): safe re-entry of a component into a world.
- [ADR-0254](../decisions/0254-a-static-sprites-collision-contacts-are-dispatched-like-those-of-the-other-collideable-components.md): contacts of a static sprite are dispatched like those of other collideable components.
- [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): components register in `OnEnable` and `OnDisable`.
- [ADR-0301](../decisions/0301-a-sprite-may-pick-its-texel-from-its-position-on-the-screen.md): a sprite may pick its texel from its position on the screen.
- [ADR-0612](../decisions/0612-a-parallax-layer-component-moves-the-sprite-of-its-entity-for-each-view.md): a parallax layer is a sprite placed for each view and repeated by its shader.
- [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md): a viewable asset opens in the standard viewport with its details in the Inspector.
- [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md): every inspector view uses the Inspector control and the editor history.

Related documents: [sprites.md](../engine/sprites.md) (the engine guide of the system), [sprites-editor.md](../editor/sprites-editor.md) (the editor guide of the sprite document), [the sprite tutorial](../tutorials/sprites.md), [static-sprite-component.md](../engine/static-sprite-component.md), [oriented-sprites.md](../engine/oriented-sprites.md), [sprite-psx-semi-transparency.md](../engine/sprite-psx-semi-transparency.md), [tilemaps-gestion-profondeur.md](../engine/tilemaps-gestion-profondeur.md) (2D depth between tile map layers and entities), [rendering-2d-3d-spaces.md](../engine/rendering-2d-3d-spaces.md), [effect-quads.md](../engine/effect-quads.md), [screen-effects.md](../engine/screen-effects.md), [parallax-layers.md](../engine/parallax-layers.md), [scrolling-layers.md](../engine/scrolling-layers.md), [cellular-layers.md](../engine/cellular-layers.md).
