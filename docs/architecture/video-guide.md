# Video architecture

> **Status:** Implemented
> **Verified against:** `4696b8f74`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How a `.mdecvideo` film goes from the file to a texture: container, the two decoder stages, the player and its clock (summed time or played audio position), threads, memory, and the three hosts (world sprite, view background, MGUI element). The decoder rules are in [video.md](../engine/video.md).
> **Code:** `CasaEngine/Framework/Video/` (`MdecVideoAsset`, `MdecVideoAssetLoader`, `MdecVideoPlayer`, `Mdec/MdecBitstreamDecoder`, `Mdec/MdecFrameDecoder`, `Mdec/MdecBitReader`), `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs`, `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs`, `CasaEngine/Framework/UI/UIRoot.cs`, `CasaEngine/Framework/UI/DataDrivenScreen.cs`, `CasaEngine/Framework/Scene/World/World.cs` (view background), `MGUI/MGUI.Core/UI/MGVideo.cs`, `MGUI/MGUI.Shared/Assets/IUIVideo.cs`

## Solutions and projects

- `CasaEngine` (runtime, `CasaEngine.MonoGame.sln`): the whole video system. `Framework/Video/` holds 3 files (asset, loader, player) and `Framework/Video/Mdec/` 3 files (the two decoders and the bit reader).
- `MGUI/` (git submodule): `MGVideo` and the `IUIVideo` interface. MGUI knows nothing about MDEC.
- `CasaEngine.EditorServices`: writes the `VideoSpriteComponent` node when the editor saves (`EditorEntityJsonSerializer.SaveVideoSpriteComponent`). Nothing else of the editor reads a video.
- `CasaEngine.Tests/Video/`: decoder, container, player and host tests; they use a test encoder (`MdecTestEncoder`, `MdecTestContainerWriter`) that is not part of the runtime.

## Runtime and editor boundary

Everything that plays a video is in the runtime project. The editor has no asset panel for `.mdecvideo` and no encoder; the repository contains no tool that writes a container outside the tests. The editor's only link is the save of the component and the cut-scene action catalogue.

## Dependencies

```mermaid
flowchart LR
    File[".mdecvideo file"] --> Asset["MdecVideoAsset (header + offsets)"]
    Asset --> Player["MdecVideoPlayer"]
    File --> Player
    Player --> BS["MdecBitstreamDecoder (BS to words)"]
    BS --> FD["MdecFrameDecoder (words to RGBA)"]
    FD --> Tex["Texture2D"]
    Audio["AudioService streaming voice"] <--> Player
    Tex --> VSC["VideoSpriteComponent"]
    Tex --> MGV["MGVideo via CasaUIAssetProvider"]
    VSC --> SR["SpriteRendererComponent / ViewBackgroundRendererComponent"]
```

The player depends on `AudioService` (`CasaEngine.Framework.Audio`), `WavStreamReader` and `BoundedReadStream` (audio streaming), MonoGame's `Texture2D`, and MGUI's `IUIVideo`. `VideoSpriteComponent` depends on the player, `AssetContentManager`, `AssetCatalog`, `SpriteRendererComponent` and `World`. Dependents found by `rg`: `CasaUIAssetProvider`, `DataDrivenScreen` (stops the sound of skipped or disposed elements), the camera track (`CameraTrackComponent`, `CameraTrackAsset`) and the cut-scene video actions. CodeGraph was not used; the dependents list comes from `rg`, so it is not proof that no other dependent exists.

## Responsibilities

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the BS frame format and its halfword bit reader, the DC and AC codes with the MDEC words, dequantisation with the zig-zag scan, the integer IDCT, and the YCbCr to RGB conversion with the macroblock order). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S21. The code is written from the public psx-spx description, not from a decompilation; where psx-spx is silent the choice is named "engine choice" in [video.md](../engine/video.md#10-sources-and-conventions). The `.mdecvideo` container and the frame rate fraction are the engine's own format, not a console format.

| Type | Duty |
|---|---|
| `MdecVideoAsset` (`Framework/Video/MdecVideoAsset.cs`) | Reads and validates the 32-byte header, the offset table and the format of the audio section. Does not read frames. |
| `MdecVideoAssetLoader` | `IAssetLoader` for `.mdecvideo`; calls `MdecVideoAsset.Load`. Registered in `AssetLoaderRegistry`. |
| `MdecVideoPlayer` | Holds the file open, owns the texture, buffers, clock and audio voice. Implements `IUIVideo`. |
| `MdecBitstreamDecoder` (static) | First stage: BS frame (header, DC and AC codes) to 16-bit MDEC words. |
| `MdecFrameDecoder` (static) | Second stage: words to RGBA: dequantisation, IDCT, colour conversion, macroblock placement and cropping. |
| `MdecBitReader` (`internal ref struct`) | Reads bits from little-endian halfwords, MSB first. |
| `VideoSpriteComponent` | World host: resolves the asset, owns one player, advances it, draws or submits it. |
| `CasaUIAssetProvider.TryCreateVideo` | UI host: resolves the asset by name, shares one asset handle per name, creates one player per element. |
| `MGVideo` (MGUI) | Element: advances the player, applies its texture, raises `Ended` and `Skipped`, disposes it. |

## Entry points

- Asset: `AssetLoaderRegistry` registers `MdecVideoAssetLoader` for `typeof(MdecVideoAsset)` (`AssetLoaderRegistry.cs`); callers use `AssetContentManager.Acquire<MdecVideoAsset>(id)`.
- World: `VideoSpriteComponent.Load` (JSON), then `InitializeWithWorld` (creates the player), then `Play`.
- UI: `MGVideo.UpdateActualSource` calls `IUIAssetProvider.TryCreateVideo(SourceName, ...)`; the engine implementation is `CasaUIAssetProvider.TryCreateVideo`. `UIRoot` fills the provider's `AudioService` from `game.AudioSystemComponent?.Service`.
- Skip: `UIRoot.SkipVideosOfTopScreen` asks the top `DataDrivenScreen` to `SkipVideos`.

## Lifecycles

**Asset.** `Load` opens a `FileStream`, reads the header, validates every field, reads the table, checks the audio section as a WAV header, and closes the stream. Held through an `AssetHandle<MdecVideoAsset>`.

**Player.** The constructor computes `_endTicks` with `Int128`, allocates `_frameBuffer` (longest frame), `_words` (`MdecBitstreamDecoder.MaxWordCount`) and `_rgba`, creates the `Texture2D`, opens the file, decodes frame 0 (`ShowFrame(0)`), and creates the audio voice if the video did not end. Any exception in the constructor releases what was created, then rethrows. `Advance` moves the clock and shows the frame due. `Restart` stops the audio, zeroes the clock, shows frame 0 and creates the audio again. `Dispose` stops the audio, disposes the reader, the file and the texture, then calls the `disposed` callback.

**Component.** See the lifecycle list in [the guide](../engine/video-guide.md#visible-lifecycle). `OnEnable` and `OnDisable` register and unregister the view background and stop or restart the film ([ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md)). `Detach` and `Dispose` call `ReleaseVideo`.

**UI element.** `MGVideo` disposes its player when `SourceName` changes and in `Dispose`. `CasaUIAssetProvider` keeps the players it created (`_createdVideos`) and records them in a creation scope, so a screen that fails to load can dispose them; the provider owns the voice of each player (it passes itself as the sound owner).

## Update and render order

- The clock is advanced by the host: `VideoSpriteComponent.Update` (game time scaled, converted to ticks) and `MGVideo.UpdateSelf` (frame elapsed time). The player never advances itself.
- World sprite: `VideoSpriteComponent.Draw` calls `SpriteRendererComponent.DrawSprite` with `ignoresDepth: true`, with or without a `drawOrder` argument. The sprite is then ordered by the sprite renderer (Z, then `draw_order`; see [static-sprite-component.md](../engine/static-sprite-component.md#draw-order-of-sprites-of-equal-depth)).
- View background: `World.Draw` calls `SubmitViewBackground` at the start of each view; the first registered background whose entity is visible in the hierarchy and has a picture is submitted to `ViewBackgroundRendererComponent`, which draws it before the scene.
- The component's `Draw` does not call `base.Draw`: child scene components are not drawn. See [the review of the world and entities](../audits/retrodoc-review-world-and-entities.md) (D10).
- The order between a cut-scene's update and the component's update is the cut-scene system's (S22), not described here.

## Data flows

1. `ShowFrame(frame)` seeks the file to `GetFrameOffset(frame)` and reads `GetFrameLength(frame)` bytes into `_frameBuffer` (`ReadExactly`).
2. `MdecBitstreamDecoder.Decode(frame, frameIndex, macroblockCount, words)` returns a word count.
3. `MdecFrameDecoder.Decode(words, frameIndex, width, height, rgba)` fills `_rgba`.
4. `Texture2D.SetData(_rgba)`; `_currentFrame` and `DecodedFrameCount` update.
5. The host draws `Texture` (component) or `CurrentImage` (MGUI).

### Clock

The visible clock rules (summed time, sound as the clock, fallbacks, end of the film) are in [video.md](../engine/video.md#3-player) (section 3) and [video.md](../engine/video.md#31-sound) (section 3.1). The mechanism:

- `Advance(TimeSpan)` returns at once for a disposed or ended player and for a time of zero or less.
- With no live voice, `_elapsedTicks += elapsed.Ticks`.
- With a live voice, `PaceOnAudio` tops up the voice queue (`FeedAudio`), reads the played position (`AudioService.TryGetPlayedFrames`, or `GetStreamPlayedFrames` when the backend has no exact count), converts it to ticks and raises `_elapsedTicks` to it when it is larger. The received time is not added.
- If `_elapsedTicks >= _endTicks`, the last frame is shown, `IsEnded` is set and the voice stops. Otherwise the frame is `floor(elapsed * numerator / (denominator * ticksPerSecond))` in `Int128`.

The first `Advance` with positive time starts the voice (`_audioStartPending`).

## Memory and ownership

- The player allocates its buffers once in the constructor and reuses them. The decoders write into the caller's spans and use `stackalloc` (384 `int` coefficients and a 64-int temporary, 448 in all) in `MdecFrameDecoder.Decode`.
- Strings are formed only on error paths, once per player (`_errorLogged`, `_audioFailed`).
- The player owns its texture, its `FileStream`, its `WavStreamReader` (a second `FileStream` through `BoundedReadStream`) and its voice, and disposes them all. A voice has an owner (`soundOwner`, the player itself when null) so `AudioService.StopVoicesOwnedBy` can stop it: the component passes its `World`, the UI provider passes itself.
- `MdecVideoAsset` holds the offsets array. `VideoSpriteComponent` holds an `AssetHandle<MdecVideoAsset>` per instance; `CasaUIAssetProvider` keeps one per name for all its players.
- After disposal `CurrentImage` and `Texture` return null so an element still holding the player draws nothing.

## Threading

No thread, task or lock was found in `Framework/Video/` or `VideoSpriteComponent.cs` (`rg` for `Task`, `Thread`, `lock (`, `Interlocked`). Reading, decoding, `SetData` and the audio feed all run on the thread that calls `Advance`. What the audio backend does on its own thread (position counters) is read through `AudioService`; that part belongs to the [audio system](../engine/audio-system.md).

## Events

- `VideoSpriteComponent.FrameChanged(int)`: raised in `Update` when the picture changes and by `Play`. The camera track uses it as a clock.
- `MdecVideoPlayer` takes an optional `Action<MdecVideoPlayer> disposed` callback, called once on `Dispose`; `CasaUIAssetProvider` uses it to forget the player.
- `MGVideo.Ended` and `MGVideo.Skipped` (MGUI), with the commands `EndedCommandName` and `SkippedCommandName`.

## Serialization

Two formats are read:

- The `.mdecvideo` container, little-endian, magic `MDVC`, format version 1: [video.md](../engine/video.md#2-container) holds the table. The reader throws an `InvalidDataException` naming the file and the field for every invalid value. Two gaps in that validation are in the Errors section.
- The `VideoSpriteComponent` node (`video`, `color`, `draw_order`, `sound_bus`, `placement`), read by `Load` and written by `SaveVideoSpriteComponent`: [the guide](../engine/video-guide.md#configuration).

No migration code exists: the container version is 1 and any other version is refused.

## Asset pipeline

The asset type is `mdecvideo`. The catalogue (`AssetCatalog`) resolves a name or a GUID; both hosts do the same (`Guid.TryParse` then `Get(id)` or `Get(name)`), check the type with `OrdinalIgnoreCase`, then call `Acquire<MdecVideoAsset>`. The loader reads the header only; frames are read by the player at playback. There is no importer and no cache beyond `AssetContentManager`'s handle.

## Errors

- **Header and table.** Each invalid field throws. The 32-byte header is read with one `Stream.Read`: a stream that gives fewer bytes in one call is refused with a message about a file that is too short (D1). Frame count, frame length and the total duration are converted from `u32` to `int` or `long` without a bound (D2). See [the review](../audits/retrodoc-review-video-guide.md).
- **Player construction.** Throws on a missing file or a texture failure, after releasing what it had created. The first picture that fails to decode does not throw: the player ends and logs once. The component refuses such a player; the UI provider returns it already ended.
- **During playback.** An `InvalidDataException` or `IOException` in `ShowFrame` ends the video, stops the sound and logs one error; nothing is thrown or logged per frame. The visible rules are in [video.md](../engine/video.md#3-player) (section 3).
- **Audio.** The format of the audio section is checked by `MdecVideoAsset.Load` (`ReadAudioFormat`), which throws for a wrong format. The player logs once (`_audioFailed`) for a section it cannot open, and once per voice (`_audioExhausted`, reset when the audio is created again) for a read failure, and continues on the received time. The fallbacks are in [video.md](../engine/video.md#31-sound) (section 3.1).
- **Hosts.** The component throws an `InvalidDataException` from `InitializeWithWorld` after releasing the player and the handle; the world logs it and drops the entity when it loads its entities, and lets it reach the caller when the editor adds an entity immediately (the world rolls the entry back first, `RollBackFailedEntry`). The UI provider never throws: it logs one warning per name and returns false ([video.md](../engine/video.md#3-player), section 3).
- `InitializeWithWorld` sets `IsVisible` to false and the editor save writes `is_visible: false` for an invisible entity; whether the editor's edited world goes through that path was not observed (D4). See [the review](../audits/retrodoc-review-video-guide.md).

## Extension points

- `IUIVideo` (MGUI): another host or another decoder can give MGUI a video through `IUIAssetProvider.TryCreateVideo`.
- `IAssetLoader` registration in `AssetLoaderRegistry` for a new container type.
- `MdecVideoPlayer` public sound members for a host that drives volume, fade and pause.
- No other registry was found. A new quantisation matrix, picture format or colour depth needs a change of the container and of the decoder ([video.md](../engine/video.md#112-choices-a-reference-could-contradict)).

## Performance constraints

- AGENTS.md 9.3: `Advance`, `ShowFrame`, both decoders, `FeedAudio`, `PaceOnAudio`, `VideoSpriteComponent.Update` and `Draw` allocate nothing in the code read. `MdecVideoPlayerTests.Advance_AllocatesNothing_AfterTheFirst` asserts it for 30 decoding `Advance` calls without sound; it passed in the run of `CasaEngine.Tests` described in the Verification line (354 tests, 0 failed). `Texture2D.SetData` and the MonoGame audio submit were not read.
- A late frame is skipped, not decoded: the cost per game frame is at most one decode.
- Decoding is on the game thread. The cost measure in [video.md](../engine/video.md#8-measure) is unverified (its program is not in the repository).
- `MdecVideoAsset.MaxFrameLength` scans the offset table; the player calls it once, in its constructor.

## Patterns in use

- Two-stage pure decoder: two static classes with span arguments and no state kept between frames.
- Handle and ownership: `AssetHandle<T>` for the asset, the `disposed` callback and the `soundOwner` for the player.
- Duplicate resolution: `VideoSpriteComponent.CreatePlayer` and `CasaUIAssetProvider.TryCreateVideo` repeat the same lookup, type check, `Acquire` and player construction with different failure policies (throw versus log and return false), and each declares its own `MdecVideoAssetType`. See [the review](../audits/retrodoc-review-video-guide.md) (X1).
- Clock source switch: the player takes either the received time or the played audio position. `CameraTrackComponent` also counts its own time at a frame rate when it has no clock (comment of the class); the review marks the comparison as a candidate (C1) and the track body was not compared with `MdecVideoPlayer.Advance` here.

## Related ADRs

- [ADR-0128](../decisions/0128-the-engine-plays-mdec-videos-through-a-video-element.md): MDEC videos and the `Video` element.
- [ADR-0130](../decisions/0130-a-world-video-component-and-an-any-key-input.md): the world video component.
- [ADR-0132](../decisions/0132-a-world-video-can-run-to-its-end-after-its-cutscene.md): the film that runs to its end.
- [ADR-0162](../decisions/0162-a-video-plays-its-wav-audio-section-and-paces-its-frames-on-the-played-position.md): the audio section and pacing (replaced by ADR-0281, as [video.md](../engine/video.md#31-sound) says).
- [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): activity of the component.
- [ADR-0265](../decisions/0265-a-video-can-be-drawn-as-the-background-of-the-3d-view.md): the view background.
- [ADR-0281](../decisions/0281-one-video-player-plays-the-sound-of-its-container.md): one player plays the sound of its container.
