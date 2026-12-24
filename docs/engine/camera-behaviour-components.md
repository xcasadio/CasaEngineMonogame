# Camera behaviour components

> **Status:** Implemented
> **Verified against:** `c8089e264`; render-time camera tracks against `f84f76c1d`; the group camera (ADR-0469) against `edf8373a5` + this change; the `.cameratrack` version 2 format, its upgrade and the play of a track in seconds (ADR-0393) against `5a4351c74`
> **Verification:** manual check missing
> **Summary:** Orbit, group framing, follow and keyed camera behaviours, including opt-in camera track sampling for drawing; the document covers their values, data keys, navigation helpers and limits.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/OrbitCameraComponent.cs`, `TargetGroupCameraComponent.cs`, `Follow2dCameraComponent.cs`, `CameraTrackComponent.cs`, `CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs`, `CameraTrackAsset.cs`, `CasaEngine/Framework/Scripting/ScriptArcBallCamera.cs`

What moves a camera is a component placed on the entity of the camera (ADR-0148). The camera itself stays simple: a [`PerspectiveCameraComponent`](perspective-camera-component.md), posed by its transform. A behaviour component writes that transform.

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

## TargetGroupCameraComponent

Keeps a group of entities at a chosen size and place in the picture (ADR-0469). It sits on the entity of a `PerspectiveCameraComponent`, next to an `OrbitCameraComponent`. It writes `Target` and `Distance` of the orbit; `Yaw` and `Pitch` stay free: set them to turn around the group.

```json
{
  "name": "TargetGroupCameraComponent",
  "type": "TargetGroupCameraComponent",
  "targets": [
    { "entity": "player_1", "radius": 1.0 },
    { "entity": "player_2", "radius": 1.0 }
  ],
  "target_offset": { "x": 0, "y": 1, "z": 0 },
  "framing_size": { "x": 0.8, "y": 0.8 },
  "screen_position": { "x": 0, "y": 0 },
  "min_distance": 5,
  "max_distance": 50,
  "target_half_life_seconds": 0.1,
  "distance_half_life_seconds": 0.2,
  "member_blend_seconds": 0.5
}
```

| Key | Meaning | Values | Default |
|---|---|---|---|
| `targets` | Names of entities, and the radius of the sphere framed around each | unique names, radius 0 or more | none, radius 1 |
| `target_offset` | Added to the position of every target, in world axes | finite | 0, 0, 0 |
| `framing_size` | Width and height of the window the group must fit in, in fractions of the picture | above 0, up to 1 | 0.8, 0.8 |
| `screen_position` | Centre of the window from the centre of the picture, in fractions of the picture, y down | -0.5 to 0.5 | 0, 0 |
| `min_distance`, `max_distance` | Limits of the distance from the camera to the plane of the centre of the group | above 0, the maximum not below the minimum | 1, 1000 |
| `target_half_life_seconds`, `distance_half_life_seconds` | Time after which half of the gap to the wanted framing remains; 0 removes the damping | 0 or more | 0.1, 0.2 |
| `member_blend_seconds` | Duration of the blend to the new framing when an entity joins or leaves the group; 0 leaves the damping alone | 0 or more | 0.5 |

Every key is optional. An invalid value fails the load with an `InvalidDataException` that names the component and the key; the same value given by code throws.

- **Framing.** The camera stands at the smallest distance at which every sphere is inside the window, for the field of view, the shape of the view, the `PictureOffset` and the `PictureScale` of the camera. At a limit of the distance the group stays centred in the window, even when it overflows. The field of view is never changed to frame. The near and far planes are not taken into account.
- **Damping and window.** The window is where the damped camera goes, not a guarantee at every frame: while the group spreads, the camera is late and a target can pass the edge of the window by a little. Keep a margin in `framing_size`, or shorten the half-lives.
- **Targets.** A name is looked up among the root entities of the world (not the child entities) until one bears it, and again when that entity is destroyed or renamed; a name never found is reported once. By code: `AddTarget(entity, radius)`, `RemoveTarget(entity)`, `SetTargetRadius(entity, radius)`, `ClearTargets()`, `SetNamedTargets(list)`. Removing a named target forgets its name. An entity given by code, which may be a child entity, is not saved. An entity counts once.
- A destroyed or disabled entity is ignored; a hidden one is still framed.
- An empty group leaves the camera where it is, and the orbit free: the game can turn it or place it. When a blend was playing, the orbit takes the angles shown, and gets those of the game back with the next target, unless the game wrote others. When a target comes back, the camera joins it with the blend of `member_blend_seconds`. A `BlendFrom` asked meanwhile is dropped.
- Give a radius to every target of a group of several. When the targets line up behind each other, the camera comes as near as the closest sphere allows: with a radius of 0 it can stand on that target.
- **Order.** The world poses the camera after all its entities, so it reads their place in the same update. The script of the world runs later: a target it moves is read at the next update. A `CameraTrackComponent` that plays on the same entity, or a cutscene shot on the same camera, wins, also when the game advances the director itself. The framing then comes back at once; call `BlendFrom` with the same camera for a soft return.
- **Time.** The damping follows the time of the world: during a pause (time scale 0) the camera stands still, unless the game writes the angles of the orbit: outside a blend they turn the camera at once. The first pose lands on the framing. When the wanted framing moves at a constant speed, the pose is the same at every frame rate.
- **Entry.** `BlendFrom(source, seconds)` starts from the present pose of another camera and reaches the framing after that time, slowly at both ends. The game changes the camera of the view itself:

```csharp
group.BlendFrom(view.Camera, 1f);
view.Camera = groupCamera;
```

  The target, the distance, the yaw (the shortest way), the pitch and the field of view are blended. The start does not move, the end follows the group and the angles of the orbit. A change of the group during the blend starts a new one, of `member_blend_seconds`. A new `BlendFrom` from the same camera starts from the pose shown. `SnapToTargets()` asks for a cut.
- **Limits of a blend.** A roll of the source is lost at once. `PictureOffset`, `PictureScale` and the depth planes are not blended. A field of view written on the camera during a blend that changes it is overwritten; the field of view of before comes back at the end, or when the component is disabled. A camera track that starts during the blend keeps the field of view it writes.
- **Editor.** The Inspector edits the settings and the named targets ([editor-inspector.md](../editor/editor-inspector.md)). In the edited world the camera shows the final framing, without damping nor blend: the target and the distance of the orbit are computed again at each update, so they cannot be set by hand while the group has a target.
- With no orbit or no perspective camera on the entity, it does nothing and reports it once.
- A target that moves in fixed steps moves in stairs for the camera too: use [render interpolation](render-interpolation.md).
- The camera frames an entity wherever it is, but the world draws it only where its spatial index knows it. A moving target whose root is a `StaticModelComponent` needs the policies of a moving entity: `entity.Policies.ApplyExplicitPolicies(EntityPolicySet.DynamicDefault)` ([policies of an entity](world-and-entities.md#policies-of-an-entity)).

The "Target group camera" demo (Scene and views, `CasaEngine.Demos/Demos/TargetGroupCameraDemo.cs`) frames spheres that cross, spread and rise. Its commands turn the orbit, add and destroy a sphere, go to a fixed camera and come back with `BlendFrom`, and pause.

![Three spheres framed by the target group camera](../images/engine/camera-behaviour-components-target-group.png)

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

- The four components write the local transform of the camera. Use an unparented camera when the logic pose must be
  in world coordinates, such as a track following a world position.
- The follow component reads the world position of its target. It drives a `Camera2dComponent` as well as a perspective camera: both are posed by their transform (ADR-0150).
- No repository world uses the follow component: it is proven by its tests only.
- `ArcBallCameraComponent`, `CameraLookAtComponent` and `CameraTargeted2dComponent` no longer exist (ADR-0149); [perspective-camera-component.md](perspective-camera-component.md) shows how to migrate a file that names one.
- **Loading, D5.** `OrbitCameraComponent.Load` reads `target`, `distance`, `yaw` and `pitch` with no presence test: a missing key fails the load with an exception that names no component, entity or key. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- **Navigation, D11.** `ViewportCameraState.ApplyTo(orbit)` sets five orbit properties, and each setter poses the camera: during a `ScriptArcBallCamera` gesture each moving frame poses it five times. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- **Clone, D16 (open question).** The copy constructor of `Follow2dCameraComponent` copies `Target`, so a clone made after the target was resolved keeps following the entity of the original. `CameraTrackComponent` copies only `Track` and `Clock`. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- Not checked in the 2026-12-23 pass: the cut-scene action keys, the "Editor preview" paragraph (ADR-0138, ADR-0264) and the `ScriptArcBallCamera` key bindings.

## Tests

`OrbitCameraComponentTests`, `OrbitCameraPlacementTests`, `LegacyCameraEntityDataTests`, `ScriptArcBallCameraOrbitTests`, `TargetGroupFramingTests`, `TargetGroupMotionTests`, `TargetGroupCameraComponentTests`, `TargetGroupCameraComponentEditorTests`, `Follow2dCameraComponentTests`, `CameraTrackAssetTests`, `CameraTrackComponentTests`, `CameraTrackComponentGpuTests`, `EditorViewportCameraPoseTests`, `DemoCameraFramingTests`.

`EditorViewportCameraPoseTests` was run on its own with `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~EditorViewportCameraPoseTests"`: 3 passed, 0 failed.
