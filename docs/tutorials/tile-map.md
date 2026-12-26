# Run the tile map demo and read how it loads a map

> **Status:** Implemented
> **Verified against:** `3488c77ec`; the collision bodies of breakable tiles against `6f76fd28f`
> **Verification:** code, build, demo, manual check missing
> **Summary:** Run `TileMapDemo` ("Tile map demo") of `CasaEngine.Demos` from a temporary copy of its output folder, look at the map it loads from `Maps/map_1_1.tileMap`, read the layers of that file, and read the code that puts the map in a world. The walking character and the editor are not replayed.
> **Code:** `CasaEngine.Demos/Demos/TileMapDemo.cs` (`Initialize`), `CasaEngine.Demos/DemosGame.cs`, `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs` (`TileMapData`), `CasaEngine/Framework/Assets/TileMap/TileMapData.cs`, `CasaEngine.Demos/Content/Maps/map_1_1.tileMap`

## Final objective

You have a window that draws a 30 by 11 tile map with its collision outlines, a character standing on it, and you know which asset files and which lines of code produced it.

## Difficulty

Beginner, about 10 minutes.

## Prerequisites

- The repository, with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- `CasaEngine.Demos` built: `dotnet build CasaEngine.MonoGame.sln` builds it with the engine. After a Debug build the output is `CasaEngine.Demos/bin/Debug/net9.0-windows/`.
- A text editor, to read the map file. No other tutorial is needed. What a tile map, a layer and a tileset are is in the [engine guide](../engine/tilemaps.md).

## Starting project or scene

The demo has no project under `Projects/`. It is a demo of `CasaEngine.Demos` (`TileMapDemo`, title "Tile map demo"). It reads its assets from `Content/` next to the executable: `DemosGame` builds its project path from the current directory (`Path.Combine(Environment.CurrentDirectory, "Content", "DemosGame.json")`), so it must be started with the output folder as the current directory.

Work on a copy of the output folder outside the repository, so that the build output stays as it is. In a POSIX shell, from the repository root (`<copy>` is the folder that receives the copy):

```bash
mkdir -p <copy>
cp -r CasaEngine.Demos/bin/Debug/net9.0-windows <copy>/demos
```

## Ordered steps

1. Start the demo from the copy, with the copy as current directory. The environment variable `CASAENGINE_START_DEMO` names the demo to start by its title; `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS` make the demo write one picture of its window after a delay and close by itself.

   ```bash
   cd <copy>/demos
   CASAENGINE_START_DEMO="Tile map demo" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/start.png CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=5000 ./CasaEngine.Demos.exe
   ```

   After about five seconds the file `<out>/start.png` exists and the program ends.
2. Look at the picture (see [Expected result](#expected-result)): the map, a text window at the top left, a character partly under that window, and thin outlines over the map.
3. Read the map file `<copy>/demos/Content/Maps/map_1_1.tileMap` in a text editor. Find `map_size` (`w` 30, `h` 11), `tile_set_asset_id` (the id of the tileset asset), and the four entries of `layers`. Each layer has a `z_offset` (0, 0.1, 0.2, 0.8, in this order) and a list `tiles` of 330 numbers (30 x 11). The same folder holds `tile1.tileset` (tile size 32 by 32), `tile1.texture` and `Tile1.png`.
4. Read `CasaEngine.Demos/Demos/TileMapDemo.cs`, method `Initialize` (see [Required C#](#required-c)): it looks the map up by file name in the asset catalog, loads a copy of it, and gives it to a `TileMapComponent` on a new entity.
5. Optional, the gradient overlay: start the demo again with `CASAENGINE_TILEMAP_GRADIENT_OVERLAY=1` in addition, and a second picture path. The picture shows the same map with a grey gradient subtracted over the whole window, the text window included (the demo's key 3 does the same by hand).

   ```bash
   CASAENGINE_TILEMAP_GRADIENT_OVERLAY=1 CASAENGINE_START_DEMO="Tile map demo" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/gradient.png CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=5000 ./CasaEngine.Demos.exe
   ```

6. To play with it by hand, start the demo without the capture variables: `CASAENGINE_START_DEMO="Tile map demo" ./CasaEngine.Demos.exe`. The window then stays open, and the demo help panel and the reminder line show, which they do not in the pictures (`DemosGame.UpdateDemoHintVisibility`). The keys, from `TileMapDemo.Controls` and `Content/demos-input.buttonsMapping`: the arrow keys walk the character, `+` and `-` of the numeric keypad (the `Add` and `Subtract` keys) change its animation, `1` and `2` fade the screen to black and back below or above the HUD, `3` shows or hides the gradient. Keys `1` and `2` are ignored while the gradient is shown, and key `3` is ignored during a fade (`TileMapDemo.Update`).

Not replayed: step 6, so the walk, the change of animation and the fades were not seen. The picture of step 1 shows the demo at its start only. The program was never started without the capture variables, so what happens when closing the window by hand is not known from this replay.

Steps 1 and 5 were replayed as written, from a copy of the output folder made on 2026-12-23. Each run wrote its picture and ended by itself.

The demo ran from the copy only; nothing under `Projects/` was used.

## Editor actions

Not applicable: the demo is not an editor project and the steps use no editor action. The editor shows a `.tileMap` as a read-only preview and imports Tiled maps: see [tilemaps-editor.md](../editor/tilemaps-editor.md).

## Required C#

This is the part of `TileMapDemo.Initialize` that loads the map and puts it in the world (`CasaEngine.Demos/Demos/TileMapDemo.cs`, compiled with the demos project):

```csharp
var world = game.GameManager.CurrentWorld;

//============ tileMap ===============
var assetInfo = AssetCatalog.GetByFileName(@"Maps\map_1_1.tileMap");
var tileMapData = game.AssetContentManager.LoadCopy<TileMapData>(assetInfo.Id);

var entity = new Entity { Name = "TileMap" };
var tileMapComponent = new TileMapComponent();
entity.RootComponent = tileMapComponent;
entity.RootComponent.Position = new Vector3(0, 700, 0.0f);
tileMapComponent.TileMapData = tileMapData;

world.AddEntity(entity);
```

`LoadCopy<TileMapData>` gives the demo its own copy of the data. The tileset and its texture are not named in this code: `TileMapComponent` finds them from the tileset ids stored in the map (see the [engine guide](../engine/tilemaps.md)). The rest of `Initialize` builds the character (an `AnimatedSpriteComponent` with a `CollisionComponent` and a `PlayerComponent`) and is not needed to show the map.

## Expected result

Replayed result, a 1024 by 768 window:

- Step 2: ![The tile map demo at start: a grass map with trees and rocks, the text window of the screen effect smoke at the top left, thin blue outlines over the map](../images/tutorials/tilemaps-demo-start.png)

  The map fills a band of the window (about 960 by 350 pixels), on a flat blue background. The text window "Screen effect above-UI smoke" belongs to the demo's screen-effect check (`ScreenEffectSmokeHudScreen`) and covers the top left of the map, where the character stands partly hidden under it. The thin blue lines over the map follow groups of cells; They come from the physics debug view: `DemosGame.LoadContentPrivate` sets `PhysicsDebugViewRendererComponent.DisplayPhysics` to true for every demo. The grass cells are the auto-tile 3098 of `Content/Maps/tile1.tileset` (type `NoContactResponse`, layer 2 of the map); `TileMapComponent` turns such cells into static sensor boxes with the `Trigger` profile, one per cell because the tile is breakable. Which lines are those sensors was not checked against the picture, and the colour is not established. A small green arc shows at the bottom left corner of the window.
- Step 5: ![The same window with a dark blue gradient over the whole window, the map darker toward the bottom](../images/tutorials/tilemaps-demo-gradient.png)

  The gradient turns the window from blue at the top to black at the bottom; the text window is darkened too, because the picture is drawn above the UI.

## Verification method

- Compare the window with the pictures above. The character may stand at a slightly different place from one run to the next.
- By data: open `Content/Maps/map_1_1.tileMap` and count: 4 entries in `layers`, 330 numbers in each `tiles`. The demo's file has no `custom_properties` on its layers, so the depth of each layer comes only from `z_offset`.
- By code: the lookup name `Maps\map_1_1.tileMap` must match the `file_name` of an entry of `Content/AssetInfos.json`.

## Screenshots

Two real pictures taken on 2026-12-23 by the demo itself (`CASAENGINE_CAPTURE_SCREENSHOT_PATH`), without any script. Replaying their rows in [../images/README.md](../images/README.md) takes them again; the character and the text window may sit at a slightly different place.

## Links

- Engine guide: [tilemaps.md](../engine/tilemaps.md); screen effects shown by this demo: [screen-effects.md](../engine/screen-effects.md).
- Editor guide: [tilemaps-editor.md](../editor/tilemaps-editor.md).
- Architecture: [tilemaps.md](../architecture/tilemaps.md).
- Demo: `CasaEngine.Demos/Demos/TileMapDemo.cs`; map assets: `CasaEngine.Demos/Content/Maps/`.
- Defects of [the review](../audits/retrodoc-review-tilemaps.md) that touch a step: none is reached by a step. D1: the demo calls neither `GetTileData` nor `RemoveTile` (only the RPGDemo weapon scripts do). D2: the map has one tileset. D3: the layers carry no `depth.*` setting, so the sort mode is `None` and the auto-tile 3098 of layer 2 goes through the chunks. D5: the map entity has no child entity (`TileMapDemo.Initialize`).
