# Documentation restructure: verification against the code, t4-12

Verified against `4b947e4c`. Section A is a full verification; section B only checks the passages added by `git diff 98ac0f57 160c8566`.

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| triangle-collision-field.md (A) | Implemented | about 60 | 1 | 0 | 0 |
| audio-system.md (B) | Partial | about 14 | 1 | 0 | 0 |
| character-controller-features.md (B) | Partial | 6 | 0 | 0 | 0 |
| cutscene_commandes_sequentielles_async_coroutine.md (B) | Partial | about 12 | 0 | 0 | 0 |
| data-driven-screens.md (B) | Implemented | about 10 | 1 (history wording) | 0 | 0 |
| perspective-camera-component.md (B) | Implemented | about 12 | 1 (history wording) | 0 | 0 |
| screen-effects.md (B) | Implemented | about 16 | 0 | 0 | 0 |
| static-sprite-component.md (B) | Implemented | about 22 | 2 (history wording) | 0 | 0 |
| video.md (B) | Implemented | about 35 | 3 (history wording, one count) | 0 | 0 |

## triangle-collision-field.md

- Added the header block (the document had none).
- Corrected: "`TrySampleGround` returns the height, normal and tag of the triangle under the point, whatever its state" -> also requires the point to be no lower than the mesh tolerance below the ground and no higher than `maxDropDistance` above it (`TriangleMeshCollisionField.Sample`, `CasaEngine/Engine/Physics/TriangleMeshCollisionField.cs`).
- History removed: the link to the plan `docs/tasks/triangle-collision-field-tasks.md` (a plan that will be archived).
- Confirmed: mesh validation and defaults (`CollisionTriangleMesh.cs`, `DefaultTolerance`), neighbour convention and `CollisionTriangleMeshNeighbours.Compute`, lowest index on a shared edge (`FindTriangle`), the binary format and `InvalidDataException` (`CollisionTriangleMeshFormat.cs`), the loader and its registration (`CollisionTriangleMeshLoader.cs`, `AssetLoaderRegistry.cs:64`), the writer, `World.CollisionField` not serialized and the `Clear`/`ClearEntities` rules (`World.cs:84-100,191`), walkability and masks, `Locate`/`Move`, the statuses, the five work bounds, `SetTriangleActive`/`SetGroupActive`/`SetTriangleMask`/`MaskFilter`/`ResetState`/`CaptureState`/`RestoreState`, `CharacterControllerSettings.FieldMoveMode` (`field_move_mode`, default `Footprint`), `ResolveTriangleMover` fallback, `Teleport`/`RestoreStateSnapshot` forgetting the triangle, the debug drawing and `RecentMoveCapacity` = 8, `PhysicsDebugViewRendererComponent.DrawCollisionField`, the demo (`TriangleCollisionFieldDemo`, `TriangleField.ToggleRamp` bound to R and gamepad X in `demos-input.buttonsMapping`, the autowalk variable).
- Not read: `CollisionTriangleMeshGrid.cs`, `TriangleMeshCollisionFieldState.cs` beyond its members, the body of `CollisionTriangleMesh.ValidateNoOverlap`, the tests of `CasaEngine.Tests/Physics/` (not run, not read line by line).

## audio-system.md

- Corrected: "`MusicPlayer.GetPosition` reste inchangé" (history) -> "mesure autre chose : jusqu'où le décodeur a lu dans le fichier" (`MusicPlayer.GetPosition`, `Streaming/MusicPlayer.cs:251`).
- Confirmed: `GetStreamPlayedFrames` semantics, `StreamPositionHistoryCapacity` = 256, the 255-buffer bound, the zero cases (`AudioService.cs:990-1002`); `lifetime` for `PlaySound`/`PlayMusic` (`CutsceneAudioLifetime`, `CutsceneActionCoroutineFactory.GetVoiceOwner`), absent key when `World` (`CutsceneAssetJsonSerializer.cs:101-114`), `StopMusic` = `Music.StopAll`, `crossfade` = `StopAll`, `World.Clear` -> `StopVoicesOwnedBy`, play-in-editor end (`EditorPlaySessionController.cs:65`), `Projects/CutsceneAudioLifetimeSample`.
- Not read: the exclusion-group stop path (ADR-0083) behind "a `Game` voice stops by its exclusion group"; the disposal path of the audio service.

## character-controller-features.md

- Confirmed the `FieldMoveMode` row: key `field_move_mode` read as text (`CharacterControllerSettings.cs:147,230-244`), default `Footprint` (line 100), `TriangleMover` circle of radius `Radius`, ground sampled at the centre, fallback when the field is not an `ITriangleFieldMover` or has another up axis (`CharacterControllerComponent.ResolveTriangleMover`, line 1236).
- Not read: the rest of the controller.

## cutscene_commandes_sequentielles_async_coroutine.md

- Confirmed the whole `lifetime` section: values `World`/`Game` case-sensitive (`ReadEnum`, `Enum.IsDefined` on a string), default `World`, written only when `Game`, error text `PlaySound.lifetime must be one of World, Game, but is ...` (`CutsceneValidator.ReportFormatError`, `ReadEnum`), `StopMusic`/crossfade behaviour, no `StopSound` action, example project (`first.cutscene`, `drone.sound` has `is_looped`, `theme.sound` streamed), test data `CutsceneAudioLifetimeSampleDataTests`.
- Not read: the editor side of these two actions.

## data-driven-screens.md

- Corrected: "Without `wipe_edge` the overlay covers the whole view, as before." -> "...covers the whole view." (history wording).
- Confirmed: keys `wipe_edge`, `wipe_from`, `wipe_to` (`CutsceneAssetJsonSerializer.cs:445-447`); validation rules (`CutsceneValidator.ValidateWipe`, `ValidateWipeCoverage`, `ScreenEffectService.IsValidCoverage`); edge names (`ScreenWipeEdge`); runtime branch (`CutsceneActionCoroutineFactory.cs:146-166`); a band of 0 draws nothing (`GetCoveredArea` returns false); `FadeScreen` and the UI `fade_screen` call `StartFade`, which resets the coverage (`GameManager.cs:344`, `CutsceneActionCoroutineFactory.cs:939`).

## perspective-camera-component.md

- Corrected: removed "with a scale of (1, 1) an offset gives the same matrix as before the scale existed" (history); added picture scale to the `Summary`.
- Confirmed: `PictureScale` default (1, 1), exception on non-positive or non-finite component, `[SerializedProperty("picture_scale")]`, projection maths (`PerspectiveCameraComponent.cs:57-140`), no cutscene action drives it, sample keys Page Up / Page Down (`PictureOffsetKeys.cs:92-97`).
- Not verified by running: the "Measured on a 320x240 viewport" figures (tests exist in `CasaEngine.Tests/Scene/PerspectiveCameraComponentTests.cs`, `PictureScale` 1.25 x 0.9333 at line 432; not run, as instructed). The statement that the culling frustum and child sprites follow the scale rests on the projection matrix being the single source; the frustum code was not read.

## screen-effects.md

- Confirmed section 2.0: `Coverage`, `WipeEdge`, the wipe overload of `StartFadeFrames` (ramp, exact target at the last step, `frames <= 0`, exceptions), `SetOverlay`/`StartFade`/the edge-less overload reset the coverage, `Clear` does not, `GetCoveredArea`, `SubmitOverlay` and `CutsceneScreenFadeOverlay.cs:104` use it, `IsValidCoverage`. Limits list: above the UI a view without `Camera2dComponent` is drawn through a screen frame (`ScreenEffectComponent.Draw`); below the UI the overlay goes through the view frame (`Update`), so a perspective camera shows a part.
- Corrected: added the wipe band to the `Summary`.
- Not read: `ScreenEffectComponent.ResolveScreenSpaceFrame` in detail.

## static-sprite-component.md

- Corrected: removed "With false the component queues exactly what it queued before." and reworded "a sprite could only darken" to the present tense (history wording); added `translucent` and colour scale to the `Summary`.
- Confirmed: `translucent` JSON boolean and `color_scale` JSON number 0..2 with `InvalidDataException` (`StaticSpriteComponent.cs:390-417`), setter exception, copy constructor (lines 123-124), editor writes only when true or different from 1 (`EditorEntityJsonSerializer.cs:463-471`), sort order (`SpriteRendererComponent.CompareSpriteDisplayData`, line 595), translucent depth state (no write, `LessEqual`, line 160), no effect with a sort key, `ToShaderColor` (line 1228, alpha not scaled), renderer bounds and overloads (lines 1164, 1193, 1208-1223), pooled entry reset (line 897), `VideoSpriteComponent` and PSX quads not using the scale (no call site passes one). `TintSprite` changes `color` only (no `ColorScale` reference in `CasaEngine/Framework/Cutscenes`).

## video.md

- Corrected: removed "A container without audio is unchanged" and "as before" (history wording); "A track that cannot be opened is logged once" -> "logged as an error" (`MdecVideoPlayer.StartAudio`, line 212: logged at each start attempt, including `Restart`); added the audio track to the `Summary`.
- Confirmed: container audio section checks and the exposed `AudioSampleRate`/`AudioChannelCount`/`AudioFrameCount`/`AudioDuration` (`MdecVideoAsset.cs`), rate range 8000 to 48000 (`MonoGameAudioBackend.Min/MaxStreamingSampleRate`), mono or stereo and 16 bit PCM (`WavStreamReader.ValidateFormat`, wrapped by `ReadAudioFormat`), section 3.1 (constructor argument, `PlayStream` on `Sfx` at volume 1, ~20 ms buffers, 50 queued, clock from `GetStreamPlayedFrames`, fallback, release paths, hosts `VideoSpriteComponent.cs:103`, `CasaUIAssetProvider.AudioService`, `UIRoot.cs:84`, `CasaMonoGameBackendOptions.AudioService`), limits list, the translucent sentence in 9.x (matches `SpriteRendererComponent` order and depth state), test files and `Projects/VideoAudioSample` exist.
- Not verified: "no allocation in `Advance` nor in the feed" (only the visible fields and buffers were read); the VideoAudioSample content (beep and flash) was not opened.

## Decisions without ADR

None: no removed passage stated a decision.

## Index lines

No new file. Headers carry a self-sufficient `Summary`; `triangle-collision-field.md` now has one.
