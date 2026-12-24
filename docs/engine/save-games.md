# Save games

> **Status:** Implemented
> **Verified against:** `fef8d7e74`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** The runtime `SaveGameService` that writes a game's `ISaveGameData` to named slots in a per-user folder, as JSON or binary, with defensive loading and typed results.
> **Code:** `CasaEngine/Framework/SaveGames/` (`SaveGameService`, `ISaveGameData`, `SaveGameArchive`, `SaveGameFormat`, `SaveGameSlotInfo`, `SaveGameLoadResult`, `SaveGameSaveResult`, `SaveGameFileStorage`, `SaveGameEnvelope`, `JsonSaveGameArchive`, `BinarySaveGameArchive`, `SaveGameNames`, `Crc32`), `CasaEngine/Framework/Application/GameSettings.cs` (`GameSettings.SaveGames`), `CasaEngine.Demos/Demos/SaveGameDemo.cs`

Defects found by [the review](../audits/retrodoc-review-save-games-guide.md) that touch this behaviour are in [Limitations](#limitations). The decision record is [ADR-0044](../decisions/0044-runtime-save-games.md).

## Objective

A generic runtime service that saves the player's game to named slots and loads it back. The game fills a save object, the service writes it to a slot file in a per-user folder, in readable JSON or compact binary. The service lives in the runtime (`CasaEngine/Framework/SaveGames`); it has no editor part and exposes no entity component.

The design follows the pattern of Unreal's `USaveGame`, Godot's `user://` and Unity's `persistentDataPath` (class comments of `SaveGameService` and `ISaveGameData`; the reasons are in [ADR-0044](../decisions/0044-runtime-save-games.md)). Step by step, with the demo: [tutorial](../tutorials/save-game.md).

## Concepts

- **Save object**: a class of the game that implements `ISaveGameData`. Its single `Serialize(SaveGameArchive)` method runs in both directions: each `archive.Value(name, ref field)` writes the field when saving and overwrites it when loading (`SaveGameArchive.IsLoading` tells which).
- **Slot**: a name for one save. One slot is one file `<slot>.sav`, written whole.
- **Data version**: `ISaveGameData.LatestDataVersion` is the version this build writes. A file keeps the version it was written with, and `SaveGameArchive.DataVersion` gives it back while loading, so `Serialize` can read an older layout. A file written by a newer version is refused.
- **Container version**: the version of the file wrapper itself (`SaveGameEnvelope.CurrentContainerVersion`, 1). An unknown one gives `UnsupportedContainer`.
- **Metadata**: optional plain-text key and value pairs stored in the header, readable by `ListSlots` without decoding the data (for a save date or a location name).
- **Format**: `SaveGameFormat.Json` (readable, for debugging) or `SaveGameFormat.Binary` (compact, for the shipped game). Loading detects the format by itself.

## Features

- Save, load, test, delete and list named slots (`SaveGameService.Save`, `TryLoad<T>`, `Exists`, `Delete`, `ListSlots`).
- Two formats from the same `Serialize` method. Writing the same object twice gives the same bytes in both formats (metadata is written in ordinal key order).
- Replace-on-write: the content is written to a temporary file in the same folder, flushed to disk, then moved over the slot. A failed write keeps the previous content (`SaveGameFileStorage.Write`).
- Typed results instead of exceptions for every file problem; each failure is logged with the slot file path and its cause, except `NotFound`, which `TryLoad` and `Delete` do not log.
- Defensive loading: the file never names the type to create, sizes are checked before any allocation, and the object returned is never half filled.
- Data versioning, with a refusal of files written by a newer build.
- Slot headers (format, data version, metadata, last write time) without decoding the data, and unreadable slots flagged with their reason.
- Value types: `bool`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `float`, `string`, and fixed-length arrays of `byte`, `short`, `ushort`, `int`, `uint` and `long`; nested objects with `BeginObject` / `EndObject`, at most `SaveGameArchive.MaxObjectDepth` (32) deep.

## Prerequisites

- With `GameSettings.SaveGames` (the default folder): a valid `GameSettings.ProjectSettings.ProjectName`. It names the folder, it is not sanitized, and a default, empty or invalid name throws `InvalidOperationException` at the first call that needs the folder. A valid name is 1 to 64 ASCII letters, digits, spaces, `_` and `-`, starting with a letter or a digit, not ending with a space, and not a Windows reserved device name (`SaveGameNames.IsValidProjectFolderName`; the default value of the project name is the text `Project name undefined`, `SaveGameFileStorage`).
- With your own folder: nothing, see [Configuration](#configuration).
- A save class of the game that implements `ISaveGameData` and has a public parameterless constructor (`TryLoad<T>` requires `where T : ISaveGameData, new()`).

## Configuration

### Where files go

- `GameSettings.SaveGames`: `LocalApplicationData/<ProjectName>/SaveGames/<slot>.sav`. The folder is resolved at the first I/O call, not at construction, then kept.
- Another folder: `new SaveGameService(folderPath)` (public; a relative path is made absolute at construction; an empty path throws `ArgumentException`). Nothing is created on disk until the first save. `SaveGameDemo` does this, with a `SaveGames` folder beside the executable.
- The folder is created by the first `Save`. A missing folder is an empty list for `ListSlots` and is not created by it.
- Played in the editor, a game does not use this folder: `GameSettings.SaveGames` writes in `LocalApplicationData/<ProjectName>.editor-play-<key>/SaveGames`, one folder per project directory, for as long as the editor runs ([play in the editor](../editor/play-in-editor.md#save-games-of-a-play-session), [ADR-0454](../decisions/0454-a-game-played-in-the-editor-leaves-the-real-saves-and-the-mute-alone.md)). The launcher and exported games are unchanged. A service built on a folder you choose is not redirected.

### Slot names

A slot name matches `\A[a-z0-9_-]{1,32}\z` and is not a Windows reserved device name (`CON`, `PRN`, `AUX`, `NUL`, `COM1` to `COM9`, `LPT1` to `LPT9`, compared without regard to case) (`SaveGameNames`). The pattern uses `\A` and `\z`, not `^` and `$`, so that `"slot\n"` is refused. A refused name throws `ArgumentException`; names are never sanitized.

### Size

`SaveGameService.MaxSlotSizeBytes` is 1 MiB. `Save` refuses a larger file before writing it, and a load refuses a larger file before allocating.

### JSON format

```json
{
  "container": "casaengine-savegame",
  "containerVersion": 1,
  "dataVersion": 1,
  "metadata": {},
  "data": {
    "x": 4.08089542388916,
    "z": 0.0
  }
}
```

This is the file `SaveGameDemo` wrote on replay (see [Verified examples](#verified-examples)). The file is UTF-8 without BOM. Integers are written as integers; a float is written as the exact `double` of its value so that it reads back bit for bit. The JSON format finds fields by name, has no checksum, and is meant for debugging and hand editing (`SaveGameFormat.Json`, `JsonSaveGameArchive`).

### Binary format

Magic `CESG`, container version (int32), data version (int32), metadata count and pairs, then the positional little-endian payload, then a CRC-32 over every byte before it. Field names are not stored, so the calls of `Serialize` must be the same, in the same order, in both directions (`BinarySaveGameArchive`, `Crc32`). The CRC-32 exists only in the binary format.

## Required components

Not applicable: the service is not an entity component. The engine instance is the static property `GameSettings.SaveGames`.

## Visible lifecycle

1. `GameSettings.SaveGames` is created with the static class. Creating it touches no disk and reads no project setting.
2. The first call that needs the folder (`Save`, `TryLoad`, `Exists`, `Delete`, `ListSlots`) resolves it. With the default folder this is the moment the project name is read and checked.
3. Every call is synchronous and runs on the caller's thread. `Save` serializes in memory, checks the size, then writes by replacement. `TryLoad` reads the whole file, checks the container, then decodes into a new object.
4. The service holds no state between calls and no open file. A temporary file left by a crash during a write is never cleaned up.

## C# usage

Namespace `CasaEngine.Framework.SaveGames`.

The save object and the three calls of a game that saves a position come from `CasaEngine.Demos/Demos/SaveGameDemo.cs` (`CubeSave`, `SaveGame`, `LoadGame`, `DeleteSave`), a demo that compiles:

```csharp
private sealed class CubeSave : ISaveGameData
{
    public float X;
    public float Z;

    // Increase it when the fields or their order change.
    public int LatestDataVersion => 1;

    public void Serialize(SaveGameArchive archive)
    {
        archive.Value("x", ref X);
        archive.Value("z", ref Z);
    }
}

// Save, in a service built on an explicit folder: new SaveGameService(folder)
SaveGameSaveResult saved = _saves.Save("demo", save, SaveGameFormat.Json);
if (saved.Status != SaveGameSaveStatus.Saved) { /* logged by the service; the old save stays */ }

// Load: the object is new, or the status says why not.
SaveGameLoadResult loaded = _saves.TryLoad("demo", out CubeSave data);
if (loaded.Status != SaveGameLoadStatus.Loaded) { /* already logged */ }

// Delete
SaveGameSaveResult deleted = _saves.Delete("demo");
```

A game normally uses the engine instance instead of its own: `GameSettings.SaveGames.Save("slot1", mySave, SaveGameFormat.Binary, metadata)`. `metadata` is an optional `IReadOnlyDictionary<string, string>`. The engine instance and an instance built on a folder are used the same way; the parameterless constructor of `SaveGameService` is `internal`.

Listing slots, from the test `ListSlots_ReturnsEverySlotWithItsHeaderAndMetadata` in `CasaEngine.Tests/SaveGames/SaveGameServiceTests.cs`:

```csharp
IReadOnlyList<SaveGameSlotInfo> slots = _service.ListSlots();
// each slot: Name, IsReadable, Status, Message, Format, DataVersion, Metadata, LastWriteTimeUtc
```

Slots come back in ordinal name order. A slot that cannot be read has `IsReadable` false and its reason in `Status` and `Message`.

Fixed-length arrays and nested objects (not compiled as such; the same calls are exercised by `AllValuesSaveGameData` in `CasaEngine.Tests/SaveGames/SaveGameFormatTestSupport.cs`):

```csharp
archive.BeginObject("progress");
archive.Value("flags", Flags);          // uint[] of a fixed length: a file with another length is refused
archive.EndObject();

if (archive.DataVersion >= 2)
{
    // fields added in data version 2 go here
}
```

## Verified examples

- `SaveGameDemo` (demo "Save game demo", `CasaEngine.Demos/Demos/SaveGameDemo.cs`): save, load and delete of a one-slot position, replayed on 2026-12-23 from a copy of the built `CasaEngine.Demos` output, with keys sent to the window. It wrote `SaveGames/demo.sav` beside the executable, read it back at the next start and after F9, and deleted it with Delete. The sequence is in the [tutorial](../tutorials/save-game.md).
- Not run in the demo: `ListSlots`, metadata, `SaveGameFormat.Binary`. They are covered by the unit tests of `CasaEngine.Tests/SaveGames/` (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.SaveGames"`: 364 passed, 0 failed, on 2026-12-23).
- The demo shows a lamp that is green while the slot file exists. On replay the lamp stayed grey at start although `demo.sav` existed, when the file held a position outside the ground; see [D4 of the review](../audits/retrodoc-review-save-games-guide.md) and the [tutorial](../tutorials/save-game.md).

## Editor integration

Not applicable: the system has no editor tool, panel or asset type, and no component to add to an entity (the review, answers 6 and 7, found none).

## Constraints

- Call the same `Value` calls, in the same order, in both directions. The binary format is positional; only JSON finds fields by name. Field names are unique inside one object.
- Increase `LatestDataVersion` when the fields or their order change, and branch on `archive.DataVersion` to read an older layout. A negative `LatestDataVersion` throws `ArgumentOutOfRangeException`.
- Trust model: the CRC-32 of the binary format detects accidental corruption only. Save files are not authenticated, in either format. The archive guarantees each value's shape and the range of its C# type, nothing more.
- **The game validates what every value means** (ids, indices, counters, coordinates) after `Loaded` and **before** touching its live state, then applies the object as a whole or not at all.
- Metadata is untrusted plain text: bound its length when displaying it, and display it with MGUI's inline formatting disabled (`SaveGameSlotInfo`). A metadata value must not be null.
- Call the service from the game's own thread: it is synchronous and not thread-safe.

### Results

- `Save` returns `Saved`, `TooLarge` (above `MaxSlotSizeBytes`), `InvalidData` (a refused value: a non-finite float, a null string, an unpaired surrogate) or `IoError`. Nothing is written unless the result is `Saved`.
- `TryLoad` returns `Loaded`, `NotFound`, `TooLarge`, `Corrupted` (binary truncated or CRC-32 mismatch), `UnsupportedContainer`, `NewerDataVersion`, `InvalidData` (the message names the field) or `IoError`. `data` is `default` for every result other than `Loaded`. `SaveGameLoadResult.IsLoaded` is true only for `Loaded`.
- `Delete` returns `Deleted`, `NotFound` or `IoError`. `NotFound` is not logged; every other failure is. The `NotFound` result of `TryLoad` is not logged either.
- `ListSlots` never throws for a file problem: an unreadable slot is listed with its reason, a slot deleted meanwhile is skipped, and a folder that cannot be listed gives an empty list (logged).

## Limitations

- Synchronous API; no encryption, compression, cloud saves or file authentication. One storage backend (files), one local user.
- The replace-on-write keeps either the old or the new content as far as the file system guarantees it. The durability of the rename itself is not guaranteed (the folder is not synchronized after `File.Move`, `SaveGameFileStorage`). Orphaned `.tmp` files are not cleaned up ([ADR-0044](../decisions/0044-runtime-save-games.md) defers that cleanup).
- `ListSlots` omits a file that `Exists` and `TryLoad` may still find (D1): it lists only files whose extension is exactly `.sav` in lower case and whose name passes the slot rule, so a file renamed by hand to `upper.SAV` or `Upper.sav` is left out, while `Exists` and `TryLoad` build the path as `<slot>.sav` and do not refuse it. Not checked here on a case-insensitive file system. See [the review](../audits/retrodoc-review-save-games-guide.md).
- For a slot the file system refuses to open (locked file, access denied), each `ListSlots` writes two error lines to the log: one for the last-write time and one for the read (D2). See [the review](../audits/retrodoc-review-save-games-guide.md).
- `Delete` and `Exists` decide that a slot is absent from `File.Exists` alone, without logging (D3): `SaveGameSaveResult` documents `IoError` for a locked or access-denied file, `Delete` can only return it for an exception thrown by `File.Delete`. Whether `File.Exists` answers `false` for an unreadable folder was not checked here. See [the review](../audits/retrodoc-review-save-games-guide.md).
- The lamp of `SaveGameDemo` does not always say whether the file exists (D4). See [the review](../audits/retrodoc-review-save-games-guide.md).
- Three duplicates of logic are listed by the review (X1 to X3: surrogate check, bounded string read, reserved device names); none changes the behaviour described here.
- The behaviours of D1, D2 and D3 on the file system (case, locks, permissions) were not exercised on a real file system; the case of D4 was.

## Performance

- Not for the hot path: the API is synchronous and does file I/O. Call it on a key press or at a checkpoint, as the demo does ("they run on a key press, never every frame", `SaveGameDemo.Update`).
- A save serializes the whole object in memory, then writes it and flushes it to disk (`Stream.Flush(flushToDisk: true)`); a load reads the whole file. The cost grows with the file size, which is capped at 1 MiB.
- `ListSlots` reads every slot file in full to decode its header (`SaveGameService.ReadSlotInfo` calls `TryRead`): its cost grows with the number and size of the slots. No measurement was made.

## Common errors

- Passing a slot name with an upper-case letter, a dot or a space: `ArgumentException` ("Invalid save-game slot name…").
- Using `GameSettings.SaveGames` in a project whose `ProjectName` was never set or has a character outside the allowed set: `InvalidOperationException` at the first call, never a silent fallback.
- Writing a JSON field name twice in one object: `ArgumentException` (the binary format cannot detect it). Leaving a `BeginObject` open: `InvalidOperationException`.
- Reading a fixed-length array with another length than the file's: `InvalidData` on load, naming the field.
- Applying a loaded object without checking its values: the archive only checks types and ranges. `SaveGameDemo.LoadGame` shows the check.
- Letting an exception out of your own `Serialize`: it propagates to the caller of `Save` or `TryLoad`; only the archive's data errors become results.

## Links

- Tutorial: [save-game.md](../tutorials/save-game.md).
- Decision: [ADR-0044](../decisions/0044-runtime-save-games.md).
- Review: [retrodoc-review-save-games-guide.md](../audits/retrodoc-review-save-games-guide.md).
- Where `GameSettings.SaveGames` lives: [application-and-game-loop.md](application-and-game-loop.md).
- Demo: `CasaEngine.Demos/Demos/SaveGameDemo.cs`; tests: `CasaEngine.Tests/SaveGames/`.
