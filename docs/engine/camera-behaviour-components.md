# Camera behaviour components

> **Status:** Implemented
> **Verified against:** `c8089e264`; the picture follow (ADR-0609) against `38d52d54a`; render-time camera tracks against `f84f76c1d`; the `.cameratrack` version 2 format, its upgrade and the play of a track in seconds (ADR-0393) against `5a4351c74`
> **Verification:** manual check missing
> **Summary:** Orbit, 2D follow, picture follow and keyed camera behaviours, including opt-in camera track sampling for drawing; the document covers their values, data keys, navigation helpers and limits.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/OrbitCameraComponent.cs`, `Follow2dCameraComponent.cs`, `PictureFollowCameraComponent.cs`, `CameraTrackComponent.cs`, `CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs`, `CameraTrackAsset.cs`, `CasaEngine/Framework/Scripting/ScriptArcBallCamera.cs`

What moves a camera is a component placed on the entity of the camera (ADR-0148). The camera itself stays simple: a [`PerspectiveCameraComponent`](perspective-camera-component.md), posed by its transform. A behaviour component writes that transform, except the [picture follow](#picturefollowcameracomponent), which shifts the picture and leaves the camera where it is.

## OrbitCameraComponent

Makes the camera orbit a target, without roll.

- `Target`, `Distance`, `Yaw`, `Pitch` (defaults: distance 5, yaw pi, pitch 0). The camera stands at `Target - Direction * Distance` with the orientation `AxisAngle(Up, -Yaw) * AxisAngle(Right, Pitch)`; `Direction` is (sin Yaw cos Pitch, sin Pitch, -cos Yaw cos Pitch).
- A negative `Distance` is accepted: the camera then stands beyond the target along `Direction` and still looks at the target.
- `SetCamera(position, target)` deduces the distance, the yaw and the pitch from two points. A position equal to the target only moves the target.
- `Direction` and `Right` give the axes of the camera.
- It writes the local transform of the camera of its entity at each write of one of its values, when its entity is initialised and when it joins a world. It does nothing per frame.
- **It owns the pose.** A pose written directly on the camera (`SetPositionAndTarget`, the transform) is overwritten at its next write. Frame an orbited camera through `SetCamera`.

```json
"root_component": { "type": "PerspectiveCameraComponent", "...": "..." },
"components": [
  {
    "name": "OrbitCameraComponent",
    "type": "OrbitCameraComponent",
    "target": { "x": 0, "y": 1, "z": 0 },
    "distance": 12,
    "yaw": 3.1415927,
    "pitch": -0.4
  }
]
```

The saved transform of the camera is replaced by the pose of the orbit when the entity is initialised.

### Navigation

`ViewportCameraState.From(orbit)` and `ApplyTo(orbit)` read and write the four values, so the viewport navigation (ADR-0089) drives an orbit. `ScriptArcBallCamera` keeps its name: on an entity that has an orbit component it drives the orbit and changes the field of view of the camera; on an entity with no orbit it does nothing (ADR-0149). The 3d viewport of the editor and the default camera of the demos are a posed camera, an orbit and, in the demos, this script.

## Follow2dCameraComponent

Makes the camera follow an entity in the XY plane.

- `target_entity_name`: the name of an entity of the world. `Target` can also be set by code.
- `dead_zone` (`x`, `y`): width and height of the zone, in world units, centred on the camera. While the target is inside, the camera does not move.
- `limits` (`x`, `y`, `w`, `h`, integers): the rectangle the x, y position of the camera stays in. A zero width leaves x free, a zero height leaves y free. Optional.
- The target is followed where it is drawn: the `Position` of its root component, the scale of its parents included ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).
- At each update, on each axis, when the target is beyond the edge of the dead zone the camera advances by the excess; the position is then clamped to the limits. The z of the camera never changes.
- A name no entity bears is reported once; the camera then stays still. A destroyed target is dropped.

```json
{
  "name": "Follow2dCameraComponent",
  "type": "Follow2dCameraComponent",
  "target_entity_name": "hero",
  "dead_zone": { "x": 100, "y": 60 },
  "limits": { "x": -400, "y": -200, "w": 800, "h": 400 }
}
```

## PictureFollowCameraComponent

Keeps an entity at a place of the picture by shifting the picture of a `PerspectiveCameraComponent`; the camera does not move ([ADR-0609](../decisions/0609-a-component-follows-an-entity-by-shifting-the-picture.md)). It is made for a 3D scene set on a large painted backdrop: the picture scrolls, and the perspective keeps matching the painting. In the editor: "Follow Camera (picture)". To move the camera itself in 2D, use `Follow2dCameraComponent`.

```json
{
  "name": "PictureFollowCameraComponent",
  "type": "PictureFollowCameraComponent",
  "target_entity_name": "hero",
  "target_offset": { "x": 0, "y": 1, "z": 0 },
  "has_bounds": true,
  "bounds_min": { "x": -2, "y": -0.75 },
  "bounds_max": { "x": 2, "y": 0.75 }
}
```

- `target_entity_name`: the name of an entity of the world. A name no entity bears is reported once, and the picture stays where it is.
- `target_offset`: added to the position of the target, in world units and axes.
- `has_bounds`, `bounds_min`, `bounds_max`: the edges the picture stays inside, the top left and the bottom right corner of the backdrop. They are measured **from the axis of the camera, in heights of the picture, y down**, so they hold for every size and shape of window. A backdrop painted 1.5 screens high and 4 screen heights wide, centred on the axis, goes from (-2, -0.75) to (2, 0.75). On an axis where the window shows more than the backdrop, the picture is centred between the edges.
- The `picture_offset` of the camera says where the target is kept: (0, 0) is the middle of the window, (0, 0.1) a tenth of the window lower. The component never writes it.
- There is no dead zone and no damping: the target stays at its place of the picture, the edges aside.

### Changing the target

```csharp
var follow = camera.Owner.GetComponent<PictureFollowCameraComponent>();
follow.Target = boat;                                                  // at once
follow.Follow(hero, Vector3.Zero, 1.5f, CameraShotCurve.Ease);         // in 1.5 s of the time of the world
```

- `Follow(target, targetOffset, seconds, curve)` goes from the picture shown now to the one of the target, which may walk meanwhile. Another call leaves from the picture shown at that moment. `CameraShotCurve.Linear` and `Ease` blend, `Cut` or 0 second cuts, `Damp` is refused. A null target is the named one. `IsBlending` tells whether the picture is on its way.
- **Time of a blend.** A `Follow` called during an update of the world counts the whole time of that update, whether its caller runs before or after the camera: the picture leaves with the entities that start to move in the same update. Called between two updates, it counts from the next one. During an update, `CurrentOffset` is the picture of the updates already done until the component is updated, and the one of this update afterwards.
- **Edges of a blend.** The picture stays inside the edges at every moment of a blend, even when the window or the edges change on the way. Only a blend that leaves from outside them, because the game scrolled there, shows the outside until it is back in.
- A game that scrolls the picture itself takes it without a jump, then gives it back:

```csharp
Vector2 shown = follow.CurrentOffset;
follow.IsFollowing = false;
camera.PictureOffset = shown;                  // then the game moves PictureOffset

follow.IsFollowing = true;                     // in one update: follow again, softly, from the picture shown
follow.Follow(hero, Vector3.Zero, 1f);
camera.PictureOffset = Vector2.Zero;
```

### During a cutscene

A cutscene that plays a camera track or a `CameraShot` on the camera frames the picture alone, up to **its own end**, waits included: two tracks with a `Wait` between them do not jump. A track played by the game frames it up to the end of the track. The camera then takes back the pose, the field of view and the depth range it had before, in the same step as the follow, however the cutscene ends.

- For another pose after the cutscene, write it in the `Ended` event of the director: it is raised after the pose is given back.
- **Chained cutscenes.** A cutscene started in `Ended`, or played in place of another, goes on from the last picture of the one before when it has a track or a shot on the same camera: the view of the game is not shown between them, even while the next one waits before its first shot. In `Ended`, the handler still finds the pose of before, and may write another one: the camera takes it at the end of the last cutscene. A next cutscene without a track or a shot on this camera shows the view of the game at once. One whose only track or shot is in a `RandomChoice` keeps the picture, whatever the draw.
- A camera without this component keeps the last pose of the cutscene, as before.

### Limits

- **Steps longer than an update.** A game that moves its entities at 30 steps per second in a world updated 60 times per second moves them by a whole step, while the blend counts only the update that asked for it. The picture then stays about 1/60 s behind an entity that left in the same step, during the whole blend. The delay is constant: no jolt, and the blend ends at the right place.
- **Perspective camera only.** The component looks for the `PerspectiveCameraComponent` of its entity and logs a warning without one.
- **Ambient occlusion.** SSAO rebuilds positions without the offset of the projection: its result is wrong as soon as the picture is shifted, by this component or by `PictureOffset`. Do not use both together.
- **Shadows.** A shadow map without cascades is centred on the camera or on `ShadowSettings.FocusPosition`. On a large backdrop, set the focus to the target.
- **Film behind the view.** It fills the window and does not read the projection: it does not scroll with the picture.
- **Shakes.** They are added to the view after the edges, so they may show a little of what is outside the backdrop.
- **Field of view.** The edges are in heights of the picture: changing the field of view changes what they measure.
- **Two views of different shapes on one camera.** The camera has one viewport size, and the edges hold for that one. Use one camera per view.

`Projects/PerspectiveCameraSample/PictureFollowSample.json` shows the follow, its edges, both ways to change the target and a shot.

## CameraTrackComponent

Poses the camera from a keyed track on its own time, a game-driven director's steps, or a video clock. For a cut-scene
that shows a video behind a 3D scene ([video.md](video.md#97-the-film-as-the-background-of-the-3d-view)), the camera moves
with the pictures of the video (ADR-0266).

- `track` (optional, ADR-0353): the name or id of a `cameratrack` asset in the catalogue, the own track of the component. Resolved when the entity joins a world; a missing or wrong asset fails the initialisation with an `InvalidDataException` naming the component, the field and the value. A blank `track` is accepted: the component then plays only a track it is given for a play (below), and a `Play()` with no track at all fails with an `InvalidOperationException` that says whether `track` is blank or not loaded.
- `clock` (optional): the name of an entity whose root component is a `VideoSpriteComponent`. Looked up by each `Play()`, not at initialisation, so a video declared after the camera is found. Without a clock the track counts its own time in seconds, scaled like the time of a video; its `frame_rate` is not read for time.
- `Play()`, `Stop()`, `IsPlaying`, `IsEnded`, `HasPose`. `Play()` poses the camera at once for the picture the clock shows, then the video poses it again in each of its updates, with no delay: a `step` track at each change of picture, at the time of the picture (picture i at i × denominator / numerator of the video, computed as the time of a key, [ADR-0393](../decisions/0393-camera-track-keys-are-seconds.md)), a `linear` or `hermite` track at the played time of the video between its pictures (`VideoSpriteComponent.PositionSeconds`, ADR-0350 D7), so the camera moves at the rate of the screen, not of the pictures, and never past the last picture: a track keyed beyond it stops on the pose of that picture. The track ends when the video ends, on the pose of the time of its last picture. A track keyed at the rate of the video gives each picture the key of its index; with different rates the track follows time, not the index of the picture. Without a clock, a `linear` or `hermite` track is sampled at its exact own time, a `step` track poses each new key once, and the track ends when its own time reaches `duration_seconds`. A key is shown from 10⁻⁶ s before its time, and the end is reached as close to it. At the end the camera keeps the pose of the last key. Before the first key of the track there is no pose (`HasPose` is false) and the camera keeps its own.
- **It owns the pose** while it plays: the local position and orientation of the camera, its `FieldOfView` and, when the track gives `near_plane` and `far_plane`, its `NearPlane` and `FarPlane`. Without them the camera keeps its depth range. The camera is expected to have no parent.
- A clock that cannot be found, or an entity with no perspective camera, is logged once by `Play()` with its context; the track does not play and `IsEnded` is true. Nothing is logged by the frames.
- **Follow (ADR-0347).** A play started by the cutscene action `PlayCameraTrack` with `follow` (and `bone`) gives the component a position to follow (`Play(source)`, internal; the public `Play()` has none and clears it, as do `Stop()`, the end of the track, `OnDisable` and the release). Each pose it writes is the key's position plus the current world position of the source, in world axes; the orientation, the field of view and the depth range are the key's. With a source, the component keeps the last sampled pose and poses it again, with a fresh read of the source, at each `Update` while the track plays, so a `step` track or a track clocked by a video follows the source between two pictures. Without a source nothing is kept and nothing is read: the poses are those of before, and an update allocates nothing in either case. If the source can no longer be read, the follow ends: the camera keeps the last offset added, the track goes on, and one warning is logged. For a camera drawn with render interpolation, the owner commits the clock after the update of the entities: see [the action](cutscene_commandes_sequentielles_async_coroutine.md#playcameratrack-and-startcameratrack-adr-0266).
- **A track given for a play (ADR-0353).** A play started by the cutscene action `PlayCameraTrack` or `StartCameraTrack` with `track` plays that track instead of the own one (`Play(trackAsset, source)`, internal; the public `Play()` always plays the own track). The component takes the hold on the given asset before anything else, keeps it for that play, and gives it back at the next `Play`, at `Stop()` (so at `OnDisable`), and at the release (`Detach`, `Dispose`); a play without a given track plays the own track again. The given track is acquired by the action (catalogue, then type, then a synchronous load shared by the asset cache); a failure fails the action and nothing is held. A given track that is also the own one is held twice and given back once each. One camera thus plays several tracks one after the other, with no own track.
- **Driven play (ADR-0352).** A director on a clock the game advances (`CreateCutsceneDirector(rate)`, ADR-0304) plays a `PlayCameraTrack` as a driven play (`PlayDriven` and `PoseDriven`, internal). In a driven play the `Update` of the component does nothing: it reads neither the time of the world nor the followed source. The director poses the camera at each of its steps, after the other actions of the step, at the step k since the play (never accumulated): step k shows the last key whose time t satisfies `t × rate ≤ k + 10⁻⁶`, a `linear` or `hermite` track the value at the time k / rate, through the same `SetPose` [ADR-0393](../decisions/0393-camera-track-keys-are-seconds.md); the step k such that `k + 1 = max(1, ceil(duration_seconds × rate − 10⁻⁶))` poses the last key and ends the play. A driven play refuses a track with a video `clock` (`InvalidOperationException`), and `StartCameraTrack` is not driven. Starting a driven play, another play or `Stop()` ends the previous one; the director drops a driven play whose component stopped or left the world. Rules and demo: [the cut-scene doc](cutscene_commandes_sequentielles_async_coroutine.md#game-driven-clock-adr-0304-adr-0306), `CutsceneDrivenCameraDemo`.
- **Life cycle (ADR-0257).** When the component becomes inactive (`OnDisable`: the entity or a parent is disabled, the entity leaves the world, the edit world sleeps) the track stops where it is, as `Stop()` does: it leaves the clock, `IsPlaying` is false and the camera keeps its pose. It does not start again when the component becomes active: `Play()` starts it. The asset hold lives from `InitializeWithWorld` to `Detach`.

```json
"components": [
  {
    "name": "CameraTrackComponent",
    "type": "CameraTrackComponent",
    "track": "orbit",
    "clock": "film"
  }
]
```

### The `.cameratrack` asset

JSON, asset type `cameratrack`, `version` 2 ([ADR-0393](../decisions/0393-camera-track-keys-are-seconds.md), `CameraTrackAsset.CurrentVersion`). One pose per key; `time_seconds` is the time of the key from the start of the track, in seconds.

```json
{
  "version": 2,
  "frame_rate": { "numerator": 15, "denominator": 1 },
  "interpolation": "linear",
  "duration_seconds": 2.5,
  "keys": [
    { "time_seconds": 0, "position": [0, 2, 8], "rotation": [0, 0, 0, 1], "field_of_view": 0.8, "near_plane": 0.1, "far_plane": 100 },
    { "time_seconds": 2, "position": [4, 2, 6], "rotation": [0, 0.1, 0, 0.995], "field_of_view": 0.8, "near_plane": 0.1, "far_plane": 100 }
  ]
}
```

- `duration_seconds` is required: a finite number not below the time of the last key, the end of the track. `frame_rate` {`numerator`, `denominator`} is optional and serves only for display and snapping (`CameraTrackAsset.DisplayFrameRate`); it is never read for time. A key `frame` is a load error in version 2.
- `CameraTrackAsset.TrySampleAt(double seconds, out pose)` gives the pose at a time from the start of the track: the last key whose time is at or before it, within 10⁻⁶ s, blended with the next one on a `linear` or `hermite` track at the exact fraction of the time between them; false before the first key. It allocates nothing. `CameraTrackKey.TimeSeconds` and `CameraTrackAsset.DurationSeconds` read the keys and the end.

- `interpolation`: `step` (the default) keeps the last key at or before the time; `linear` blends position, field of view and depth range, and the rotation along the shortest arc. `hermite` (ADR-0348) follows cubic curves through the keys, smooth through them: see below.
- `rotation` is a quaternion (x, y, z, w), not zero, normalised on load; the camera looks down its local -Z axis. `field_of_view` is vertical, in radians, in the bounds of `PerspectiveCameraComponent.FieldOfView`.
- `near_plane` and `far_plane` are optional, but all the keys or none (`near > 0`, `far > near`).
- Keys are in strictly increasing `time_seconds` order, from 0. After the last key the track keeps the last pose.
- A load error is an `InvalidDataException` that names the asset, the key index and the field. A version other than 1 or 2 is refused; the version is read from `version`, else from `schema_version`, else it is 1.
- **Version 1 files (ADR-0393).** A file without a version is a version 1 file: keys by integer `frame` at a required `frame_rate` n / d. It is upgraded to version 2 on load, before it is read (`CameraTrackAssetUpgrader`; `CameraTrackAsset.UpgradedFrom` is 1): `time_seconds` = frame × d / n and `duration_seconds` = (last frame + 1) × d / n, in `double`, so the last key is shown for one whole frame as before; given tangents are multiplied by n / d, the control quaternions are unchanged, and `frame_rate` is kept as the display rate. An invalid version 1 file is refused with the message it had before. On a game-driven director, a version 1 track upgraded on load shows the same key on the same step and ends on the same step as before, for a numerator up to 10⁵ and up to 10⁹ steps. The editor tooling rewrites version 1 tracks as version 2 files: the remote command `camera_track.upgrade` ([editor-remote-control.md](../editor/editor-remote-control.md)), through `CameraTrackAssetJsonWriter`.

#### Hermite keys (ADR-0348)

With `"interpolation": "hermite"` a key may give tangents, per second: `position_in_tangent` and `position_out_tangent` ([x, y, z]), `field_of_view_in_tangent` and `field_of_view_out_tangent`, and with a depth range `near_plane_in_tangent`, `near_plane_out_tangent`, `far_plane_in_tangent` and `far_plane_out_tangent`. The rotation takes control quaternions, `rotation_in_tangent` and `rotation_out_tangent` ([x, y, z, w]), and follows a spherical cubic (SQUAD). Every one is optional: a missing tangent is computed (Catmull-Rom, spaced by the times of the keys), a missing control too (the SQUAD control point), so a track with no tangent is smooth through its keys (its position and rotation; the field of view and the depth range may bend where their bounds clamp them). In and out tangents that differ make a corner on purpose.

```json
{
  "version": 2,
  "interpolation": "hermite",
  "duration_seconds": 4,
  "keys": [
    { "time_seconds": 0, "position": [0, 2, 8], "rotation": [0, 0, 0, 1], "field_of_view": 0.8, "position_out_tangent": [3, 0, 0] },
    { "time_seconds": 2, "position": [4, 2, 6], "rotation": [0, 0.1, 0, 0.995], "field_of_view": 0.8 },
    { "time_seconds": 4, "position": [6, 3, 2], "rotation": [0, 0.3, 0, 0.954], "field_of_view": 0.7 }
  ]
}
```

- The field of view stays in the bounds of the camera; the depth range between the planes of its two keys. Positions follow the tangents, overshoot included.
- Rotations are put on the hemisphere of the key before them at load: the track turns the short way and never changes sign. A given control must be within 90 degrees of rotation of its key, as the computed ones are (else a load error): the rotation then stays continuous.
- A value that huge tangents would make infinite or not a number blends linearly instead.
- Tangents on a `step` or `linear` track, or depth range tangents without a depth range, are load errors naming the key and the field.

### Cut-scene actions

`PlayCameraTrack` and `StartCameraTrack` (field `entity`, the entity that holds the component; optional `track`, which names the track to play for that play) play the track from a cut-scene; see [the cut-scene doc](cutscene_commandes_sequentielles_async_coroutine.md#playcameratrack-and-startcameratrack-adr-0266).

### Render-time track sampling (ADR-0369)

`PerspectiveCameraComponent.SampleCameraTrackAtRenderTime` is a runtime-only opt-in (default `false`). Attach the camera
root to a `RenderInterpolationClock` and commit after the standalone component or the director has posed the logic camera.
In the enabled render scope, the active track is evaluated at the presented position, without advancing it: a time in seconds for a track on its own time, a fractional step for a driven one, each sampled by the rule of its mode (ADR-0393).
`ViewMatrix`, `ProjectionMatrix`, `Position`, world transforms, `FieldOfView`, `NearPlane` and `FarPlane` agree with the
view. The projection preserves its viewport aspect, `PictureOffset` and `PictureScale`; tracks without depth range keys
keep the camera's near and far planes.

An unfollowed key poses the local camera; the view includes its parent transforms. A followed key is an offset in world
axes from the drawn entity root or joint, not an offset rotated by the source. When the source cannot be read on the
camera's clock (and is not fixed), drawing uses the last valid logic offset. It does not emit another follow warning.

Each new play cuts to its own pose and optics, with no blend from an outgoing track. A driven track opted into render-time
sampling ends playback and logic follow at the usual step, but still follows the drawn source through that play's final
presentation interval (ADR-0370). The commit that closes the interval releases it. A new play, takeover, stop, detach or
change of clock invalidates it. If a commit finds the terminal source unavailable, the rest of the interval uses the last
valid logic offset. If a read fails only during drawing, just that read falls back. `CameraShot` can take over without
reading the outgoing follow source; it does not run its own transition evaluation during drawing.

Outside the scope, with the option or clock disabled, or for a video-clocked track, the existing reads and timing are
unchanged. See [render-interpolation.md](render-interpolation.md) for the commit and draw scopes.

#### Dated commits for a standalone track (ADR-0370)

After `track.Play()`, call `track.AlignPresentationClock(clock, clockSeconds, trackSeconds)` for that standalone play.
For example, align the clock's current date with `0d` when playing at that date. If starting at a fixed step already
due in the accumulator, use that step's date instead. The camera must already be attached to the same world clock and
`SampleCameraTrackAtRenderTime` must be enabled for the dated captures to affect drawing.

Advance the autonomous track as usual. Finalize the rest of each step, then commit it with `Commit(lateSeconds)` or
advance a manual clock to that step and call `Commit()`. This lets multiple commits after one track advance capture
distinct positions without seeking, advancing or re-posing the logic track. The request is
`trackSeconds + (effectiveCommitDate - clockSeconds)`; one clock second is one track second. Identical or earlier commit
dates reuse the last effective date. Drawing still evaluates the curve between the two captured positions.

The request never reads ahead of the track. History is accepted back to the track time before its first advance of this
world update, less one nominal presentation step (not below zero). If it has not advanced in the update, the bound is
based on the current time. A request older than the bound snaps to the reached time, without replaying older positions
in the same play. Dates before the play or positions before the first key use the ordinary path; the first valid sample
cuts in. In the update where the track ends, historical commits can still precede the end. The terminal snapshot holds
the last key when the resolved time reaches the end, or at the first commit in a later update if the clock still lags.

Alignment is runtime-only. Resetting interpolation cuts without redating the play. A new play, stop, replacement of the
presentation source, detach or change of clock ends the alignment. It does not apply to driven or video-clocked tracks.

### Editor preview

The cut-scene preview of the editor replays by fixed steps of 1/60 s without sound (ADR-0138), so the clock of the video there is its frame rate, not its sound (ADR-0264 D4), and the track follows that clock. The preview draws with the front 2D camera of the editor, not with the camera of the world, so the pose of the track is not seen there.

## Aim

There is no aim component. `PerspectiveCameraComponent.SetPositionAndTarget(position, target)` places a camera looking at a point; the previews of the editor, the default camera of a world and the demos that fix their camera use it.

## Limits

- The orbit, the 2D follow and the track write the local transform of the camera. Use an unparented camera when the logic pose must be
  in world coordinates, such as a track following a world position.
- `Follow2dCameraComponent` reads the world position of its target. It drives a `Camera2dComponent` as well as a perspective camera: both are posed by their transform (ADR-0150).
- No repository world uses `Follow2dCameraComponent`: it is proven by its tests only.
- `ArcBallCameraComponent`, `CameraLookAtComponent` and `CameraTargeted2dComponent` no longer exist (ADR-0149); [perspective-camera-component.md](perspective-camera-component.md) shows how to migrate a file that names one.
- **Loading, D5.** `OrbitCameraComponent.Load` reads `target`, `distance`, `yaw` and `pitch` with no presence test: a missing key fails the load with an exception that names no component, entity or key. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- **Navigation, D11.** `ViewportCameraState.ApplyTo(orbit)` sets five orbit properties, and each setter poses the camera: during a `ScriptArcBallCamera` gesture each moving frame poses it five times. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- **Clone, D16 (open question).** The copy constructor of `Follow2dCameraComponent` copies `Target`, so a clone made after the target was resolved keeps following the entity of the original. `CameraTrackComponent` copies only `Track` and `Clock`. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- Not checked in the 2026-12-23 pass: the cut-scene action keys, the "Editor preview" paragraph (ADR-0138, ADR-0264) and the `ScriptArcBallCamera` key bindings.

## Tests

`OrbitCameraComponentTests`, `OrbitCameraPlacementTests`, `LegacyCameraEntityDataTests`, `ScriptArcBallCameraOrbitTests`, `Follow2dCameraComponentTests`, `PictureFollowCameraComponentTests`, `PictureFollowBlendTests`, `PictureFollowCutsceneTests`, `CameraTrackAssetTests`, `CameraTrackComponentTests`, `CameraTrackComponentGpuTests`, `EditorViewportCameraPoseTests`, `DemoCameraFramingTests`.

`EditorViewportCameraPoseTests` was run on its own with `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~EditorViewportCameraPoseTests"`: 3 passed, 0 failed.
