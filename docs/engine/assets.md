# Assets: catalog, loading and serialization

> **Status:** Implemented
> **Verified against:** `14837dac0`; the name index after a removal or a rename against `e0d34a935` + this change; named reads against `1b2584c88` + this change; the writing of a gameplay mode against `55aa51769` + this change (tests); the removal of the obsolete sound loader against `d7474c7ac` + this change; the warning on name lookups against the change that adds it (tests, demo); the release of unused sounds against `7c8fb2396` + this change
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** Entry point of the asset system: the catalog file `AssetInfos.json` and the `AssetCatalog` that reads it, the id and the name of an asset, loading by type through counted handles, the asset types and their file extensions, the JSON conventions and readers of the asset files, the `.texture` asset, and the errors a game meets when an asset does not load.
> **Code:** `CasaEngine/Framework/Assets/` (`AssetCatalog`, `AssetInfo`, `AssetContentManager`, `AssetHandle<T>`, `AssetLoaderRegistry`, `AssetLoader<T>`, `IAssetLoader`, `IAssetable`, `ElementFactory`, `Loaders/`, `Textures/Texture.cs`), `CasaEngine/Core/Serialization/` (`JsonHelper`, `SerializedProperties`, `SerializedPropertyAttribute`, `ISerializable`), `CasaEngine/Framework/Configuration/Constants.cs`, `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs`

## Objective

A project is a folder of asset files plus one catalog file. The catalog gives every asset a stable id and a name; the content manager loads an asset by id, shares one instance between its users, and frees it when nobody holds it. This page is the entry point of the system. The counted handles, the deferred release and the bitmap fonts are detailed in [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md), the mipmap chain in [texture-mipmaps.md](texture-mipmaps.md); this page links them and does not repeat them. The internal structure is in [the architecture document](../architecture/assets.md), the editor side (import, documents) in [the editor guide](../editor/assets-editor.md). There is no OpenSpec spec for this system.

## Concepts

- **Asset.** A file of the project folder that the catalog lists: an image, a `.sprite`, a `.world`, a `.material`... The runtime never scans the folder: a file that is not in the catalog has no id and cannot be acquired.
- **`AssetInfo`** (`Framework/Assets/AssetInfo.cs`): one catalog entry. `Id` (a `Guid`), `Name`, `FileName` (path relative to the project folder) and `AssetType` (a string).
- **Id.** The identity of an asset. Asset files point to each other by id (`texture_asset_id`, `sprite_sheet_asset_id`...). An id does not change when the file is renamed or moved.
- **Name.** A label. A few runtime paths look an asset up by name (a `StaticSpriteComponent` names its sprite in `spriteDataName`, see [static-sprite-component.md](static-sprite-component.md)). The catalog does not enforce unique names (see the limitations).
- **Asset type.** The lower-case extension of the file without the dot (`AssetInfo.InferAssetType`): `png`, `texture`, `sprite`, `staticmodel`, `tilemap`. The loader is chosen by the C# type asked for (below), not by this label. Some runtime paths still check it before they acquire an asset and refuse or throw when it differs: the `GameManager` look-ups of screens, worlds, sounds, fonts, buttons mappings and cutscenes (`IsCataloguedAs`), `CameraTrackComponent`, `CollisionMeshComponent`, `VideoSpriteComponent`, `CasaUIAssetProvider` and `CutsceneActionCoroutineFactory`.
- **`AssetCatalog`** (`Framework/Assets/AssetCatalog.cs`): a static class, one catalog for the process. Three indexes: by id, by name, by file name.
- **`AssetContentManager`** (`Framework/Assets/AssetContentManager.cs`): loads catalogued assets and caches one shared instance per id. `CasaEngineGame` creates it and exposes it as `AssetContentManager`.
- **`AssetHandle<T>`**: a counted hold on a shared instance. Dispose it to give the hold back.
- **Loader** (`IAssetLoader`): reads one kind of file and returns the object. Loaders are registered by the C# type they produce.
- **`ElementFactory`**: builds a component from its JSON node by the short name of its type (`type`), see the architecture document.

## Features

- Reads the catalog of a project (`AssetCatalog.Load`) and answers `Get(Guid)`, `Get(string name)` and `GetByFileName(string)`.
- Warns about lookups by name in game code: when `AssetCatalog.ReportNameLookups` is true, `Get(string)` and `GetByFileName` write one warning per name, and so do `SetWorldToLoad(string)`, `StaticSpriteComponent.TryLoadSpriteData`, `ProjectAudioMixer.TryResolveAssetId`, `World.SpawnEntity<T>(name)` and the screen constructors that take a name. The result does not change. Names that the engine reads in the files of a project are not reported. It is off by default; the launcher turns it on in a build that has the debug tools (ADR-0603), so a published game reports nothing.
- Loads an asset by id and type, once, and shares it (`Acquire<T>`).
- Reads a fresh private copy for templates (`LoadCopy<T>`), which is how entities, worlds, cutscenes and authoring materials are read.
- Stores an object made at run time under an id (`Register<T>`) and swaps a shared instance (`Replace<T>`).
- Frees what nobody holds at the start of a world change (`CollectUnreferenced`).
- Reads a file that is not catalogued, for tools and demos (`LoadFromFile<T>`); the result is not cached.
- Reads asset JSON files with the `JsonHelper` extension methods and with the properties marked `[SerializedProperty]`.
- Rebuilds the textures that a graphics device loss destroyed (`IAssetable.OnDeviceReset`, called for every cached asset that implements it).

## Prerequisites

- A project folder with its project file and, next to it, `AssetInfos.json`. `ProjectSettingsHelper.Load` loads the catalog after the project settings; when the file does not exist it returns without loading anything, and `AssetCatalog.IsLoaded` stays false.
- The asset files named by the entries (paths relative to the project folder).
- An `AssetContentManager` with its loaders registered. `CasaEngineGame` initialises it with the graphics device and calls `AssetLoaderRegistry.RegisterLoaders`. A tool or a test that builds its own manager registers the loaders it needs.
- For a manager with no `RuntimeContext`, the global project path (`EngineEnvironment.ProjectPath`) is the root against which file names are resolved; with a `RuntimeContext`, its `ProjectPath` is.

## Configuration

### The catalog file

Origin: `Projects/SpriteDrawOrderSample/AssetInfos.json`; reader `AssetCatalog.ReadAssetInfo`; writer `EditorAssetCatalogService.Save`.

```json
{
  "asset_infos": [
    {
      "id": "25b8cc50-ec93-574b-be39-bb154a6f6575",
      "name": "discs-sheet",
      "file_name": "Images\\discs.png",
      "asset_type": "png"
    },
    {
      "id": "8b96280f-c45a-5328-8844-dc2d6bca16f6",
      "name": "discs",
      "file_name": "Images\\discs.texture",
      "asset_type": "texture"
    }
  ]
}
```

| Key | Type | Default | Meaning |
|---|---|---|---|
| `asset_infos` | array of objects | none (empty catalog) | The entries. Any other key at the root is ignored. |
| `id` | Guid string | required | Identity. An entry without it, or with a value that is not a GUID, fails the load (`InvalidDataException`, naming the catalog file, the entry number and the value). |
| `name` | string | file name without extension | Name of the asset. |
| `file_name` | string | empty | Path relative to the project folder. The editor writes the separator of the machine (`\` on Windows). |
| `asset_type` | string | lower-case extension of `file_name` | Type label. The loader does not read it, but the runtime paths listed under Asset type refuse an asset whose type does not match. |

The reader is tolerant on the form: a UTF-8 byte order mark is skipped, comments are skipped, trailing commas are allowed, unknown keys of an entry are ignored, and an element of `asset_infos` that is not an object is skipped (`AssetCatalog.ParseAssetInfos`; `AssetCatalogTests`). A catalog whose root is not an object throws an `InvalidDataException`, as do a file that is not valid JSON and a text key holding something else than a text. The catalog is read entirely or not at all: after a failed load the previous catalog is unchanged. A file without `asset_infos` loads as an empty catalog and `IsLoaded` is true.

The editor writes the entries by `name`, compared by the code of each character with letter case ignored (`StringComparer.OrdinalIgnoreCase`), so the order does not depend on the culture of the machine. Entries whose names differ only by case, or not at all, keep the order they had, because a look-up by name depends on it ([ADR-0633](../decisions/0633-the-asset-catalog-is-written-by-name.md)). A catalog in another order loads the same way, and takes this order at its next save.

The file name index is an exact string comparison: `Images\discs.png` and `Images/discs.png` are two different keys. Code that looks a file up by name has to give the separator the catalog holds; the editor tries both (`GameEditor`, `FileOperationService`).

### The asset files

Every asset file is a JSON object. The conventions the readers share:

- Keys are `snake_case`. Most JSON assets derive from `ObjectBase`, whose `Load` reads `id` and `name`.
- A Guid is a string. An enum is its member name, read without regard to case. A vector is `{ "x", "y", "z" }`, a rectangle `{ "x", "y", "w", "h" }`, a colour `{ "r", "g", "b", "a" }` with bytes (`JsonHelper`).
- Readers of the asset types are written by hand in each type's `Load(JObject)`; the shapes of the other formats are in the pages of their systems.

### The `.texture` asset

Origin: `Projects/SpriteDrawOrderSample/Images/discs.texture`; reader `Texture.Load`; writer `EditorAssetJsonSerializer.SaveTexture`.

```json
{
  "id": "8b96280f-c45a-5328-8844-dc2d6bca16f6",
  "name": "discs",
  "texture_asset_id": "25b8cc50-ec93-574b-be39-bb154a6f6575",
  "sampler_state": {
    "texture_filter": "Point",
    "address_u": "Clamp",
    "address_v": "Clamp",
    "address_w": "Clamp",
    "border_color": { "r": 255, "g": 255, "b": 255, "a": 255 },
    "max_anisotropy": 4,
    "max_mip_level": 0,
    "mip_map_level_of_detail_bias": 0.0,
    "comparison_function": "Never",
    "filter_mode": "Default"
  }
}
```

A `.texture` is a wrapper: it names the image asset (a `png`, `jpg`... catalog entry) and the sampler state to use with it. Sprites, materials, tile sets and meshes name the `.texture`, not the image.

| Key | Type | Default | Meaning |
|---|---|---|---|
| `id`, `name` | Guid, string | required | Identity. |
| `texture_asset_id` | Guid | required | The catalogued image. |
| `sampler_state` | object | optional | The ten keys of the example are all read, and all are required inside the object (`JsonHelper.GetSamplerState`). Absent or wrong: the texture keeps the `AnisotropicWrap` sampler, with a warning that names the key (ADR-0500). |
| `generate_mipmaps` | bool | false | Asks for a full mipmap chain, see [texture-mipmaps.md](texture-mipmaps.md). The writer writes it only when true. |

### Marked properties

A component type loaded by `ElementFactory` can mark a public read-write property with `[SerializedProperty("key")]` and get it read after the type's own `Load` ([ADR-0118](../decisions/0118-serialized-properties-of-game-components.md)). Supported types: `bool`, `int`, `float`, `double`, `string`, `Guid`, enums, `Vector2`, `Vector3`, `Vector4`, `Quaternion`, `Color`. A missing or null key keeps the property value, so a property added later loads older files. A value that cannot be read is logged with the type, the key and the object, and the property keeps its value. A public property with a non-public getter or setter, a property of another type, or two properties that share a key throw an `InvalidOperationException` at the first use of the type. A property that is `internal` or `private` and marked is not seen at all: it is neither read nor written, and nothing is thrown (D23, see the limitations). Origin: `CasaEngine.Tests/Serialization/SerializedPropertiesTests.cs`, class `SerializedPropertiesTestComponent`.

## Required components

Not applicable: the asset system has no component of its own. Components that use an asset hold a handle on it (for example `StaticModelComponent` holds its `StaticModel`, see C# usage).

## Visible lifecycle

1. **Start.** The project settings load, then the catalog (`ProjectSettingsHelper.Load` calls `AssetCatalog.Load`). `Load` empties the catalog first.
2. **Manager set-up.** `CasaEngineGame` gives the manager the graphics device and registers the loaders (`AssetLoaderRegistry.RegisterLoaders`).
3. **Acquire.** `Acquire<T>(id)` returns the cached instance, or loads it: the loader of `T` is found, the catalog entry of the id is resolved, the full path is `project path + file_name`, and the loader reads the file. If the result is an `ObjectBase`, its `AssetId`, `Name` and `FileName` are set from the catalog entry.
4. **Use.** Every holder keeps its `AssetHandle<T>`. Handles on one id share one instance.
5. **Give back.** Disposing a handle gives the hold back. An asset nobody holds stays in memory, pending.
6. **World change.** `GameManager.UpdateWorld` gives back the sounds the previous world did not use ([audio-system.md](audio-system.md), ADR-0634), then calls `CollectUnreferenced()` when a world change starts and logs `World change: N unreferenced asset(s) freed.` Pending assets are disposed and dropped from the cache, a static model with its vertex and index buffers. Details and the rules for dependencies: [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md#lifetime-rules).
7. **Device loss.** On `GraphicsDevice.DeviceReset` the manager calls `OnDeviceReset` on every cached `IAssetable` (`Texture` is one).

## C# usage

Hold an asset for as long as the object that needs it lives. Origin: `StaticModelComponent.InitializeWithWorld` (`CasaEngine/Framework/Scene/Entities/Components/StaticModelComponent.cs`), reduced to its handle calls; namespace `CasaEngine.Framework.Assets`:

```csharp
_staticModelHandle?.Dispose();
_staticModelHandle = world.Game.AssetContentManager.Acquire<StaticModel>(StaticModelAssetId);
StaticModel = _staticModelHandle.Asset;
```

The component gives the handle back in `Detach`, through its private `ReleaseStaticModelHandle`, which disposes the handle and sets the field to `null`.

Look an entry up. Origin: `CasaEngine.Tests/Assets/AssetCatalogTests.cs`, `Load_WithFullEntries_PopulatesCatalogAndIndexes`:

```csharp
AssetCatalog.Load(catalogFilePath);
AssetInfo screen = AssetCatalog.Get(Guid.Parse("5b65a744-7adb-4d93-bca0-6afe15a6d6ec"));
AssetInfo sameByName = AssetCatalog.Get("Main Menu");
AssetInfo sameByFile = AssetCatalog.GetByFileName("Screens\\main-menu.uiscreen");
```

Share, copy and free. Origin: `CasaEngine.Tests/Assets/AssetContentManagerHandleTests.cs` (`Acquire_Twice_SharesOneInstance_LoadedOnce`, `LoadCopy_ReadsAFreshObjectEachTime_AndCachesNothing`, `Released_ThenCollected_IsDisposed_AndTheNextAcquireLoadsAgain`):

```csharp
using var first = manager.Acquire<Leaf>(LeafId);
using var second = manager.Acquire<Leaf>(LeafId);   // same instance, loaded once

var copy = manager.LoadCopy<Leaf>(LeafId);          // a new object, owned by the caller

handle.Dispose();                                    // the hold is given back
int freed = manager.CollectUnreferenced();           // the asset is disposed and dropped
```

`Leaf` and `LeafLoader` are test types declared in that file. The other `AssetContentManager` entry points (`Register`, `Replace`, `LoadFromFile`) are described in [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md#summary). The code written for this page was not otherwise compiled.

### Asset types and loaders

The loader is chosen by the C# type passed to `Acquire<T>`, `LoadCopy<T>` or `LoadFromFile<T>`, not by the file extension. `AssetLoaderRegistry.RegisterLoaders` registers these (extension of the file it reads, from `Constants.FileNameExtensions` or the loader):

| C# type | Extension | Loader |
|---|---|---|
| `Texture2D` | `.png .gif .jpg .jpeg .bmp .tga` | `Texture2DLoader` |
| `TextureCube` | `.dds` (cube maps) | `TextureCubeLoader` |
| `Effect` | `.mgfxc`, `.fx` | `EffectLoader` |
| `IAudioClip` | `.wav .ogg` | `AudioClipLoader` |
| `RiggedModel` | `.gltf .glb` | `ModelLoader` |
| `SkeletonDefinition` | `.skeleton` | `SkeletonDefinitionLoader` |
| `AnimationClip` | `.skeletonAnim` | `AnimationClipLoader` |
| `RetargetProfile` | `.retargetProfile` | `RetargetProfileLoader` |
| `Texture` | `.texture` | `AssetLoader<Texture>` |
| `SkinnedMesh` | `.model` | `AssetLoader<SkinnedMesh>` |
| `StaticModel` | `.staticModel` | `AssetLoader<StaticModel>` |
| `Animation2dData` | `.anim2d` | `AssetLoader<Animation2dData>` |
| `SpriteData` | `.sprite` | `AssetLoader<SpriteData>` |
| `TileMapData`, `TileSetData` | `.tileMap`, `.tileset` | `AssetLoader<...>` |
| `UIScreenAsset` | `.uiscreen` | `AssetLoader<UIScreenAsset>` |
| `World` | `.world` | `AssetLoader<World>` |
| `Entity` | `.entity` | `AssetLoader<Entity>`, by `LoadCopy` only |
| `PlayerStartupSettings`, `GameplayModeAsset`, `ButtonsMapping` | `.gameMode`, `.gameplayMode`, `.buttonsMapping` | `AssetLoader<...>` |
| `EnvironmentAsset`, `MaterialAsset`, `ParticleEffectAsset`, `CutsceneAsset`, `DialogueAsset`, `SoundAsset`, `AudioMixerAsset` | `.environment .material .particle .cutscene .dialogue .sound .audioMixer` | one dedicated loader each |
| `BitmapFont` | `.fnt` | `BitmapFontLoader` |
| `MdecVideoAsset` | `.mdecvideo` | `MdecVideoAssetLoader` |
| `CameraTrackAsset` | `.cameratrack` | `CameraTrackAssetLoader` |
| `CollisionTriangleMesh` | `.collisionMesh` | `CollisionTriangleMeshLoader` |
| `SplineAsset` | `.spline` | `SplineAssetLoader` ([splines.md](splines.md)) |
| `ObjectBase` | a JSON file read with `ObjectBase.Load` | `AssetLoader<ObjectBase>` |

Notes on the table:

- The pages of the systems that own a format describe it; this page only maps type to loader. `.shader` and `.screen` have a constant in `Constants.FileNameExtensions` but no loader in the registry (the comment on the `.screen` constant says that nothing reads it).
- `AssetLoader<T>` (`T : ISerializable, new()`) parses the file as a `JObject`, creates a `T` and calls its `Load`. The dedicated JSON loaders do the same.
- `CursorLoader` is not registered: its registration line in `AssetLoaderRegistry` is commented out.
- `Texture2DLoader` and `TextureCubeLoader` read an image or a DDS file directly. A texture asset (`.texture`) is a separate type that holds its image through a handle on the `Texture2D` ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)).
- A texture cube is read from a DDS file with all six faces, square, with one mip level, compressed as DXT1, DXT3 or DXT5 or uncompressed 24 or 32 bits (`TextureCubeLoader`).

## Verified examples

- Tests, run on the working tree at `14837dac0` without rebuilding the test project (`--no-build`). Command: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Assets|FullyQualifiedName~CasaEngine.Tests.Serialization|FullyQualifiedName~TextureAssetDocumentTests|FullyQualifiedName~EditorAssetCatalogServiceTests|FullyQualifiedName~EditorAssetImportServiceTests|FullyQualifiedName~EditorAssetWriterServiceTests|FullyQualifiedName~TiledMapContentImportTests"`. Result: 164 passed, 0 failed, 0 skipped. The catalog, handle, serialized-property and `.texture` snippets above come from these classes.
- Samples: `Projects/SpriteDrawOrderSample` (`AssetInfos.json` and `Images/discs.texture` are the examples of this page). It was copied outside the repository and its `discs.texture` opened in the editor (see the editor guide); no sample was run as a game for this page.
- Not run: no demo was started (`StaticShadowValidationDemo` uses `Texture2DLoader`, `EnvironmentShowcaseDemo` uses a texture cube), so the loaders were not exercised on a real device by hand.

## Editor integration

Import of files, the Content Browser, the asset documents and the `.texture` document are described in the [editor guide](../editor/assets-editor.md); the Content Browser itself has its own page. The editor writes the catalog (`EditorAssetCatalogService.Save`, on File > Save and after each import) and the asset files (`EditorAssetWriterService`). A gameplay mode is written with the base keys and `mode_class_name`, the full name of the mode class, empty for no mode.

## Constraints

- **Id before name.** Give an asset by its id wherever a file refers to another. Use the name only where a field is documented as a name.
- **Unique names are the author's job.** The catalog does not refuse a duplicate name; give every asset a different name if a name lookup is used.
- **Ask for the type the file holds.** `Acquire<T>` with the wrong `T` for a cached id throws a cast error without context (see the limitations).
- **Entities are copies.** `Acquire<Entity>` throws an `InvalidOperationException`: use `LoadCopy<Entity>`.
- **Give handles back.** An object that acquires an asset disposes its handle when it goes away.
- **Single thread.** The content manager has no lock; call it from the game thread (code read: no lock, no concurrent collection in `AssetContentManager`).
- **Relative paths.** `file_name` is relative to the project folder; the full path is built with `Path.Combine`.

## Limitations

Defects of [the review](../audits/retrodoc-review-assets.md) that touch the behaviour described here:

- **Duplicate names, D2 (blocking).** The by-name index of `AssetCatalog` is written with `_assetInfosByName[name] = info`, so a second entry of the same name replaces the first in the index without a log; `AssetCatalog.Get(name)` then returns an arbitrary one of the homonyms. Removing or renaming one of them keeps the others found by the name: when the key pointed to the asset removed or renamed, the homonym listed last in `AssetCatalog.AssetInfos` takes it, the one a reload of the saved catalog would give the name to. A rename gives the new name to the renamed asset, which a reload may give to another asset of that name. There is no lookup by name and type. `Projects/SampleProject/AssetInfos.json` has six duplicated names (for example `ryu`, for `ryu.png` and `ryu.texture`), and the runtime looks assets up by name (a sprite by `spriteDataName`). Look-ups by id and by file name are not affected by the name index. `CanRenameInternal` compares names without regard to case while the index is case-sensitive. The file name index has the same overwrite behaviour: two entries with the same `file_name` keep the last one in that index, and removing one of them removes the key of the other (D20 of [the review](../audits/retrodoc-review-assets.md)). `GetByFileName` serves the world load, the font pages and the editor import.
- **Missing keys.** A file read through `JsonHelper.ReadRequired` or `ReadOptional` names its key and its object: a value without which the object has no sense is refused, another takes its default with a warning (ADR-0500). `Texture.Load` reads its `texture_asset_id` (required) and `sampler_state` (optional) this way. The other `JsonHelper` readers take the token already extracted by the caller (`element["key"].GetXxx()`), so a missing key arrives as a null token without its name: a composite reader (`GetRectangle`, `GetVector2`, `GetViewPort`, `GetSamplerState`, `GetLocalTransform`) throws a `NullReferenceException`, `GetGuid` an `ArgumentNullException` that names its parameter. A `.sprite` without `location` is such a case ([D6 of the sprite review](../audits/retrodoc-review-sprites.md)). `SerializedProperties.Load` reports the key, the type and the object.
- **Catalog load, D3.** `AssetCatalog.Load` empties the catalog before it parses. An id shared by two different assets throws an `InvalidDataException` that names the file and both assets, and an `asset_infos` that is not a list one that names the file; two equal entries (a trace of a merge) give one, with a warning. An unreadable id still throws the `FormatException` of `Guid.Parse`, without the file name. After an error the entries read before stay in the catalog with `IsLoaded` false. `ProjectSettingsHelper` does not catch these.
- **Component type names, D4.** `ElementFactory` finds a component by its short type name, case-insensitively, among all the loaded non-collectible assemblies and the registered script assemblies. When two types share the short name, the first one found wins, and the order depends on the order of the assemblies. If the winner is not an `EntityComponent`, the component is replaced by an `UnresolvedComponent` that keeps its data ([ADR-0119](../decisions/0119-unresolved-components-are-kept.md)). An assembly whose dependencies do not all load makes `GetTypes()` throw while the cache is built, and every component load then fails. No duplicate component class name was found in the repository sources.
- **Type caches and threads, D5 (open question).** The caches of `ElementFactory` are plain dictionaries written without a lock, although the code comments plan concurrent reads. Whether a second thread resolves types was not checked.
- **Image loader file access, D10.** `Texture2DLoader` opens the file with `new FileStream(fileName, FileMode.Open)`. This constructor opens it for reading and writing: checked on .NET 10 with PowerShell 7 (the project targets .NET 9, not checked there), a read-only image fails with an `UnauthorizedAccessException`. `EffectLoader` does the same.
- **Cube map errors, D11.** The messages of `TextureCubeLoader` that name no file are the header ones ("The DDS header magic is missing.", "Only DDS cubemaps with all six faces are supported."). The test `header.IsCubeMap` can never be false, so the message "is not a cubemap" is never produced. A truncated file leaves a `TextureCube` allocated and not disposed.
- **Cursor loader, D12.** `CursorLoader` is internal, not registered, and its `LoadAsset` always returns `null`.
- **Cast errors, D13.** `Acquire<T>` on an id already cached as another type, or after a `Replace` with an object of another type, throws the runtime `InvalidCastException` without the id or the types.
- **Replaced instances, D14 (open question).** After `Replace`, the old instance is no longer in the cache, so `CollectUnreferenced` never frees it nor the holds it has on its dependencies; whoever replaces it has to dispose it. The editor replaces sprite instances for thumbnails and for the sprite document ([D17 of the sprite review](../audits/retrodoc-review-sprites.md)).
- **Marked properties, D23.** A marked property that is `internal` or `private` is ignored without an error: `SerializedProperties.GetMembers` lists public properties only (`BindingFlags.Public`), although the comment of the code announces a developer error. Only a public property with a non-public accessor throws. The test covers the private setter only. See [the review](../audits/retrodoc-review-assets.md).
- **Enum values, D15.** `JsonHelper.GetEnum` and the enum branch of `SerializedProperties.ReadValue` call `Enum.Parse` with no `Enum.IsDefined` check. Checked on .NET 10 with PowerShell 7: `Enum.Parse` accepts the text `"42"` for an enum that has no member 42. A number written as a string is therefore accepted and kept as an undefined member; the `.texture` document of the editor refuses numbers.
- **Duplicated readers.** `AssetInfo.Load(JObject)` is a second reader of a catalog entry that nothing in the repository calls by its name; the catalog is read by `AssetCatalog.ReadAssetInfo`. See the duplicates in [the architecture document](../architecture/assets.md#patterns-in-use).
- **Unused path setting.** `AssetContentManager.RootDirectory` is set by `CasaEngineGame` (to the content path) but nothing in `AssetContentManager` reads it: asset files are resolved against the project path (D21 of [the review](../audits/retrodoc-review-assets.md)).
- Not verified: the type conversions and the loading of every format other than `.texture`, the catalog and the cube map are documented by their own systems and were not read here. The `.texture` loading was read in the code and in the tests, and no game was started to load one.

## Performance

- Catalog: `Load` reads the whole file into memory and parses it with `Utf8JsonReader`, one pass, no document tree. The three indexes are dictionaries. A lookup by id, name or file name is one dictionary read.
- `Acquire<T>` of a cached id is two dictionary reads and a counter increment; a handle is one small object per `Acquire`.
- `CollectUnreferenced` walks the lease table once per pass and repeats while a pass freed something (dependencies freed in turn). It runs at world changes, not per frame.
- Loading is synchronous: a large asset blocks the thread that acquires it. Asynchronous loading is not implemented (it is listed in [the design notes](asset-handles-and-bitmap-fonts-design-notes.md)).
- A mipmap chain is built on the CPU at load time and costs about a third more video memory, see [texture-mipmaps.md](texture-mipmaps.md).
- `LoadCopy` re-reads and re-parses the file on every call.

## Common errors

| Symptom | Cause | Where |
|---|---|---|
| `InvalidOperationException`: `Asset not found with id '<guid>'` | The id is not in the catalog (or the resolver of the `RuntimeContext` does not know it). | `AssetContentManager.LoadNew` |
| `InvalidOperationException`: `IAssetLoader not found for the type <type>` | No loader is registered for `T`. | `AssetContentManager.LoadNew`, `LoadFromFile` |
| `InvalidOperationException`: `IAssetLoader can't load <full path>` | The loader returned `null`. `AssetLoader<T>` logs the real cause first (`Can't load asset <path>` with the inner exception); the dedicated JSON loaders log it with their own prefix (for example `[MaterialAssetLoader] Cannot load material asset '<path>'`). | `AssetContentManager.LoadNew` |
| `InvalidOperationException`: `Entity assets are instantiated per use...` | `Acquire<Entity>`. Use `LoadCopy<Entity>`. | `AssetContentManager.Acquire` |
| `InvalidOperationException`: `An asset is already present under '<id>'` | `Register` on an id that is held or pending. Use `Replace`. | `AssetContentManager.Register` |
| `ObjectDisposedException` | Reading `AssetHandle<T>.Asset` after `Dispose`. | `AssetHandle<T>` |
| `InvalidDataException`: `Asset catalog root must be a JSON object` / `Asset info without 'id' in catalog` | A malformed catalog. | `AssetCatalog` |
| `NullReferenceException` or `ArgumentNullException` with no key name while loading a file | A key is missing in a reader that does not name it (see Missing keys). | `JsonHelper` |
| `Unknown component type '<name>' for component '<name>' (<id>)` in the log | The `type` of a component names no loaded type; the component is kept unresolved. | `ElementFactory.LoadComponent` |
| `ArgumentException`: `Unknown type '<name>': no loaded assembly declares it.` | `ElementFactory.Create` or `Load<T>` with an unknown type name. | `ElementFactory.Create` |
| `InvalidOperationException`: `Cannot generate mipmaps for texture asset ...` | `generate_mipmaps` on an image whose format is not `Color`. | `Texture.Load` |
| `NotSupportedException` on a `.dds` | Not square, with mipmaps, not six faces, or an unsupported format. | `TextureCubeLoader` |
| `Cannot read serialized property '<key>' of <Type> '<name>' (<id>)` in the log | A marked property has a value that cannot be read; it keeps its value. | `SerializedProperties.Load` |

## Links

- Pages of the system: [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md) (counted handles, deferred release, `LoadCopy`, bitmap fonts), [asset-handles-and-bitmap-fonts-design-notes.md](asset-handles-and-bitmap-fonts-design-notes.md) (planned work), [texture-mipmaps.md](texture-mipmaps.md) (mipmap chain).
- Neighbouring systems: [sprites.md](sprites.md) (`.sprite`), [world-and-entities.md](world-and-entities.md) (`.world`, `.entity`), [save-games.md](save-games.md) (the runtime save, a separate path).
- Editor guide: [../editor/assets-editor.md](../editor/assets-editor.md); asset documents without a dedicated editor: [../editor/asset-documents.md](../editor/asset-documents.md).
- Architecture: [../architecture/assets.md](../architecture/assets.md).
- Review: [retrodoc-review-assets.md](../audits/retrodoc-review-assets.md).
- ADR: [0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md), [0037](../decisions/0037-counted-handles-replace-load-and-categories.md), [0101](../decisions/0101-the-texture-loader-can-build-a-mipmap-chain.md), [0118](../decisions/0118-serialized-properties-of-game-components.md), [0119](../decisions/0119-unresolved-components-are-kept.md), [0124](../decisions/0124-a-texture-asset-can-ask-for-its-mipmap-chain.md), [0297](../decisions/0297-a-project-effect-is-catalogued-as-its-source-and-loaded-from-a-derived-cache.md).
