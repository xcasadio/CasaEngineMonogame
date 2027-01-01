# Assets architecture

> **Status:** Implemented
> **Verified against:** `14837dac0`; the name index after a removal or a rename against `e0d34a935` + this change; named reads against `1b2584c88` + this change; the rig import next to files of the same name against `0a13dc7c7` + this change; the packed `.glb` against `4ad79fe46` + this change; the record of the source of an import against `7b79950c3` + this change; the all or nothing replacement against `662a3f771` + this change; the kept `.texture` of an import against `b896796ed` + this change (tests); the removal of its copies against `d58f1fe2b` + this change (tests); the shared write beside then exchange against `3a6331c6f` + this change (tests); the corrections of its review against `3fb3826bd` + these changes; a selection with a file that fails against the change that adds it (tests, not replayed in the editor); the writers reading private state through `internal` members against `161dcbefc` + this change (tests); the date texts against the change that adds them (tests); the removal of the obsolete sound loader against `d7474c7ac` + this change; the asset dependency index against the change that adds it (tests, measure on a fabricated project); the release of the source image of a mipmapped texture against `7c8fb2396` + this change; the loading errors against `762349751` + this change;  the removal of the obsolete sound loader against `d7474c7ac` + this change;  the asset dependency index against the change that adds it (tests, measure on a fabricated project);  the release of the source image of a mipmapped texture against `7c8fb2396` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** How the asset system is built: the static catalog, the content manager with its counted holds, the loader registry, the JSON readers of the runtime, the editor-side writers and importer, the events between them, and where the runtime and the editor meet.
> **Code:** `CasaEngine/Framework/Assets/` (`AssetCatalog`, `AssetInfo`, `AssetContentManager`, `AssetHandle<T>`, `AssetLoaderRegistry`, `AssetLoader<T>`, `IAssetLoader`, `IAssetable`, `ElementFactory`, `Loaders/`, `Textures/Texture.cs`), `CasaEngine/Core/Serialization/`, `CasaEngine/Framework/Application/EngineRuntimeContext.cs`, `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs`, `CasaEngine.EditorServices/` (`EditorAssetImportService`, `EditorAssetCatalogService`, `EditorAssetWriterService`, `SafeFileWrite`, `EditorAssetJsonSerializer`, `EditorEntityJsonSerializer`, `EditorSerializedPropertyWriter`, `EditorJsonSaveHelper`, `Textures/TextureAssetDocument.cs`, `Dependencies/`), `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs`

## Solutions and projects

| Project | Solution | Holds |
|---|---|---|
| `CasaEngine` | `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln` | The runtime: catalog, content manager, loaders, readers, `[SerializedProperty]`. Namespaces `CasaEngine.Framework.Assets` and `CasaEngine.Core.Serialization`. |
| `CasaEngine.EditorServices` | `CasaEngine.Editor.MonoGame.sln` | The editor logic without UI: import, catalog writer, asset writers, the texture document model. Namespace `CasaEngine.EditorServices`. |
| `CasaEngine.Editor` | `CasaEngine.Editor.MonoGame.sln` | The UI: the texture document panel, the Content Browser that starts an import. |
| `CasaEngine.Tests` | test project | `Assets/`, `Serialization/` and `EditorServices/` tests of this system. |

Project references (`.csproj`): `CasaEngine.EditorServices` references `CasaEngine`; `CasaEngine.Editor` references `CasaEngine` and `CasaEngine.EditorServices`. The runtime project references MGUI and no editor project.

```mermaid
flowchart LR
  Runtime["CasaEngine (runtime)<br/>catalog, content manager, loaders, readers"]
  Services["CasaEngine.EditorServices<br/>import, writers, texture document"]
  Editor["CasaEngine.Editor<br/>panels, Content Browser"]
  Services --> Runtime
  Editor --> Runtime
  Editor --> Services
```

## Runtime and editor boundary

- **Runtime reads, tooling writes.** `CasaEngine` has the readers (`Load(JObject)`, `JsonHelper`, `SerializedProperties.Load`) and no function that saves an asset, a world, an entity or the project file ([ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md)); `CasaEngine.Tests/Architecture/RuntimeWriteRuleTests.cs` refuses a new one. Writing assets, writing the catalog and importing belong to `CasaEngine.EditorServices` ([AGENTS.md](../../AGENTS.md) section 9.9). The doc comment of `SerializedProperties` says so.
- **The catalog is shared and static.** `AssetCatalog` lives in the runtime project and is mutated through `internal` methods (`AddInternal`, `RemoveInternal`, `RenameInternal`, `ClearInternal`, `CanRenameInternal`). `CasaEngine.EditorServices` reaches them through `EditorAssetCatalogService`; the runtime project exposes its internals to `CasaEngine.EditorServices` and to `CasaEngine.Tests` (`InternalsVisibleTo.EditorServices.cs`, `InternalsVisibleTo.Tests.cs`).
- **Writers read private state through `internal` members.** `EditorAssetJsonSerializer` writes `texture_asset_id` from `Texture.ImageAssetId`, and `EditorEntityJsonSerializer` reads `World.EntityReferences` and `StaticSpriteComponent.LoadedSpriteData`. A renamed field fails the build instead of writing an empty value.
- **The editor reuses the runtime reader.** The `.texture` document loads the file with the runtime `Texture.Load`, and the import of a model reads it with the glTF reader of the runtime ([ADR-0298](../decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md)).
- **Editor-only types do not leak into the runtime.** The runtime has no reference to `EditorAssetSaveSource`, the document model or the panels.

## Dependencies

- `AssetContentManager` depends on: the `IAssetLoader` registry it is given, `AssetCatalog` or the `EngineRuntimeContext` resolvers (`ResolveAssetInfo`, `ResolveAssetInfoByFileName`), `EngineEnvironment` for the global project path, the `GraphicsDevice` (device reset event), `Logs`.
- Used by: `CasaEngineGame` (creates and initialises it), `GameManager` (`CollectUnreferenced` at a world change), components that hold assets (`StaticModelComponent`, `StaticSpriteComponent`, materials, audio), `Texture`, `BitmapFontLoader` and `UIFontRegistry`.
- `EngineRuntimeContext` carries the resolvers and the project path. `FromGlobals` uses `AssetCatalog.Get(Guid)` and `AssetCatalog.FindByFileName`, the silent form of the lookup by file name: the engine reads names from project files with `Find` and `FindByFileName`, and only the public `Get(string)` and `GetByFileName` report a lookup when `ReportNameLookups` is on (ADR-0603); a caller can inject its own (the handle tests do).
- Graph limits: the structure above comes from reading `.csproj` files and from `rg` on the symbols. CodeGraph was not used for this document; the lists of callers are those of `rg`, and the absence of a caller is not proof.

## Responsibilities

| Type | Duty |
|---|---|
| `AssetCatalog` (static) | Three indexes (id, name, file name) over `AssetInfo`; reads `AssetInfos.json` with `Utf8JsonReader`. |
| `AssetInfo` | One entry; `InferAssetType` gives the lower-case extension. |
| `AssetContentManager` | One shared instance and one lease (hold counter) per id; loads, copies, registers, replaces, collects; resolves paths. |
| `AssetHandle<T>` | A counted hold. Dispose gives it back once. |
| `IAssetLoader`, `AssetLoader<T>` | Read one file kind; `AssetLoader<T>` is the generic JSON reader of any `ISerializable` type. |
| `AssetLoaderRegistry` | One static method that registers the loaders by C# type. |
| `IAssetable` | An asset that must be disposed and rebuilt after a device reset (`Dispose`, `OnDeviceReset`). |
| `ElementFactory` | Creates an `ISerializable` (a component) by short type name, with a type cache; reads `[SerializedProperty]` after the type's own `Load`; keeps unknown components as `UnresolvedComponent`. Its script-object half belongs to the scripts system. |
| `JsonHelper` | Extension methods that read one `JToken` as a scalar, vector, rectangle, colour, viewport, sampler state or transform; internal reads by object and key (`ReadRequired`, `ReadOptional`, ADR-0500). |
| `SerializedProperties` | Reads and copies the properties marked `[SerializedProperty]`; a `ConditionalWeakTable` caches the members of a type. |
| `EditorAssetCatalogService` (static) | Adds, removes, renames, clears and saves the catalog, and raises the catalog events. |
| `EditorAssetWriterService` (static) | Serializes an asset (`TrySerializeAsset`), writes a document (`SaveDocument`, `SaveAsset`), raises `AssetSaved`. |
| `EditorAssetJsonSerializer` (internal) | A `switch` over the asset type that picks the writer. |
| `EditorEntityJsonSerializer`, `EditorSerializedPropertyWriter` | Entities, worlds and components; the marked properties. Documented with [the world and entities system](world-and-entities.md). |
| `EditorAssetImportService` | Turns a source file into assets and catalog entries. |
| `TextureAssetDocument` | The model of the `.texture` document: load, sampler edits, no UI. |

Defects of [the review](../audits/retrodoc-review-assets.md) in this table:

- **D2.** `AssetCatalog` keeps the name index with `_assetInfosByName[name] = info`, so a duplicate name overwrites; removal and renaming release the key only when it points to that asset, and the homonym listed last then takes it, as a reload of the saved catalog would (`ReleaseName`). Sample catalogs have duplicates (`Projects/SampleProject/AssetInfos.json`: six). `EditorAssetCatalogService.Add` does not check that a name is free. The file name index is written the same way, and removing an entry removes the key of another entry of the same file name (**D20**; `GetByFileName` serves the world load, the font pages and the editor import).
- **D4.** `ElementFactory.BuildTypeCache` groups all the types of all loaded non-collectible assemblies by short name and keeps the first of each group; it does not catch `ReflectionTypeLoadException`, while `BuildDerivedTypes` does (`GetLoadableTypes`).
- **D12.** `CursorLoader` is internal, not registered, and always returns `null`.

## Entry points

- **Catalog.** `ProjectSettingsHelper.Load(fileName, runtimeContext)` calls `AssetCatalog.Load(<project folder>/AssetInfos.json)` when the file exists. The game calls it from `CasaEngineGame` (project load); the editor from `EditorProjectAuthoringService`, after which `EditorAssetCatalogService.Clear` is also used when a project is closed.
- **Manager.** `CasaEngineGame` sets `RootDirectory`, calls `Initialize(GraphicsDevice)` and `AssetLoaderRegistry.RegisterLoaders`.
- **Load.** `AssetContentManager.Acquire<T>`, `LoadCopy<T>`, `LoadFromFile<T>`; `ElementFactory.Load<T>` and `LoadComponent<T>` for component nodes.
- **Import.** `EditorAssetImportService.ImportFile` (called by `FileOperationService.Import`), `ImportTiledMap`, `ImportTiledMapContent`, `ReadStaticModel` (tooling reads a model without writing, [ADR-0320](../decisions/0320-tooling-reads-a-static-model-through-the-import-read.md)).
- **Write.** `EditorAssetWriterService.SaveAsset`, `SaveDocument`; `EditorAssetCatalogService.Save`.
- **Replacing files.** `FileReplacement.TryApply`, `TryUndo`, `TryRedo` (all or nothing; no caller in the editor yet).
- **Source of an import.** `ImportSourceStore` (`CreateRecord`, `Save`, `FindRecords`, `FindOriginalPath`), written by `FileOperationService.Import` only ([ADR-0513](../decisions/0513-an-imported-model-remembers-its-source-in-two-files.md)).

## Lifecycles

```mermaid
sequenceDiagram
  participant G as CasaEngineGame
  participant P as ProjectSettingsHelper
  participant C as AssetCatalog
  participant M as AssetContentManager
  participant L as IAssetLoader
  G->>P: Load(project file)
  P->>C: Load(AssetInfos.json)
  G->>M: Initialize(device), RegisterLoaders
  Note over M: Acquire of an id
  M->>M: id already cached then count a hold and stop
  M->>C: Get(id) via ResolveAssetInfo
  M->>L: LoadAsset(full path)
  L-->>M: object or null
  M->>M: store instance and lease, count a hold
  Note over M: Dispose handle: count - 1 (instance stays pending)
  Note over M: world change: CollectUnreferenced frees every lease at 0
```

- **Catalog.** `Load` empties the three indexes, then reads, then sets `IsLoaded`. It is replaced as a whole at each project load.
- **Instance.** Created by the first `Acquire<T>` of an id, or by `Register` or `Replace`. Alive while a lease exists. A lease with `HandleCount == 0` is pending. `CollectUnreferenced` removes the lease and the instance of every pending id, disposes the instance (`IDisposable`, otherwise `IAssetable`), releases the GPU buffers of a static model ([ADR-0637](../decisions/0637-a-freed-static-model-releases-its-gpu-buffers.md)), and repeats while a pass freed something, because disposing an asset can give back holds on its dependencies.
- **Handle.** Created by `Acquire` or `Register`; `Dispose` sets its owner to `null` and calls `Release(id)`, which decrements the lease count (never below 0).
- **Texture.** `Texture.Load` acquires its image through a handle (`_texture2dHold`), or builds an owned mipmapped copy (`_mipmappedTexture2d`) from the cached image, or from a `LoadCopy` it disposes at once when the image is not cached. `Dispose` gives the hold back or disposes the owned copy. `OnDeviceReset` re-acquires the image if the cached instance was disposed, replacing it with a fresh `LoadCopy`; a mipmapped copy is rebuilt by the same rule as at load.
- **Device.** `Initialize` subscribes `OnDeviceReset` to `GraphicsDevice.DeviceReset`; nothing unsubscribes it.
- **Editor panel.** `TextureAssetDocumentPanel` creates its preview world and decodes the image itself; `Dispose` (when the tab closes) disposes the viewport, then the world, then the preview texture.

## Update and render order

Not applicable: the asset system has no per-frame update and no draw. Its only scheduled action is `CollectUnreferenced`, which `GameManager.UpdateWorld` runs when a world change is pending, before the old world is cleared (so that what the old world still holds is not freed); it logs the count at Info level. A world set by `RestoreWorld` is not preceded by a collection.

## Data flows

```mermaid
flowchart TD
  File["Source file (png, glb, tmx...)"] -->|"Content Browser import"| Import["EditorAssetImportService"]
  Import -->|"EnsureAssetInfo"| CatSvc["EditorAssetCatalogService"]
  Import -->|"SerializeAsset, SaveDocument"| Writer["EditorAssetWriterService<br/>EditorAssetJsonSerializer"]
  CatSvc -->|"Save"| Cat[("AssetInfos.json")]
  Writer --> Files[("asset files (.texture, .material...)")]
  Cat -->|"AssetCatalog.Load"| Catalog["AssetCatalog (static)"]
  Files -->|"IAssetLoader"| Manager["AssetContentManager"]
  Catalog -->|"id to file name"| Manager
  Manager -->|"AssetHandle&lt;T&gt;"| User["Components and assets"]
```

Steps of a load, symbol by symbol (`AssetContentManager.LoadNew<T>`):

1. The loader of `typeof(T)` must be registered, else `InvalidOperationException` (`IAssetLoader not found for the type ...`).
2. The `AssetInfo` is `RuntimeContext.ResolveAssetInfo(id)` when the manager has a context with one, else `AssetCatalog.Get(id)`; none: `InvalidOperationException` (`Asset not found with id ...`).
3. The full path is `RuntimeContext.GetAssetPath(fileName)` (`Path.Combine(ProjectPath, fileName)`), or `Path.Combine(ProjectRoot, fileName)` without a context.
4. The loader reads the file. A `null` result: `InvalidOperationException` (`IAssetLoader can't load ...`).
5. If the result is an `ObjectBase`, `AssetId`, `Name` and `FileName` are set from the catalog entry.

Two readers share the work: `AssetLoader<T>` (and the dedicated JSON loaders) parse with Newtonsoft (`JsonHelper.ParseObject(File.ReadAllText(...))`, then `Load(JObject)`), and the catalog itself uses System.Text.Json. Both read the same asset JSON conventions. `ParseObject` keeps a text that looks like a date as a text, and every read of a project file by the engine and the editor goes through it or sets `DateParseHandling.None` itself ([ADR-0535](../decisions/0535-a-text-that-looks-like-a-date-is-read-as-a-text.md)).

## Memory and ownership

- The manager owns every cached instance and disposes it at collection. Holders own handles; the handle never disposes the asset.
- `LoadCopy` and `LoadFromFile` return objects that the caller owns; the manager keeps no reference.
- `Replace` stores the new instance and leaves the old one undisposed ("its users are refreshed by whoever replaces it"). The old instance is out of the cache, so no collection ever reaches it, nor the holds it has on dependencies. Callers in the editor: the sprite thumbnail renderer and the sprite document (`Replace` of a `SpriteData`), `ProjectEffectSet`, and in the runtime `Texture.AcquireCurrentImage` (the replaced instance was already disposed by the device loss). Whether each editor caller disposes the old one was not checked (**D14**, open question; see also D17 of [the sprite review](../audits/retrodoc-review-sprites.md)).
- `Acquire<T>` on an id cached as another type, or after a `Replace` with an object of another type, throws an `InvalidOperationException` that names the id and both types.
- The reusable buffers: `CollectUnreferenced` reuses one candidate list (`Clear()`), per [AGENTS.md](../../AGENTS.md) section 9.3. `OnDeviceReset` copies the cache with `ToArray()` and `AssetContentManager.IsFileSupported` uses LINQ; neither runs per frame.
- `Texture2DLoader` opens the file with `new FileStream(fileName, FileMode.Open)` and disposes the stream; the texture document panel decodes its image with its own `FileStream(..., FileAccess.Read, FileShare.ReadWrite)`.
- `TextureAssetDocument` allocates a new `SamplerState` per edit and does not dispose the earlier ones (**D19**).
- `AssetContentManager.RootDirectory` is assigned by `CasaEngineGame` and read nowhere in the manager; path resolution uses the project path (**D21**, [the review](../audits/retrodoc-review-assets.md)).

## Threading

No lock, thread or task in `AssetCatalog` or `AssetContentManager` (`rg` finds none): both are meant for one thread, and the catalog is static state. `ElementFactory` registers an `AppDomain.AssemblyLoad` handler that drops its type caches, and the type caches are plain dictionaries: `GetDerivedTypesFrom` writes `cache[type] = derived` without a lock while the comments plan concurrent resolution (**D5**, open question; whether a second thread resolves types was not checked). `EditorAssetCatalogService` and `EditorAssetWriterService` are static and also lock-free.

## Events

| Event | Declared in | Raised by | Subscribed by |
|---|---|---|---|
| `AssetAdded`, `AssetRemoved`, `AssetRenamed`, `AssetCleared` | `EditorAssetCatalogService` | `Add`, `Remove`, `Rename`, `Clear` | `ContentBrowserPanel` (rebuilds its tree) |
| `AssetSaved` (`EditorAssetSavedEventArgs`: path, id, `EditorAssetSaveSource`) | `EditorAssetWriterService` | `SaveDocument` | `GameEditor.OnEditorAssetSaved`: reloads `.sprite`, `.particle`, `.audioMixer` and `.material` panels and runtime copies; nothing for `.texture` |
| `GraphicsDevice.DeviceReset` | MonoGame | the device | `AssetContentManager.OnDeviceReset` |
| `AppDomain.AssemblyLoad` | .NET | assembly loads | `ElementFactory` (drops the component type caches) |

`TryRemoveEntry` and `RestoreEntry` of `EditorAssetCatalogService` change the catalog without raising an event; the undo of a Content Browser operation uses them.

## Serialization

- **Format.** JSON, `snake_case`, one object per asset, `id` and `name` first; the catalog is `{ "asset_infos": [ ... ] }`. Shapes of each format are in the pages of their systems; the conventions and the `.texture` keys are in the [engine guide](../engine/assets.md#configuration). The import and the `.texture` document of the editor are in the [editor guide](../editor/assets-editor.md).
- **Readers.** `Load(JObject)` of each type, with `JsonHelper` and, for components, `SerializedProperties.Load` after it. The catalog is read by a streaming reader that tolerates comments, trailing commas and unknown keys.
- **Writers.** `EditorAssetJsonSerializer.TrySerialize` is a `switch` on the asset type. It covers buttons mapping, Animation2D data, entities, worlds, player startup settings, materials (lit-diffuse, unlit-texture, material asset), particle effects, sprites, tile maps and tile sets, UI screens, static models, skeletons, animation clips, skinned meshes, textures, sounds, audio mixers and cutscenes. An asset of another type makes `SaveAsset` throw `InvalidOperationException` ("is not supported by the editor writer service"). `EditorAssetJsonSerializer` is internal; `EditorAssetWriterService.TrySerializeAsset` is the public door (the editor uses it for history snapshots).
- **Where a file is written.** `SaveDocument(fileName, root, source)` writes `Path.Combine(EngineEnvironment.ProjectPath, fileName)` with `JsonTextWriter` (indented) through `SafeFileWrite`, then raises `AssetSaved`, which is not raised when the write fails. The catalog is written by `EditorAssetCatalogService.Save` to `EngineEnvironment.ProjectPath/AssetInfos.json`, entries sorted by name with `StringComparer.OrdinalIgnoreCase`, homonyms in the order of `AssetCatalog.AssetInfos` (the sort is stable; [ADR-0633](../decisions/0633-the-asset-catalog-is-written-by-name.md)), through `SafeFileWrite` too, as are the project file, collision meshes and screen XAML ([ADR-0528](../decisions/0528-a-project-file-is-written-beside-the-old-one.md)).
- **Round trip of enums.** Writers write the member name (`ConvertToString`); readers parse a name or, as a side effect, a number (**D15**).
- **Components without a branch (D6).** `EditorEntityJsonSerializer.SaveComponentCore` falls to `default: SaveEntityComponent`, which writes only `id`, `name` and `type`. A component that reads keys in its `Load` without marking them `[SerializedProperty]` ([ADR-0118](../decisions/0118-serialized-properties-of-game-components.md)) and has no branch loses them at the first save, with no log.
- **Side effect of a write (D18).** Serializing a world copies the current local transform of each entity into its `InitialLocalTransform` (`entityReference.InitialLocalTransform.CopyFrom(...)`), including when the editor only takes a snapshot for its history. Writing a world also rewrites some camera values: see D32 in [the sprite review](../audits/retrodoc-review-sprites.md).
- **Versioning.** No version key in the catalog or in the asset files read here. A format change is handled by keeping the old key readable (for example `hud_classClass` is read and not written, the comment in the code cites [ADR-0077](../decisions/0077-the-world-inspector-edits-the-world-game-mode.md)); no migration step exists in this system.

## Asset pipeline

1. **Import** (`EditorAssetImportService.ImportFile`, called after the Content Browser copied the file): register the file (`EnsureFileAssetRegistered`), then by source: Tiled map (`TiledMapImporter`), model (`ReadModelForImport`: the glTF reader of the runtime, with an Assimp conversion to a temporary `.glb` for other formats), or nothing more. A rig becomes skeleton, clips and a skinned mesh; anything else becomes a static model with its materials and textures (`ImportTextureAssets`, `ImportTexture` writes the image file and a `.texture` wrapper through `CreateTextureWrapperDocument`).
2. **Catalog.** `EnsureAssetInfo` finds an entry by file name or creates one with a new random `Guid` (the name is the given name, else the file name without extension; the type is `InferAssetType`), and adds it through `EditorAssetCatalogService.Add`.
3. **Save.** The callers save the catalog (`EditorAssetCatalogService.Save`) once the import is done.
4. **Load at run time.** `AssetCatalog.Load`, then `Acquire<T>`, as in Data flows.

Source of a model import ([ADR-0513](../decisions/0513-an-imported-model-remembers-its-source-in-two-files.md)): `ImportFile` lists what it produced or reused in `LastImportProducts` (the source copy is not listed), and says for each whether it created the file, from the recording of `EditorCreatedPaths`. After each file, `FileOperationService.Import` turns a list that holds a `.staticModel` or a `.model` into a record with the hash of each product file (`ImportSourceStore.ComputeHash`: line endings ignored for the engine text files, bytes otherwise), and writes the records at the end of a successful import: `ImportSources.json` (shared) holds the products, `.casaeditor/import-sources.editor.json` (kept out of git by the line `import-sources.editor.json*` of `.casaeditor/.gitignore`; a `.gitignore` that is not UTF-8 is left alone and the path is not recorded) holds the full path of the original file. Neither file is a catalog entry. A record also holds `next_slot_index` after a reimport dropped the part with the highest slot number (see [the models architecture](models.md)). A file that cannot be read or has a newer `version` is left as it is and the import only warns; so is one with an element that is no object, a value of the wrong type, a repeated key, or a source or product listed twice with two contents (a strictly equal repetition is read once). The runtime reads neither file.

Replacing a set of files (`FileReplacement`, the write half of the model reimport). Unlike `SaveDocument`, it never writes into a final file and raises no `AssetSaved`:

1. The old and new content of every file that changes is copied to `.editor-trash/reimport/<id>/`, with `files.txt` that says which file each pair of copies is (nothing reads it back: after an editor stopped between two exchanges, the author puts the files back by hand; an added file is marked `added`, it has no `.old` copy). The editor gives `.editor-trash/reimport/` a `.gitignore` holding `*`, so git takes no copy. The copies of a replacement that was refused and left every file as it was are removed at once. `FileReplacement.DeleteKeptCopies` removes the others once the history that reads them is lost: when the editor exits (after the question that may cancel the exit) and when a project is loaded ([ADR-0525](../decisions/0525-the-copies-of-a-reimport-live-as-long-as-the-history.md)). It deletes only the files this editor wrote, never through a link, and leaves those of another editor, those of an editor that stopped, those an error message gave the author, a copy whose content changed, and every copy of a replacement whose exchange of files did not end. A content that is already in place is not written.
2. Each new content is written beside its file as `<name>.<guid>.tmp` and forced to disk, then exchanged with it by a move (`SafeFileWrite`, which `ImportSourceStore` also uses; [ADR-0528](../decisions/0528-a-project-file-is-written-beside-the-old-one.md)). `ImportSources.json`, then `AssetInfos.json`, go last; when `next_slot_index` rises, `ImportSources.json` is also written first with that number alone reserved, so an editor killed between the files and the records does not hand it out again.
3. When a write fails, the files already exchanged are put back in the reverse order and the catalog in memory is not touched; a file that cannot be put back is named with its kept copy. Added catalog entries enter the catalog in memory only after every file is in place.
4. Undo and redo use the kept copies, never the source, with the same all or nothing write. They are refused, naming the file, when a file differs from what the replacement left. `AssetInfos.json` and `ImportSources.json` changed since by something else are not refused: only the entries and the record of the replacement are taken out or put back. They are refused when that record itself changed since.

An editor killed during step 2 leaves no half written file, but some files may be old and others new; the kept copies stay in `.editor-trash`.

Names of imported files: `ImportTexture` names the image entry `<model>_<file name>` and the wrapper `<model>_<file name without extension>`; images, skeletons, clips and materials get a name that is free on disk (the overloads of `CreateUniqueImportedFileName` that take the target folder: skeletons, clips and materials call one directly, and every caller of `ImportTexture` and `ImportTextureCube` passes `true` for `avoidExistingDestinationFileCollisions`). An image embedded in a model has no source file: it is looked for in the destination folder like an image from elsewhere, and a different content takes a new name. A model import writes its `.staticModel` and `.material` files, and a Tiled import its `.tileset` and `.tileMap`, through `SaveImportedDocument`: the file of that name or of its numbered copies that holds the same document, id and name aside, is reused and not written (a `.material` only when the model imported again already uses it, `FindMaterialsOfTheSameModel`); a rig import writes its `.skeleton`, `.skeletonAnim` and `.model` the same way (skeletons and clips only reused by the model of the same geometry, `FindAnimationAssetsOfTheSameModel`) and its converted `.glb` through `SaveConvertedGeometry`, which compares the bytes (a `.gltf` rig that cites other files is packed into that `.glb` by `GltfExternalFiles.PackIntoGlb`, [ADR-0517](../decisions/0517-a-gltf-that-cites-other-files-gives-a-rig-one-packed-glb.md)); else the document takes a free name on disk (`_2`, `_3`...), and the asset name takes the same number. For a 2D image, a name is also refused when its wrapper (the image path with the extension changed to `.texture`) exists and samples another image, or cannot be read (`IsTextureWrapperOfAnotherImage`), so `wood.jpg` imported from elsewhere next to `wood.png` becomes `wood_2.jpg` with its own `wood_2.texture`. An image already in the destination folder is never renamed: when the wrapper of its base name samples another image, the import reuses the catalogued `.texture` of the folder that already samples it, else gives only the wrapper a free name (`FindTextureWrapperOf`, `GetFreeTextureWrapperPath`), so importing it again adds nothing. `ImportTexture` never writes a `.texture` that exists ([ADR-0532](../decisions/0532-an-import-never-rewrites-a-texture.md)): whether the image was copied, found or restored, a catalogued wrapper that samples it is returned; else `RegisterUncatalogedTextureWrapper` registers the wrapper of the base name under its own, still free, id; else the new wrapper takes a free name. A new wrapper gets the `AnisotropicWrap` sampler. An image from elsewhere is first looked for in the destination folder, under its name and its numbered suite, lengths compared before bytes (`FindIdenticalImage`): an identical file is reused with the `.texture` that samples it, which is not rewritten; a different content takes a new name and nothing is overwritten. Cube textures have no wrapper and keep taking a new name.

Defects of [the review](../audits/retrodoc-review-assets.md) in this flow:

- **D16.** `ImportFile` registers the destination file before it reads the source (`catalogChanged = EnsureFileAssetRegistered(...)`). A model source of which no model is made sets `LastModelImportRefusal`, and an exception may leave the import halfway. The Content Browser handles both per file (`FileOperationService.DiscardFileImport`, [ADR-0526](../decisions/0526-an-import-keeps-the-files-that-can-be-imported.md)): it takes back the files that file wrote and the catalog entries it added, and imports the others. A caller of `ImportFile` that does neither keeps them.
- **D3** (catalog messages) is in Errors.
- **D22.** A folder imported through the Content Browser is copied by `CopyDirectory` with no call to `ImportFile` and no `EnsureFileAssetRegistered` for its files: they get no catalog entry and no id, so they cannot be acquired, and no Tiled map or model of the folder is converted. The import dialog picks files only; a folder arrives by an operating-system drop (`FileOperationService.Import`).

## Asset dependency index

`AssetDependencyIndex` (`CasaEngine.EditorServices/Dependencies/`, ADR-0603) tells which files and script assemblies cite an asset. It reads no format: it looks for the catalogue ids (certain) and for quoted names and file names (probable) in every text file of the project, and follows the files named beside the citing one. The runtime does not know it and it writes nothing.

- `Compute(catalogue, assemblies)` returns an immutable `AssetDependencyGraph` (`UsersOf`, `Reached`, `UnreadableFiles`). It can be long: call it away from the interface thread. Calls on one index are serialised.
- What each file said is kept with its size and last write date. A later call reads only the new and changed files; a catalogue change reads nothing again. A file rewritten with the same size and date is not seen. An unreadable file is listed and tried again.
- Measured on 2027-01-01 (24 processors, SSD) on a fabricated project of 25 001 files, 1.8 GB, 24 400 assets, 435 MB of them text: 1.2 to 1.4 s for the first computation of files the system had already read, and 11 to 13 s for files just written and never read, where only opening and reading them, without any parsing, takes 10.9 s. A second computation takes 0.3 to 0.5 s. The index holds about 400 MB of memory on that project.
- Limits: the strings of custom attributes of an assembly and texts that are not quoted are not read; a name built by code is not found.

## Errors

| Situation | What happens | Site |
|---|---|---|
| Catalog root is not an object | `InvalidDataException` naming the file | `AssetCatalog.ParseAssetInfos` |
| Entry without `id` | `InvalidDataException` naming the file | `AssetCatalog.ReadAssetInfo` |
| Id shared by two different assets | `InvalidDataException` with the file and both assets; two equal entries give one, with a warning. The entries already read stay, `IsLoaded` is false | `AssetCatalog.AddReadEntry` |
| Unreadable id | `FormatException`, no file name (**D3**) | `ReadAssetInfo` |
| `asset_infos` not a list | `InvalidDataException` with the file | `ParseAssetInfos` |
| No loader, no catalog entry | `InvalidOperationException` with the type or id | `AssetContentManager.LoadNew` |
| Loader returns `null` | `InvalidOperationException` with the full path | `LoadNew` |
| `AssetLoader<T>` fails to read | The exception is logged as `Can't load asset <path>` with the cause and `null` is returned | `AssetLoader<T>.LoadAsset` |
| Loader throws (`CollisionTriangleMeshLoader`, `CameraTrackAssetLoader`, `TextureCubeLoader`, `BitmapFontLoader`) | The exception reaches the caller of `Acquire`; the cube map and font loaders name the file | the loaders |
| Missing or wrong value read by `ReadRequired` | `InvalidDataException` that names the key, the value and the object | `JsonHelper` |
| Missing or wrong value read by `ReadOptional` | Default value and a warning that names the key and the object | `JsonHelper` |
| Missing JSON key read by another `JsonHelper` reader | `NullReferenceException` or `ArgumentNullException`, no key in the message (**D1**, not yet converted); the same cause in the sprites and input reviews (the camera and environment readers name their keys, ADR-0500) | `JsonHelper` |
| Unreadable marked property | Logged with type, key and object; the value is kept | `SerializedProperties.Load` |
| Invalid marked property declaration | `InvalidOperationException` at the first use of the type | `SerializedProperties.BuildMembers` |
| Unknown component type | Logged with name and id; the node is kept as `UnresolvedComponent` ([ADR-0119](../decisions/0119-unresolved-components-are-kept.md)) | `ElementFactory.LoadComponent` |
| Unknown `type` in `Create` | `ArgumentException` | `ElementFactory.Create` |
| Writer for an unsupported type | `InvalidOperationException` | `EditorAssetWriterService.SaveAsset` |
| `.texture` document cannot be read | `error` string `Cannot read texture '<path>': <message>`, warning in the log | `TextureAssetDocument.TryLoad` |
| Disposed handle read | `ObjectDisposedException` | `AssetHandle<T>.Asset` |
| Image opened read-write | `new FileStream(fileName, FileMode.Open)` in `Texture2DLoader` and `EffectLoader` opens for reading and writing (checked on .NET 10, not on the project runtime), so a read-only file fails (**D10**) | the two loaders |

Exceptions in `Acquire` are not caught by the manager: nothing is cached for a failed load.

## Extension points

- **A new asset type loaded by `Acquire<T>`.** A type that implements `ISerializable` and has a public parameterless constructor: register `new AssetLoader<T>()` in `AssetLoaderRegistry.RegisterLoaders`. `RegisterAssetLoader` uses `Dictionary.Add`: a second loader for the same type throws. A binary or non-JSON file: implement `IAssetLoader`.
- **A new component type.** Derive from `EntityComponent`, give it `Load(JObject)` or mark properties with `[SerializedProperty]`; `ElementFactory` finds it by its short name. The editor needs a branch in `EditorEntityJsonSerializer` for any key that is not a marked property (D6).
- **A new writer.** Add a `case` to `EditorAssetJsonSerializer.TrySerialize`, and its `Save...` method. The `EditorAssetSaveSource` enum names the panel that saves.
- **A custom resolver.** `EngineRuntimeContext.ResolveAssetInfo` and `ResolveAssetInfoByFileName` replace the static catalog for a manager (used by the handle tests).
- **A new importer branch.** `EditorAssetImportService.ImportFile`, before the model branch.

## Performance constraints

- No asset code runs per frame in the code read: `StaticModelComponent` acquires in `InitializeWithWorld` and releases in `Detach`, and `CollectUnreferenced` runs at world changes.
- The catalog parse is one pass over a byte array with `Utf8JsonReader` (the review names commit `78f875bfe`, "Stream-parse the asset catalog", as the likely origin of the split, to be confirmed: X2). `AssetInfo.Load(JObject)` is the older Newtonsoft reader and no caller by name was found.
- Loaders are synchronous; no streaming of assets exists (audio streaming resolves a full path through `ResolveAssetFullPath`).
- LINQ and per-call allocations exist in load, editor and device-reset code (`IsFileSupported`, `ToArray()`, `Select`), which AGENTS.md section 9.3 allows outside the hot paths listed there.
- A mipmap chain: CPU read-back and upload at load time, see [texture-mipmaps.md](../engine/texture-mipmaps.md).

## Patterns in use

- **Static registry:** `AssetCatalog`, `AssetLoaderRegistry`, `ElementFactory`.
- **Reference counting with deferred collection:** `AssetLease` and `AssetHandle<T>` in `AssetContentManager` ([ADR-0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md), [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)).
- **Generic loader:** `AssetLoader<T> where T : ISerializable, new()`.
- **Attribute plus reflection:** `[SerializedProperty]` read by `SerializedProperties` and written by `EditorSerializedPropertyWriter` (cached members per type).
- **Type switch writer:** `EditorAssetJsonSerializer.TrySerialize`.
- **Static service with events:** `EditorAssetCatalogService`, `EditorAssetWriterService`.
- **Document model without UI:** `TextureAssetDocument`, tested without a window.

Duplicates stated by [the review](../audits/retrodoc-review-assets.md), as facts:

- **X1.** The mipmap chain is built by two copies of the same code: `Texture2DLoader.CreateMipmappedTexture` and `Texture.CreateMipmappedTexture`.
- **X2.** A catalog entry has two readers: `AssetCatalog.ReadAssetInfo` and `AssetInfo.Load(JObject)`. The rule "name absent: file name without extension; type absent: extension" is written in `AssetCatalog.NormalizeAssetInfo`, `EditorAssetImportService.EnsureAssetInfo` and `EditorJsonSaveHelper.SaveAssetInfo` as well.
- **X4.** Seven dedicated JSON loaders have the body of `AssetLoader<T>` (`AudioMixerAssetLoader`, `CutsceneAssetLoader`, `DialogueAssetLoader`, `EnvironmentAssetLoader`, `MaterialAssetLoader`, `ParticleEffectAssetLoader`, `SoundAssetLoader`).
- **X5.** The image view of the texture document (`TextureAssetDocumentPanel`) and of the generic preview (`AssetPreviewPanel`) are built twice, and both decode the image themselves, outside the content manager.
- **C1 (candidate).** The catalog is read with System.Text.Json and written with Newtonsoft; the other assets use Newtonsoft only.

## Related ADRs

- [0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md): counted handles and bitmap fonts.
- [0037](../decisions/0037-counted-handles-replace-load-and-categories.md): `Acquire`, `LoadCopy`, `Register`, `Replace`, no categories.
- [0101](../decisions/0101-the-texture-loader-can-build-a-mipmap-chain.md), [0124](../decisions/0124-a-texture-asset-can-ask-for-its-mipmap-chain.md): mipmap chain.
- [0513](../decisions/0513-an-imported-model-remembers-its-source-in-two-files.md): the source of an imported model.
- [0118](../decisions/0118-serialized-properties-of-game-components.md): `[SerializedProperty]`.
- [0119](../decisions/0119-unresolved-components-are-kept.md): unresolved components.
- [0120](../decisions/0120-preview-and-edit-documents-for-assets-without-one.md): documents for assets without an editor.
- [0297](../decisions/0297-a-project-effect-is-catalogued-as-its-source-and-loaded-from-a-derived-cache.md): effects catalogued as source.
- [0298](../decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md), [0299](../decisions/0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md), [0320](../decisions/0320-tooling-reads-a-static-model-through-the-import-read.md): the model import.
- [0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md): documents in the standard viewport.
