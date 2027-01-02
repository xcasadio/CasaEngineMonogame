# CasaEngine — Particle system

> **Status:** Partial
> **Verified against:** `008bbaffc`, plus the demo and documentation task of the same plan and [discrete spawn sampling](../tasks/particle-events-tasks.md); the loop of the component, the disabled emitter and the always visible effect against `984095ee5` (code); the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests); the module stack and the table of the C# members against `94a190943` + this change; the effect parameters (ADR-0657) against `b261046c0` + this change (tests, demo, editor)
> **Verification:** manual check missing
> **Summary:** The CPU billboard particle system: `.particle` effect assets, a stack of modules per emitter, runtime pools, render packets, `ParticleSystemComponent`, the additions used by visual effects (seed, random flip, camera offset, exact step playback driven by an owner, shape arc and orientation, per-axis start velocity and damping, uniform start size), and the editor tools around them. GPU simulation and the other roadmap items are in the design notes.
> **Code:** `CasaEngine/Framework/Particles/`, `ParticleSystemComponent`, `ParticleRendererComponent`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

The system has three layers: authoring data (`ParticleEffectAsset`), runtime state (`ParticleRuntimeInstance`) and rendering (`ParticleRenderPacket` extraction plus `ParticleRendererComponent`). Everything is CPU based. Each emitter is a stack of modules, compiled into passes when a runtime is built; the unbuilt specification (GPU, general collisions, lit particles, overrides, budgets) is in [particle-system-features-design-notes.md](particle-system-features-design-notes.md).

## Architecture

```text
ParticleEffectAsset (.particle JSON, ParticleEmitterDefinition list)
        | ParticleSystemComponent builds
ParticleRuntimeInstance -> one ParticleEmitterRuntime per emitter (fixed Particle[] pool)
        | ParticleRenderPacketExtractor.Extract (per Draw)
List<ParticleRenderPacket>  -> ParticleRendererComponent.Submit
        | IViewFlushableRenderer.Flush(in RenderFrame)
sort, camera-facing quads sent once per view, one draw call per state run
```

The asset never holds live particles: several components can share one asset (held through an `AssetHandle<ParticleEffectAsset>`, ADR-0037) and each builds its own `ParticleRuntimeInstance`.

## Effect asset

`ParticleEffectAsset` (`CasaEngine/Framework/Particles/Authoring/ParticleEffectAsset.cs`) derives from `ObjectBase` (`Id`, `Name`). It carries `Version` (`CurrentVersion = 12`), `Parameters` (see [Parameters](#parameters)), `Seed` (unsigned, `DefaultSeed` = 1, the seed of the random numbers of a playing instance; the runtime reads 0 as 1) and `Emitters` (`List<ParticleEmitterDefinition>`). `Validate()` returns an error list: version above zero, at least one emitter, no null emitter, and the per-module checks below. Files use the extension `.particle` (`Constants.FileNameExtensions.Particle`); `ParticleEffectAssetLoader` (registered in `AssetLoaderRegistry`) parses the JSON and calls `ParticleEffectAsset.Load`, returning `null` and logging on failure.

### ParticleEmitterDefinition

| Member | Default | Validation |
|---|---|---|
| `Name` | `"Emitter"` | |
| `Enabled` | `true` | |
| `Duration` | 5.0 s | finite, greater than 0 |
| `Looping` | `true` | |
| `StartDelay` | 0 | finite, not negative |
| `MaxParticles` | 1000 | greater than 0 |
| `SimulationSpace` | `Local` | |
| `Modules` (list of `EmitterModule`) | a `ParticleModule`, a `MoveModule` and a `DrawModule`: no emission | see [The module stack](#the-module-stack) |

A disabled emitter (`Enabled` false) keeps its place in the effect but gives birth to no particle, even when a sub-emission rule calls it ([ADR-0584](../decisions/0584-the-effect-decides-its-loop-and-emitter-flags-take-effect.md)).

### Modules

These modules are entries of [the stack](#the-module-stack), as are those of the update.

| Module | Members (default) |
|---|---|
| `RateModule` | `Rate` 10 particles per second (finite, not negative) |
| `BurstsModule` | `Bursts` (`ParticleBurst`: `Time` in seconds, `CountMin`/`CountMax` default 1, the setters keep `Min <= Max`) |
| `ShapeModule` | `ShapeType` `Point`; `Size` (`Vector3.One`, finite, not negative); `Radius` 1; `AngleDegrees` 25 (0 to 180); `EmitFromShell` false; `ArcDegrees` 360 (in ]0, 360], the part of a `Circle` that is used: the angle is drawn in `[0, ArcDegrees[` from the circle's own start); `RotationDegrees` `(0, 0, 0)` (finite; X pitch, Y yaw, Z roll in degrees, turns the sampled position and direction of any shape); `DirectionFromAngle` false (a `Circle` direction follows the angle instead of the position, so a radius of 0 still has a direction) |
| `ParticleModule` | `Lifetime` 1 to 2 s; `Speed` 1 to 3; `Rotation` 0 to 360 degrees; `AngularVelocity` -90 to 90 degrees/s; `Size` (`Vector2Range`) constant `(1, 1)`; `StartColor` (`ColorGradient`) white; `UniformSize` false (one number drawn for both axes of `Size`) |
| `AddVelocityModule` | `Velocity` (`Vector3Range`) zero, a velocity added to the one from `Speed` and the shape direction (in world space when the simulation space is `World`, rotated by the emitter matrix without scale, so a rise stays vertical); `XGrid`, `YGrid`, `ZGrid` (`DiscreteFloatRange`, none), which replace the range on their axis |
| `DrawModule` | `RenderMode` `Billboard`; `ModelAssetId` (`Guid.Empty`, required for `Mesh`); `TextureAssetId` (`Guid.Empty`); `BlendMode` `Alpha`; `SortMode` `None`; `DepthTest` true; `DepthWrite` false; `RenderQueue` 3000 (not negative); `Layer` 0; `AlwaysVisible` false; `CameraOffset` 0 (finite, in world units: the particle is drawn that far closer to the eye along the line from the eye to the particle; a negative value moves it away; the sort by distance is unchanged); `MeshAlignment` `Emitter` (`Mesh` only); `LengthScale` 1, `SpeedScale` 0, `StretchFrontColor` and `StretchBackColor` white (`StretchedBillboard` only, see [Stretched billboards](#stretched-billboards)) |
| `FlipModule` | `XProbability` 0, `YProbability` 0: the chance, between 0 and 1, that a particle is mirrored along X or Y; drawn once, at its birth (`Particle.FlipX`, `FlipY`, carried by the packet, which inverts the texture coordinates when drawing). A probability of 0 draws no random number, so an emitter without this module keeps its sequence |
| `FlipbookModule` | `Columns` 1, `Rows` 1, `FrameCount` 1 (between 1 and columns times rows), `RandomStartFrame` false, `FramesPerSecond` 0 (finite, not negative), `FrameOverLifetime` (`FloatCurve`, constant 0), `Animation` `WholeSheet` (or `SingleRow`), `RowMode` `Fixed` (or `Random`), `Row` 0 (ADR-0384); `EffectiveFrameCount` clamps `FrameCount` to the atlas capacity, or to `Columns` in `SingleRow` |

Enums (`ParticleEnums.cs`): `ParticleBlendMode` (`Alpha`, `Additive`, `Multiply`, `Subtractive`), `ParticleSortMode` (`None`, `Distance`, `Layer`), `ParticleShapeType` (`Point`, `Circle`, `Box`, `Sphere`, `Cone`), `ParticleSimulationSpace` (`Local`, `World`), `ParticleRenderMode` (`Billboard`, `Sprite`, `Mesh`, `StretchedBillboard`), `ParticleMeshAlignment` (`Emitter`, `Velocity`, `CameraPlane`), `RibbonTextureMode` (`Stretch`, `RepeatPerSegment`), `RibbonAlignment` (`Camera`, `Axis`), `ParticlePlaybackState` (`Stopped`, `Playing`, `Paused`).

### Value types

- `FloatRange`, `Vector2Range`: immutable `Min`/`Max` (`FloatRange` swaps reversed bounds and rejects non-finite values), `Sample(ref ParticleRandom)`, `Constant(...)`.
- `Vector3Range` (ADR-0356): immutable `Min`/`Max` of `Vector3`, `IsZero`, `Sample(ref ParticleRandom)` that draws one number per axis whose bounds differ (an axis with equal bounds draws nothing).
- `FloatCurve`: sorted keys (time, value), `AddKey`, `RemoveKeyAt`, `Clear`. `Evaluate(time)` clamps time to 0..1, is linear between keys, holds the first/last key value outside them and returns 0 when empty. Factories: `Constant`, `FadeIn`, `FadeOut`, `Bell`, `Pulse`, `EaseOut`, `Pop`.
- `ColorGradient`: separate sorted colour keys and alpha keys, `Evaluate(time)`; when alpha keys exist they override the colour alpha. A colour key also has an `Intensity` (0 or more, 1 by default, [ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md)): `EvaluateIntensity(time)` interpolates the intensities of the colour keys linearly, held before the first and after the last, 1 without key; `Evaluate` does not read it. Factories: `Constant`, `White`, `Fire`, `Smoke`, `MagicBlue`, `Spark`, `Ember`.
- `ParticleRandom`: small deterministic generator (`NextUInt`, `NextFloat01`, `NextFloat`, `NextInt` inclusive bounds) seeded per emitter.

## Parameters

`ParticleEffectAsset.Parameters` is a list of `ParticleParameter` (`Name`, `Type`, `DefaultNumber`, `DefaultVector`, `DefaultColor`, `Minimum`, `Maximum`), and `EmitterModule.Bindings` links a setting, by its key, to one of them (`ParticleParameterBinding(Parameter, Mode)`, [ADR-0657](../decisions/0657-a-particle-effect-declares-typed-parameters.md)). In the file:

```json
"parameters": [
  { "name": "density", "type": "number", "default": 1.0, "min": 0.0, "max": 4.0 },
  { "name": "tint", "type": "color", "default": { "r": 255, "g": 180, "b": 80, "a": 255 } }
]
```

```json
{ "type": "rate", "rate": 45.0, "bindings": { "rate": { "parameter": "density", "mode": "multiply" } } }
```

`mode` is `multiply` or `replace`, and both keys of a link are required in the file. A `vector` default is `x`, `y`, `z`.

| Mode | Settings that accept it |
|---|---|
| `multiply` | number settings, ranges and curves take a `number`; three-axis settings also take a `vector`; colours and gradients take only a `color` |
| `replace` | a plain number, vector or colour setting, by a parameter of the same type. A range, a curve or a gradient cannot be replaced |

Integers, toggles, lists of choices, textures, models, the blend and sort modes, bursts, ribbon smoothing, the maximum of particles, the discrete grids (birth velocity, mesh yaw and the jitter of the ground) and `camera_offset` cannot be linked. The `jitter` and `jitter_interval_seconds` of a ribbon are plain numbers and can be linked. A range that a value brings down to a single number draws no random number any more, so the later draws of the emitter shift: the particles stay reproducible, but not the same draw for draw.

## Runtime

### ParticleRuntimeInstance and ParticleEmitterRuntime

`ParticleRuntimeInstance(asset, randomSeed = 1)` creates one `ParticleEmitterRuntime` per emitter (emitter seed `randomSeed + index * 747796405`; a zero seed becomes 1). Each emitter preallocates `Particle[MaxParticles]`, an alive list and a free list; nothing is resized during `Update` or `Draw`, and spawning stops silently when the pool is full. `Particle` (`Runtime/Particle.cs`) holds `IsAlive`, `Age`, `Lifetime`, `Position`, `InitialVelocity`, `Velocity`, `StartSize`, `Size`, `Rotation`, `AngularVelocity`, `StartColor`, `Color`, `Alpha`, `FlipbookStartFrame`, `FlipbookFrame` (the cell of the sheet drawn), `FlipbookRow`.

Instance members: `Play`, `Pause`, `Stop(clearParticles)`, `Restart(clearParticles = true)`, `Emit(count)`, `Update(dt)` (returns emitted count), `UpdateEmission`, `AdvancePlayback`, `Clear`, `UpdateBounds`, `PlaybackState`, `SimulationSpeed`, `EmissionScale` (both finite and not negative), `AliveCount`, `IsAlive`, `Bounds`/`HasBounds` and `Metrics` (`ParticleRuntimeMetrics`: `Capacity`, `AliveCount`, `DeadCount`, `LastEmittedCount`, `LastKilledCount`, `MaxAliveCountReached`, `MaxReached`, `SimulationCpuMilliseconds`).

### Playback and emission

- `PlaybackTime` advances by `dt * SimulationSpeed` while `Playing`. Before `StartDelay` nothing is emitted. A looping emitter cycles every `Duration`; a non-looping emitter goes to `Stopped` once the active time reaches `Duration` (living particles keep simulating; `IsAlive` stays true while any is alive).
- Continuous emission: the sum of the `RateModule.Rate` values times `EmissionScale`, in particles per second, with a fractional accumulator, so low frame rates lose no particles.
- Bursts: `ParticleBurst.Time` is in seconds inside the cycle (it must be between 0 and `Duration` to fire), and fires once per cycle when the playback crosses it. The count is sampled between `CountMin` and `CountMax` and multiplied by `EmissionScale`. A burst at time 0 fires on the first active update.
- `Emit(count)` spawns immediately on every emitter, whatever the playback state.
- `Stop` resets playback time, cycle and the emission accumulator, and re-seeds the random generator from the emitter seed (a restart replays the same sequence).
- `Paused` freezes emission and simulation; `SimulationSpeed <= 0` freezes both too.

### Step playback (ADR-0351)

`ParticleRuntimeInstance.Step(stepsPerSecond)` (and `ParticleEmitterRuntime.Step`) plays one whole step of a game-driven clock, for an owner that counts steps (a visual effect on a director of fixed steps, see [visual-effects.md](visual-effects.md)). Age and time are whole step counts converted to `step / rate` in double precision, so the births, deaths and frames do not depend on float rounding. With `c` the steps per second and `k` the step of the emitter (0 for the first step it plays):

- an emitter of rate `r` spawns at step `k` `floor((k+1)·r/c) − floor(k·r/c)` particles while `k < Duration·c`; `StartDelay` counts in whole steps; a non-looping emitter stops at step `Duration·c` (excluded) and its living particles keep ageing;
- a burst at emitter time `t` leaves at step `round(t·c)` (the burst at 0 at step 0, after the start delay). For a non-looping emitter a burst up to `Duration` still leaves at its rounded step. For a looping emitter a burst exactly at `Duration`, or one that rounds into the next cycle, fires once on the last step of its own cycle; the next cycle's burst at 0 fires separately on its first step;
- a particle is drawn at the age 0, with its curves at 0, for the whole step of its birth;
- a particle of life `L` dies at the step `round(L·c)` of its age, after at least one step; a life of one step is drawn at the age 0 only, so that particle is never seen when its size or its opacity starts at 0: give the curve a first key above 0, or the particle a longer life;
- the flipbook frame is `start + floor(age·fps/c)` (1e-9 tolerance), `age` in steps; `SimulationSpeed` is not read; a paused emitter does not advance.

`Step` allocates nothing and returns the number of particles born. `Update(dt)` is unchanged.

### Spawning (`ParticleEmitterProgram`)

Position and direction come from `ParticleShapeSampler.Sample`:

| Shape | Position | Direction |
|---|---|---|
| `Point` | origin | `+Y` |
| `Circle` (XY plane) | random angle in `[0, ArcDegrees[`; radius uniform in the disc, or exactly `Radius` with `EmitFromShell` | outward from the centre (`+Y` at the centre); with `DirectionFromAngle`, along the angle whatever the radius |
| `Box` | uniform in the box of `Size` (or on one random face with `EmitFromShell`) | outward; the face normal on the shell |
| `Sphere` | uniform in the volume of `Radius`, or on the surface with `EmitFromShell` | outward |
| `Cone` | origin | uniformly inside the cone of half-angle `AngleDegrees` around `+Y` (on the cone surface with `EmitFromShell`) |

Then `RotationDegrees`, when not zero, turns the position and the direction (the origin of the emitter stays the pivot). Then `Lifetime`, `Speed`, `Size` (one number drawn for both axes with `UniformSize`) are sampled (lifetime floored at 0.0001 s), `Rotation` and `AngularVelocity` are authored in degrees and stored in radians, and `StartColor`, the flipbook frame and mirroring are initialized. The `AddVelocityModule` velocities are then sampled in X/Y/Z order, one module after the other; an optional grid replaces the continuous range on its axis. In `World` space the sampled position and direction are transformed by the emitter world matrix at spawn time, and the velocity addition is rotated without scale. The optional mesh yaw is drawn last and stored in degrees, separately from billboard rotation. The quad renderer does not use it. Omitted grids preserve the legacy draw sequence; a singleton consumes no random number.

### Update

For each living particle: `Age += dt`; at `Age >= Lifetime` it is killed. Otherwise `Velocity += (gravity accelerations + attractions, vortices and directional forces) * dt`; when `Drag > 0`, `Velocity *= max(0, 1 - Drag * dt)`; `Position += Velocity * VelocityOverLifetime(t) * dt`, less the excess of the [directional forces](#directional-force), then the orbits and the radial forces move it; when `Damping` is not zero, `Velocity.{X,Y,Z} *= exp(-Damping.{X,Y,Z} * dt)` after the move; `Rotation += AngularVelocity * dt`; `Size = StartSize * SizeOverLifetime(t)`; `Color = StartColor * ColorOverLifetime(t)` (per channel product); `Alpha = Color.A / 255 * AlphaOverLifetime(t)`; the flipbook frame is resolved. `t` is `Age / Lifetime`. The size, the colour, the intensity, the alpha and the frame of a particle that is born are given by the same formulas at `t = 0` ([ADR-0460](../decisions/0460-a-particle-is-born-with-its-curves.md)).

### The module stack

`ParticleEmitterDefinition.Modules` ([ADR-0656](../decisions/0656-a-particle-emitter-is-a-stack-of-modules.md)) holds the settings of the emission, of the birth of the particles, of their update and of their drawing. The groups run in a fixed order (emission, birth, forces, move, after the move, look, drawing), and a group in the order of the list. Moving a module to another group's place changes nothing. A module with `Enabled` false behaves as if it were absent. Which modules are there is read when the runtime is built; their values are read at each step, except those of a force. `FindModule<T>()` and `GetOrAddModule<T>()` reach a module.

| Module | Members (default) | Per emitter |
|---|---|---|
| `RateModule` | see [Modules](#modules); without one, nothing is emitted on its own | any, added up |
| `BurstsModule` | see [Modules](#modules) | any, in the order of the stack |
| `ParticleModule` | see [Modules](#modules); always there | one |
| `ShapeModule` | see [Modules](#modules); without one, a particle is born at the origin and leaves upward | one |
| `AddVelocityModule` | see [Modules](#modules) | any, added up |
| `FlipModule` | see [Modules](#modules) | one |
| `GravityModule` | `Acceleration` `(0, -9.81, 0)`, in m/s² | any, added up |
| `AttractionModule`, `VortexModule`, `DirectionalModule`, `OrbitModule`, `RadialModule` | see [Forces](#forces) | any |
| `DragModule` | `Drag` 0 (not negative), applied before the move | one |
| `MoveModule` | none; always there | one |
| `SpeedOverLifeModule` | `Curve` (constant 1): multiplies the move, not the velocity | any, multiplied |
| `GroundModule` | see [Ground collision](#ground-collision) | one |
| `DampingModule` | `Damping` `(0, 0, 0)` (per axis, in 1/s, finite and not negative: after the move the velocity is multiplied by `exp(-Damping * dt)` on each axis) | one |
| `SizeOverLifeModule`, `AlphaOverLifeModule` | `Curve` (constant 1) | any, multiplied |
| `ColorOverLifeModule` | `Gradient` (white) | any, multiplied |
| `DrawModule` | see [Modules](#modules); always there | one |
| `FlipbookModule` | see [Modules](#modules); without one, the whole texture is drawn | one |
| `RibbonModule` | see [Ribbons](#ribbons); without one, no ribbon | one |
| `MeshRotationModule` | `YawDegrees` (`DiscreteFloatRange`, none), `RotationDegrees` and `AngularVelocity` (`Vector3Range`) zero, `AngularDamping` 0, `AngularVelocityOverLife` (constant 1), for `Mesh` only (see [Mesh rotation](#mesh-rotation)) | one |

A file holds the whole stack, repeated and switched-off modules included (see [Serialization](#serialization)). The [particles editor](../editor/particles-editor.md) shows the stack and adds, duplicates, moves, switches off and removes its modules.

### Moving C# code from the fixed groups

Code written for the fixed groups of a definition reads modules instead. `M<T>()` below stands for `emitter.FindModule<T>()`, which returns **null** when the emitter has no module of that type: a converted file only holds a module for a setting that differs from the default, so `Renderer.Flipbook.FrameCount`, 1 before, is a null `FindModule<FlipbookModule>()`. `GetOrAddModule<T>()` adds the module and returns it.

| Before | Now |
|---|---|
| `Name`, `EmitterId`, `SubEmitters`, `Enabled`, `Duration`, `Looping`, `StartDelay`, `MaxParticles`, `ClearMeshRotation()` | unchanged |
| `Emission.RateOverTime` | `M<RateModule>().Rate` |
| `Emission.Bursts` | `M<BurstsModule>().Bursts` |
| `Shape.*` | `M<ShapeModule>()`, same names |
| `Initial.Lifetime`, `Speed`, `Rotation`, `AngularVelocity`, `Size`, `UniformSize`, `StartColor` | `M<ParticleModule>()`, same names |
| `Initial.VelocityAdd` | `M<AddVelocityModule>().Velocity` |
| `Initial.VelocityAddXGrid`, `VelocityAddYGrid`, `VelocityAddZGrid` | `M<AddVelocityModule>().XGrid`, `YGrid`, `ZGrid` |
| `Initial.MeshYawDegrees`, `MeshRotationDegrees`, `MeshAngularVelocity` | `M<MeshRotationModule>().YawDegrees`, `RotationDegrees`, `AngularVelocity` |
| `Flip.XProbability`, `YProbability` | `M<FlipModule>()`, same names |
| `Simulation.SimulationSpace` | `SimulationSpace` of the emitter |
| `Simulation.Gravity`, `GravityScale` | `M<GravityModule>().Acceleration`, their product |
| `Simulation.Drag` | `M<DragModule>().Drag` |
| `Simulation.Damping` | `M<DampingModule>().Damping` |
| `Simulation.Forces` | one `AttractionModule`, `VortexModule`, `DirectionalModule`, `OrbitModule` or `RadialModule` per force |
| `Simulation.SizeOverLifetime`, `AlphaOverLifetime`, `VelocityOverLifetime` | `Curve` of `SizeOverLifeModule`, `AlphaOverLifeModule`, `SpeedOverLifeModule` |
| `Simulation.ColorOverLifetime` | `M<ColorOverLifeModule>().Gradient` |
| `Simulation.MeshAngularDamping`, `MeshAngularVelocityOverLifetime` | `M<MeshRotationModule>().AngularDamping`, `AngularVelocityOverLife` |
| `Collision.*` | `M<GroundModule>()`, same names |
| `Renderer.*`, except `Flipbook` | `M<DrawModule>()`, same names |
| `Renderer.Flipbook.*` | `M<FlipbookModule>()`, same names |
| `Trail.*` | `M<RibbonModule>()`, same names |
| a group set to `null` (`Collision`, `Trail`) | the module is not in the stack |

Types:

| Before | Now |
|---|---|
| `ParticleEmissionModule` | `RateModule` and `BurstsModule` |
| `ParticleShapeModule` | `ShapeModule` |
| `ParticleInitialModule` | `ParticleModule`, `AddVelocityModule`, `MeshRotationModule` |
| `ParticleFlipModule` | `FlipModule` |
| `ParticleSimulationModule` | the update modules above |
| `ParticleGroundCollisionModule` | `GroundModule` |
| `ParticleRendererModule`, `ParticleFlipbookModule` | `DrawModule`, `FlipbookModule` |
| `ParticleTrailModule` (`MinPoints`, `MaxPointsLimit`, `PointBudget`, `GetRibbonCount`, `GetPointCount`) | `RibbonModule`, same members |
| `ParticleForce`, its `Type` | `ForceModule` (`ForceModule.Create(type)`), its `ForceType` |
| `ParticleEffectAssetJsonSerializer.MigrateToCurrent` | removed: `Load` reads the older versions |

Behaviour of code that builds an emitter: a new emitter holds `particle`, `move` and `draw` only, so it emits nothing until a `RateModule` or a `BurstsModule` is added (a fixed group emitted 10 per second), and a `GravityModule` acts as soon as it is added, at (0, -9.81, 0) (the gravity factor was 0).

A file written by code in version 11 uses other keys than the older versions (the older ones are still read):

| Versions 1 to 10 | Version 11 |
|---|---|
| `emission.rate_over_time`, `emission.bursts` | `rate.rate`, `bursts.bursts` |
| `shape.*` | `shape`, same keys |
| `initial.lifetime`, `speed`, `rotation`, `angular_velocity`, `size`, `uniform_size`, `start_color` | `particle`, same keys |
| `initial.velocity_add`, `velocity_add_grid.x/y/z` | `add_velocity.velocity`, `x_grid`, `y_grid`, `z_grid` |
| `initial.mesh_yaw_degrees`, `mesh_rotation_degrees`, `mesh_angular_velocity` | `mesh_rotation.yaw_degrees`, `rotation_degrees`, `angular_velocity` |
| `flip.*` | `flip`, same keys |
| `simulation.simulation_space` | `simulation_space` of the emitter |
| `simulation.gravity` × `gravity_scale` | `gravity.acceleration` |
| `simulation.drag`, `damping` | `drag.drag`, `damping.damping` |
| `simulation.size_over_lifetime`, `alpha_over_lifetime`, `velocity_over_lifetime` | `curve` of `size_over_life`, `alpha_over_life`, `speed_over_life` |
| `simulation.color_over_lifetime` | `color_over_life.gradient` |
| `simulation.forces[]` | one module per force, named by its `type` |
| `simulation.mesh_angular_damping`, `mesh_angular_velocity_over_lifetime` | `mesh_rotation.angular_damping`, `angular_velocity_over_lifetime` |
| `collision.*`, `collision.jitter.x/y/z` | `ground`, same keys, `jitter_x`, `jitter_y`, `jitter_z` |
| `renderer.*`, `renderer.flipbook.*` | `draw` and `flipbook`, same keys |
| `trail.*` | `ribbon`, same keys |

### Forces

A force ([ADR-0439](../decisions/0439-particle-forces.md)) is one module of the stack: `AttractionModule`, `VortexModule`, `OrbitModule`, `RadialModule` or `DirectionalModule`, all `ForceModule`, applied to every particle in the order of the stack. It has a `Center`, an `Axis` through it, a `Strength` range drawn once per particle at its birth and an `OverLifetime` curve that multiplies the strength.

| Type | Strength | Effect |
|---|---|---|
| `Attraction` | m/s² | Accelerates towards the centre (`From` `Point`) or the axis (`From` `Axis`); a negative strength pushes away. It overshoots, as any acceleration does. |
| `Vortex` | m/s² | Accelerates around the axis, counterclockwise seen from its tip when positive. |
| `Orbit` | degrees/s | Turns the position around the axis, counterclockwise seen from its tip when positive. The radius does not change. |
| `Radial` | m/s | Moves away from the centre or the axis; a negative strength brings closer and stops there, without overshooting. |
| `Directional` | m/s² | Accelerates along `Axis`, the same everywhere; a negative strength pushes the other way. See [Directional force](#directional-force). |

`Attraction`, `Vortex` and `Directional` change the velocity, like gravity: drag, damping and the speed over life act on them. `Orbit` and `Radial` move the position and leave the stored velocity alone; their angle and distance use the exact mean of the curve over the step, so they do not depend on the step rate. The centre and the axis are in the axes of the emitter: in `World` space they follow its current matrix, and its scale never tilts the axis. An emitter without a force keeps its particles bit for bit.

Shapes and forces combine into the usual motions: a circle and an `Orbit` give a turning ring, a sphere shell and a negative `Radial` a convergence, an `Orbit`, a `Radial` with a curve and a start velocity along the axis a rising spiral whose radius changes.

Limits:

- With a ground collision, a resting particle keeps only the horizontal part of an `Orbit` or a `Radial`, and any other is held at the plane until its contact, at the next step. A tilted `Orbit` that crosses the plane is safe, but its result depends on the step rate.
- A start velocity away from the centre with an `Orbit` is not a spiral, since the velocity does not turn: use a `Radial`.
- In `Local` space the metres of a force follow the scale of the emitter when it is drawn; in `World` space they do not.
- No noise, no vector field, no falloff with distance, and no centre on another entity.

### Directional force

A `Directional` force ([ADR-0548](../decisions/0548-a-directional-force-pushes-particles-the-same-way-at-any-step-rate.md)) is a wind, a jet or a lift: an acceleration of `Strength` m/s² along `Axis`, times `OverLifetime`. It does not read `Center`. `Space` gives the axes of the direction:

| Simulation space | `Space` `Local` (default) | `Space` `World` |
|---|---|---|
| `World` | Turns with the emitter, for the living particles too. The velocity already gained stays in the world, so a jet bends. The scale is ignored; a mirror mirrors the direction, except when an effect gives the emission its rotation. | Fixed in the world. |
| `Local` | Fixed in the emitter: push, positions and velocities turn together, and the scale and the mirror of the emitter apply when it is drawn. | Fixed in the world, with the written strength, under any rotation, scale or mirror. The velocity already gained turns and grows with the emitter. |

```csharp
emitter.Modules.Add(new DirectionalModule
{
    Axis = Vector3.Right,
    Space = ParticleSimulationSpace.World,
    Strength = new FloatRange(4f, 6f),
    OverLifetime = FloatCurve.FadeIn(),
});
```

The velocity and the position do not depend on the step rate. Gravity, `Attraction` and `Vortex` keep their own integration, which moves a particle by its velocity at the end of the step: a gravity and a directional force of the same value do **not** end at exactly the same place at a low step rate. Under 10 m/s² for 1 s, the directional force gives 5 m at any rate; the gravity gives 5.33 m at 15 steps per second and 5.08 m at 60.

Limits:

- With a drag, a damping, a velocity curve that varies or an emitter that turns, the result only converges with the step rate. Under a constant force from rest with a drag of 1, the distance after 1 s is 7.4 % short of the exact one at 15 steps per second, and 1.9 % at 60.
- With a ground collision, the force follows the integration of the gravity, as the bounces do.
- A `Local` emitter with a scale of zero on an axis has no `World` direction: the force does nothing until the scale comes back.
- When its parent has an uneven scale, a turned emitter has axes that are no longer square: a `Local` direction in a `World` simulation is then slightly tilted, as the axis of the other forces.

### Mesh rotation

In `Mesh` render mode ([ADR-0408](../decisions/0408-mesh-particles-rotate-on-three-axes.md)) the orientation of a particle is its own rotation, then its base orientation:

- **Base orientation** (`DrawModule.MeshAlignment`): `Emitter` keeps the axes of the emitter, as without these settings. `Velocity` points the front of the model (`Vector3.Forward`, -Z) along the motion of the particle, orbits and radial forces included, from its birth on; a particle that stops keeps its last direction, and one that never moved has its launch direction. `CameraPlane` gives the model the orientation of the camera of each view: every model is parallel to the screen, its +Z side towards the viewer.
- **Own rotation**, in the axes of the base: `MeshRotationModule.RotationDegrees` is drawn per axis at birth, on top of the yaw, with the convention of a `mesh` element of a visual effect (Z, then X, then Y). `MeshRotationModule.AngularVelocity` is one vector drawn per axis, in degrees per second: its direction is the axis of the turn, its length the speed. A dart can thus spin around its own length and a halo turn while it faces the camera.

Each step turns the particle by its angular velocity times the exact mean of `MeshRotationModule.AngularVelocityOverLife` over the step, then `MeshRotationModule.AngularDamping` slows it by `exp(-damping * dt)`. Without damping or contact, the orientation does not depend on the step rate. `GroundModule.AngularRetention` (0 to 1, 1 by default) multiplies the angular velocity at each contact, and a particle at rest stops turning. The turn of the step of a contact uses the angular velocity before it.

This is not a rigid body: the collision stays the one of a point, so a tumbling model can cross the ground plane; a slightly higher plane hides it. With any of these settings, the bounds hold the sphere that contains the model in every orientation. Another render mode refuses them.

### Ground collision

With an optional `GroundModule` ([ADR-0371](../decisions/0371-particle-meshes-and-contact-events.md)), the position is a point moving against `Y = GroundHeight` in world units, independent of world physics and its up axis. Collision requires `World` space and a non-negative velocity curve. The segment after gravity, drag and the velocity curve determines the first entering contact. Subtract the remaining time's vertical gravity change from the end-of-step vertical velocity before reflecting it by restitution. Scale tangential velocity by retention, add the optional signed X/Y/Z grid samples in world units/s, and clamp outgoing vertical velocity to zero or more. If the particle does not enter support, apply vertical gravity for the remaining time before moving. The remaining move still uses the same curve multiplier, with no second drag application; per-axis damping comes last.

A point below the plane starts its move at the plane. By default, an outgoing vertical speed at most `abs(gravity.Y) * dt` enters support with zero vertical velocity. With an explicit `rest_speed` ([ADR-0374](../decisions/0374-configurable-particle-ground-rest-speed.md)), the finite non-negative threshold in world m/s replaces that automatic comparison. It applies to the stored outgoing Y speed before the remaining gravity and before the speed over life; zero only settles a zero-speed rebound. The explicit path keeps the discrete move if it ends above the plane, otherwise it checks the analytical flight. A return within the remainder is held at the landing point and delivered on the next live step; lifetime expiry still wins.

A supported point slides or rests without further impacts until it leaves the plane. A positive `ContactLimit` kills the particle at that numbered contact, without sampling a bounce; zero means unlimited. The update records the contact point and one-based ordinal before recycling. Both elapsed and fixed-step playback use this contact law; there is no rigid body or world query.

Flipbook frame (`ParticleEmitterRuntime.ResolveFlipbookFrame`): with `FramesPerSecond > 0` the frame is `start + floor(age * fps)` wrapped over the frame count; otherwise `start + floor(clamp(FrameOverLifetime(t), 0, 1) * frameCount)` clamped to the last frame. The frame is chosen per particle, with no frame events.

Flipbook rows ([ADR-0384](../decisions/0384-effect-mesh-rotation-flipbook-and-particle-rows.md)): with `Animation` `SingleRow` a particle plays the cells of one row, `FrameCount` cells at most `Columns`, by the same frames per second or curve (`RandomStartFrame` draws a start cell in the row); the drawn cell is `row × columns + frame`. The row is `Row` with `RowMode` `Fixed`, or drawn at birth with `Random`, `NextInt(0, rows − 1)`, after every other draw of the birth (velocity grids and mesh yaw included): an emitter without a random row keeps its random sequence. `FlipbookFrame` holds the cell, so the render snapshot of ADR-0378 draws it with its step. Every row has the same length.

### Simulation space and bounds

`Local` keeps positions in emitter-local space; `World` stores them in world space. `ParticleRenderPacketExtractor` draws a `World` particle at `Particle.Position` and a `Local` particle at its position transformed by the world matrix of the instance, which is the position used for the distance to the eye, the sort and the camera offset; the world matrix is also applied to the bounds (`WorldBounds` of a `Local` emitter is the local box transformed by the world matrix). The built-in editor presets and the demo all use `World`.

`UpdateBounds` builds an axis-aligned box from living particle positions padded by half the largest size component; `ParticleRuntimeInstance.Bounds` is the union of the emitters.

### Sub-emission

An emitter can route `Birth`, `Contact` or `Death` to a dedicated `World` emitter in the same effect ([ADR-0371](../decisions/0371-particle-meshes-and-contact-events.md)). Birth uses the initial position; contact uses the intersection and its one-based ordinal; death uses the last valid position, with the cause recorded as lifetime or contact. A terminal contact is captured before its death. Stopping or clearing does not dispatch death. The child starts at the exact event position in world space; the target supplies its own launch direction and velocity, not the parent's.

The instance captures events by value, up to three per source pool slot per call. It drains them in source order, then capture order, then rule order. `Step` and `Update` drain after all ordinary simulation and before bounds, so new children have age zero at return regardless of target order. `Emit` and `UpdateEmission` drain births immediately and include the children in their return counts. `AdvancePlayback` neither emits nor queues events. Targets ignore ordinary rates, bursts and emitter clocks but their live particles are simulated on the same instance clock, even after the source stops emitting.

If the target pool is full, existing children are left alive and extra births are counted in `ParticleRuntimeInstance.RejectedSubEmitterBirthCount`. Clear, or a stop or restart that clears particles, resets the counter. Routes are resolved once when the runtime is created. Missing or duplicate identifiers, `Local` targets, self-links and chains are invalid.

### Compiled passes

A `ParticleEmitterRuntime` compiles the stack of its definition into an internal `ParticleEmitterProgram` when it is built: one pass per module that has work, run over the living particles. Which modules exist is read then; a setting changed while the effect plays is followed only if its module was already there.

## Rendering

### Packets and sorting

`ParticleRenderPacketExtractor.Extract(instance, cameraPosition, colorTint, destination)` clears `destination` and adds one `ParticleRenderPacket` per living particle: position, size, rotation, colour (particle colour multiplied by `ColorTint`), alpha, texture id, flipbook columns/rows/frame, blend mode, sort mode, render mode, depth test/write, render queue, layer, emitter and particle index, and squared camera distance.

`ParticleRendererComponent` (`DrawableGameComponent`, `IViewFlushableRenderer`) collects packets with `Submit` and draws them in `Flush(in RenderFrame, RenderStats)`. `ParticleRenderPacketSorter` (insertion sort) orders by `RenderQueue`, then `Layer`, then, when either packet has `SortMode.Distance`, far to near. `ParticleSortMode.Layer` has no behaviour of its own: queue and layer always apply. This order holds inside one component; the components are sorted as whole objects with the translucent sprites and meshes ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)).

### HDR colour

A particle has a `ColorIntensity` ([ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md)): the intensity of `start_color` at 0, times that of `color_over_lifetime` at its relative age, from its birth on; no random draw is added and the 8-bit colour does not change. The packet carries `ColorScale`, that intensity times the factor of the `particles` element of a visual effect (`ParticleSystemComponent.ColorScale`, run time only, (1, 1, 1) by default). Quads are drawn by the technique `TexturedPrimitive_HdrScale` of `TexturedPrimitive.fx` on the clone of the renderer, with the factor as a second texture coordinate: `(c / k, k)`, `k = max(1, max(c))`, computed on the CPU, and the pixel `decode(texel × colour × c / k) × k`. A negative or non-finite component of the factor is drawn as 0, as for a `Mesh` particle. Quads of the factor 1, those of a [ribbon](#ribbons) or of a stretched billboard included, are drawn with the technique `TexturedPrimitive`, so their pixels are those from before the factor, bit for bit: on OpenGL the factor of `TexturedPrimitive_HdrScale` is interpolated, and an interpolated 1 can move a pixel by one level. The UI keeps that technique on its own instance of the effect. A `Mesh` particle gives its 8-bit colour to `StaticModelEffectDraw.ColorMultiplier` and its factor to `ColorIntensity`, so it has the value of a quad of the same factor. On an 8-bit target each channel is clamped to 1 by the target; the legacy colour pipeline draws into the target of the view, never into the HDR target.

### Drawing

`Billboard` and `Sprite` packets use the existing camera-facing quad path. Consecutive quads with the same blend mode, depth test, depth write and texture share a draw, cut where the HDR factor changes between 1 and another value; a `Mesh` packet ends the batch. Scene particle systems reserve packet and quad storage when prepared, from their declared capacities. The pass owns vertex bindings (empty at entry and exit) and restores the previous blend, depth stencil, rasterizer, sampler 0, texture 0 and index buffer.

The optional [billboard pivot (ADR-0375)](../decisions/0375-particle-billboard-render-pivots.md) anchors a point of the displayed flipbook cell at the drawn particle position. Its signed components are fractions of the current width and height from the center, with positive X to the right and positive Y up before rotation. For example, `(0, -0.5)` places the bottom edge at the anchor. Mirroring preserves the anchored point of the image, and rotating or animating the size moves the quad around that anchor. Sorting still uses the simulated world position; the pivot does not change simulation, events, camera bias, UVs or the authoring bounds used before any particles are alive. Nonzero pivots widen the live world render bounds to enclose the offset quad. Mesh emitters cannot use a nonzero billboard pivot.

**Subtractive blend ([ADR-0438](../decisions/0438-particles-blend-subtractively.md)).** The colour of the particle, times its alpha and its HDR intensity, is taken away from the target: `target - rgb * a`. The alpha of the target does not change. Quads and meshes give the same result. The colour is the light removed, so a particle that takes more red than blue turns the image bluish. An 8-bit target stops at 0; a floating-point target (the linear HDR pipeline) can go below 0 between two draws, and a later additive particle then starts from that negative value.

`Mesh` uses one catalogued static model per emitter, with its node transforms, shared GPU geometry and base color materials. The unlit static effect shader keeps vertex colors and the optional model texture, modulated by particle color and opacity. `Size.X` scales the model uniformly. A world-space particle keeps the emitter orientation of its birth; a local-space particle composes its rotation with the current emitter rotation. It can also [turn, follow its motion or face the camera](#mesh-rotation). Bounds enclose the oriented, scaled model. Only Alpha, Additive or Subtractive blending with read-only depth is supported. A mesh emitter cannot use a quad texture, flipbook or mirroring, and a missing or incompatible model is reported rather than drawn as a quad.

The [catalogued contacts demo](demos-check-notes.md#catalogued-particle-contacts) combines the mesh and billboard paths. Mesh resources are shared, but each mesh part has a draw per visible particle; the stable insertion sort over compact keys is quadratic for a reversed distance queue. Use modest mesh counts and profile dense or heavily reordered queues. On the point-contact path, restitutions are not a promise of the same bounce trajectory at different cadences: gravity and the remaining segment are evaluated once per step, and the support threshold is proportional to that step's duration. Even at a fixed cadence and restitution 1, the measured bounce apex dropped by about 7% per bounce at 60 Hz and 14% at 30 Hz.

Textures are resolved from `TextureAssetId` through `AssetContentManager.Acquire<TextureAsset>` and cached; an empty id, a missing asset or a load failure uses a 2x2 magenta/white fallback texture, without a log message; failed loads are not retried on every frame (D3, see [particles.md](particles.md#limitations)). Flipbook UVs are computed per packet from columns, rows and frame index (`GetFlipbookTextureCoordinates`).

Counters on the component (reset each `Update`): `FrameFlushedParticleCount`, `FrameDrawCallCount`, `FrameTextureBindCount`, `FrameStateChangeCount`, `FrameFlushCpuMilliseconds`; they also feed `RenderStats` (`ParticleCount`, `TransparentItems`, `ParticleRenderCpuMilliseconds`, state changes, effect binds).

### Stretched billboards

`RenderMode = StretchedBillboard` ([ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md)) draws each particle as a quad along its motion: rain, sparks, speed lines.

- **Direction.** The top edge of the image is the front. The quad lies along the motion of the particle, orbits and radial forces included, and turns around it to face the camera of each view. A particle born without speed takes the direction of its emission shape, so a still particle can be a radial line; one that stops keeps its last direction. `Rotation` is not read. Seen end on, along the line of sight, the particle is drawn as a plain billboard.
- **Length.** `Size.Y * LengthScale + speed * SpeedScale`. `SpeedScale` is in seconds of motion: 0.05 adds 0.5 m at 10 m/s, and the length does not depend on the frame rate. `Size.X` is the width. The speed is the one in world space, so the scale of the emitter counts for a `Local` particle.
- **Colours.** `StretchFrontColor` and `StretchBackColor` multiply the colour of the particle at each end. A back of alpha 0 makes a line that fades without a texture.
- The billboard pivot, the flipbook and the mirroring are those of a billboard. The bounds hold the drawn length. Another render mode refuses these settings.

### Ribbons

`RibbonModule` ([ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md)) gives each particle of the emitter a ribbon that follows the path it took: a comet, a spark, a line in orbit.

| Member | Default | Meaning |
|---|---|---|
| `LifetimeSeconds` | 0.5 | how long a point stays where the particle passed; the tail is cut exactly there |
| `MinVertexDistance` | 0.05 | how far the particle goes before it leaves the next point |
| `MaxPoints` | 16 | 2 to 256, the head included; at the limit the oldest point goes and the ribbon gets shorter |
| `Width`, `WidthOverTrail` | 0.1, constant 1 | width in metres, times a curve |
| `ColorOverTrail` | white | gradient, with an [intensity](#hdr-colour) per key |
| `TextureAssetId`, `TextureMode` | none, `Stretch` | its own texture; `Stretch` lays it once over the lifetime, `RepeatPerSegment` once between two points |
| `Alignment`, `WidthAxis` | `Camera`, (0, 1, 0) | the ribbon faces the camera of each view, or keeps its width along an axis of the emitter |
| `Jitter`, `JitterIntervalSeconds` | 0, 0 | each point but the head moves sideways by up to `Jitter` metres, drawn again at each interval (0: once). The draw comes from the seed, so a replay gives the same ribbon. With smoothing, a sample closer than `Jitter` to the head, measured along the ribbon, moves in proportion less, and samples of one place stay together |
| `Smoothing` (`RibbonSmoothing`) | null: straight segments | `MaxSegmentLength` 0.05, `MaxSubdivisions` 8 (2 to 16): draws a curve through the points, see below |
| `InheritParticleColor` | true | multiplies by the colour, the alpha and the intensity of the particle |
| `DieWithParticle` | true | false: the ribbon stays where the particle died and runs out over its own lifetime |
| `DrawParticle` | true | false: only the ribbon is drawn |

- Curves and gradients read the age of a point over the lifetime: 0 at the head, 1 at the tail. The width thus follows the time, not the length; both are the same at a constant speed.
- The head is always on the particle. The ribbon of a particle at rest runs out, then starts again when it moves.
- **Smoothing** ([ADR-0418](../decisions/0418-smoothed-trails.md)). A fast particle leaves few points and its ribbon is a broken line. With `Smoothing`, the ribbon follows a curve that passes through every point; each stretch between two points is cut in pieces of `MaxSegmentLength` metres, `MaxSubdivisions` at most. Points, lifetime and the scale of a repeated texture do not change. The stretch next to the head moves a little when the next point comes, since its shape depends on it. A curve through three points for half a turn is smooth, not a true circle.
- The points follow the simulation space: a `Local` ribbon moves with the emitter, a `World` one stays where it was drawn, and a shift of the world origin moves it with the particles.
- The blend mode, depth, queue, layer, sorting and camera offset are those of the emitter. A ribbon is sorted as a whole, by its middle, and drawn before the particles of its emitter when nothing else orders them.
- An emitter whose last particle is dead stays alive while a ribbon is still seen.
- **Budget.** An emitter reserves `MaxParticles * MaxPoints` points, twice that with `DieWithParticle` off, and refuses more than 65,536. With smoothing, that number is multiplied by `MaxSubdivisions`. Set `MaxParticles` to what the effect needs before adding a trail.
- **Cost**, measured on one machine in Release for 500 ribbons of about 30 segments: 1.1 ms to build the quads and 0.9 ms to draw them in one call. When ribbons and particles alternate under two textures, each change is a draw call: 1,000 calls took 4.4 ms. Sort by distance only when the blend mode needs it.
- **Limits.** A wide ribbon folds in a tight turn, smoothed or not. No tube, and no ribbon that links particles to each other.

## ParticleSystemComponent

`ParticleSystemComponent` (`[DisplayName("Particle System")]`, `SceneComponent`, `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs`):

| Property | JSON key | Default |
|---|---|---|
| `ParticleEffectAssetId` | `particle_effect_asset_id` | `Guid.Empty` |
| `PlayOnStart` | `play_on_start` | true |
| `LoopingOverride` | `looping_override` | empty: each emitter follows its own `Looping`; `true` or `false` is imposed on every emitter when the runtime is rebuilt. An older `looping: false` is read as `false`, `looping: true` as empty ([ADR-0584](../decisions/0584-the-effect-decides-its-loop-and-emitter-flags-take-effect.md)) |
| `SimulateInEditor` | `simulate_in_editor` | true |
| `SimulationSpeed` | `simulation_speed` | 1 (finite, not negative) |
| `EmissionScale` | `emission_scale` | 1 (finite, not negative) |
| `ColorTint` | `color_tint` | white |
| `DrawOrder` | `draw_order` | 0; the order of the whole effect among the translucent objects of the view ([particles.md](particles.md#order-among-the-translucent-objects)) |
| `ParameterOverrides` | `parameters` | empty; an object of names and values: a number, `{x,y,z}` or `{r,g,b,a}` (0 to 255). Written only when not empty |

Read-only: `ParticleEffectAsset`, `RuntimeInstance`, `LastEmittedCount`, `LastExtractedPacketCount`, `LastExtractionCpuMilliseconds`, `AlwaysVisible` (true when any emitter has `Renderer.AlwaysVisible`; the world then draws the entity in every view). Methods: `Play`, `Pause`, `Stop(clearParticles = true)`, `Restart(clearParticles = true)`, `Emit(count)`, `SetParticleEffectAsset(asset)` (the caller keeps ownership; plays with the seed of the asset), `SetParticleEffectAsset(asset, randomSeed)` (the same with another seed, so that an effect that plays one asset in several places draws a different, reproducible sequence for each), `ClearParticleEffectAsset`.

Owner-driven playback (ADR-0351): `OwnerDriven` (runtime value, not saved nor copied; default false) stops `Update` from advancing the instance. Its owner then calls `UpdateByOwner(seconds)` (elapsed time) or `StepByOwner(stepsPerSecond)` (one step of the laws of "Step playback"); both do nothing while the component is not active in the world and return the number of particles born. Drawing, bounds and the rest are unchanged. The parameter methods are `SetParameter(name, float, Vector3 or Color)`, `ResetParameter(name)` and `TryGetParameter(name, out value)` (see the [guide](particles.md#parameters)).

`ParticleRuntimeInstance.CameraOffsetOverride` (a nullable number, runtime only) replaces the camera offset of every emitter when the packets are extracted.

`InitializeWithWorld` finds the `ParticleRendererComponent` of the game, loads the asset by id (`AssetContentManager.Acquire`) and builds the runtime; it does not play. `OnEnable` restarts the effect from the beginning when `PlayOnStart` (ADR-0257), and `OnDisable` stops it and clears its particles. `Detach` releases the asset handle. `Update` runs at most once per `World.UpdateSequence`, only when the entity is enabled, and not in an editor-preview world when `SimulateInEditor` is false. `Draw` needs `World.CurrentRenderFrame`; it extracts packets with the frame camera position and submits them. `GetBoundingBox` returns the runtime bounds when there are living particles, otherwise an authoring estimate (largest of shape radius or box half-size plus half the largest particle size, at least 0.5, per emitter) transformed by the world matrix. `EditorEntityJsonSerializer.SaveParticleSystemComponent` writes the same keys.

## Serialization

`ParticleEffectAssetJsonSerializer` (`Load`, `CanMigrate`) reads the file and `ParticleEffectAssetJsonWriter.Save` (`CasaEngine.EditorServices`) writes it. A save writes, in `version` and `schema_version`, version 11, the module stack ([ADR-0656](../decisions/0656-a-particle-emitter-is-a-stack-of-modules.md)), or version 12 when the effect declares a parameter or a link ([ADR-0657](../decisions/0657-a-particle-effect-declares-typed-parameters.md)). `Load` accepts versions 1 to 12; a newer one throws `InvalidOperationException`; a file without a version header is read as version 2.

A version 11 or 12 file has `id`, `name`, `type` (`ParticleEffectAsset`), `version`, `schema_version`, `seed` (only when it differs from 1), `parameters` (version 12) and `emitters`. Each emitter has `name`, `enabled`, `duration`, `looping`, `start_delay`, `max_particles`, `simulation_space`, `modules`, and optionally `emitter_id` (a unique GUID, for the sources and targets of a sub-emission) and `subemitters`.

```json
{ "name": "Smoke", "simulation_space": "World",
  "modules": [
    { "type": "rate", "rate": 20 },
    { "type": "gravity", "acceleration": { "x": 0, "y": 0.5, "z": 0 } },
    { "type": "orbit", "enabled": false, "strength": { "min": 90, "max": 90 } }
  ] }
```

A module has its `type`, `enabled` (written only when false), its settings and, in version 12, its `bindings`. The editor writes every setting, except an optional one without a value (`yaw_degrees`, the grids, the jitters, `rest_speed`, `smoothing`). A missing key takes the default of a new module (see [the stack](#the-module-stack)). `particle`, `move` and `draw` are there even when the file does not name them.

| `type` | Settings |
|---|---|
| `rate` | `rate` |
| `bursts` | `bursts` (`time`, `count_min`, `count_max`) |
| `particle` | `lifetime`, `speed`, `rotation`, `angular_velocity`, `size`, `uniform_size`, `start_color` |
| `shape` | `shape_type`, `size`, `radius`, `angle_degrees`, `emit_from_shell`, `arc_degrees`, `rotation_degrees`, `direction_from_angle` |
| `add_velocity` | `velocity`, `x_grid`, `y_grid`, `z_grid` |
| `flip` | `x_probability`, `y_probability` |
| `mesh_rotation` | `yaw_degrees`, `rotation_degrees`, `angular_velocity`, `angular_damping`, `angular_velocity_over_lifetime` |
| `gravity` | `acceleration` |
| `attraction`, `radial` | `center`, `axis`, `from`, `strength`, `over_lifetime` |
| `vortex`, `orbit` | `center`, `axis`, `strength`, `over_lifetime` |
| `directional` | `axis`, `space`, `strength`, `over_lifetime` |
| `drag` | `drag` |
| `move` | none |
| `speed_over_life`, `size_over_life`, `alpha_over_life` | `curve` |
| `ground` | `ground_height`, `restitution`, `tangential_retention`, `angular_retention`, `contact_limit`, `rest_speed`, `jitter_x`, `jitter_y`, `jitter_z` |
| `damping` | `damping` |
| `color_over_life` | `gradient` |
| `draw` | `render_mode`, `texture_asset_id`, `model_asset_id`, `mesh_alignment`, `blend_mode`, `sort_mode`, `depth_test`, `depth_write`, `render_queue`, `layer`, `always_visible`, `camera_offset`, `billboard_pivot`, `length_scale`, `speed_scale`, `stretch_front_color`, `stretch_back_color` |
| `flipbook` | `columns`, `rows`, `frame_count`, `random_start_frame`, `frames_per_second`, `frame_over_lifetime`, `animation`, `row_mode`, `row` |
| `ribbon` | `lifetime_seconds`, `min_vertex_distance`, `max_points`, `width`, `width_over_trail`, `color_over_trail`, `texture_asset_id`, `texture_mode`, `alignment`, `width_axis`, `jitter`, `jitter_interval_seconds`, `inherit_particle_color`, `die_with_particle`, `draw_particle`, `smoothing` |

Each module type describes its settings once (`EmitterModuleType.Settings`: key, label, value type, bounds an editor offers, and the names of a closed list). The reader and the writer follow it.

A version 11 file is refused with the path of the key (for instance `emitters[0].modules[2].rate`) on a key of the effect, of an emitter or of a sub-emission rule that is not one of the ones above, on an unknown `type`, on a key that is not a setting of its module or not a key of the object a setting holds (a curve, a gradient, a range, a vector, a colour, a burst, a smoothing), on a curve without a key, on a curve or gradient key without one of its values (`intensity` is optional, and a list of colour keys or of alpha keys may be empty), on a value of the wrong kind or a non-finite number, on a second module of a type an emitter takes once, on a switched-off `particle`, `move` or `draw`, and on one of the objects of the older versions (`emission`, `shape`, `initial`, `flip`, `simulation`, `collision`, `renderer`, `trail`). `modules` is refused in an older file. The checks of the values are those of the older versions; their paths name the module by its index in the file, such as `emitters[0].modules[3]`.

### Versions 1 to 10

An older file is converted into a stack when it loads, then everything is common: it plays the same, and saving it writes version 11 with the same playback. A file that is only opened is not written. `version` 1 is read as 2. A value needs the version that introduced it: `intensity` v7, the flipbook row keys v6, `billboard_pivot` v5, `rest_speed` v4, discrete grids, Mesh rendering, ground collision and sub-emission v3, the `Subtractive` blend, the forces, the mesh rotation keys, stretched billboards and ribbons v8, the directional force v10. `gravity` and `gravity_scale` become one `gravity` module holding their product.

| Object | Keys |
|---|---|
| `emission` | `rate_over_time`, `bursts` (`time`, `count_min`, `count_max`) |
| `shape` | `shape_type`, `size` (`x`,`y`,`z`), `radius`, `angle_degrees`, `emit_from_shell`, `arc_degrees` (only when not 360), `rotation_degrees` (`x`,`y`,`z`, only when not zero), `direction_from_angle` (only when true) |
| `initial` | `lifetime`, `speed`, `rotation`, `angular_velocity` (`min`,`max`), `size` (`min`,`max` as `x`,`y`), `start_color`, `velocity_add` (`min`,`max` as `x`,`y`,`z`, only when not zero), `uniform_size` (only when true), `mesh_yaw_degrees` (optional grid), `mesh_rotation_degrees` and `mesh_angular_velocity` (v8, `min`,`max` as `x`,`y`,`z`, only when not zero), `velocity_add_grid` (optional `x`, `y`, `z` grids in world units/s) |
| `simulation` | `simulation_space`, `gravity`, `gravity_scale`, `drag`, `damping` (`x`,`y`,`z`, only when not zero), `size_over_lifetime`, `alpha_over_lifetime`, `velocity_over_lifetime` (`keys` of `time`,`value`), `color_over_lifetime`, `forces` (v8, only when not empty: `type` `attraction`, `vortex`, `orbit`, `radial` or, in v10, `directional`; `center` and `axis` (`x`,`y`,`z`, only when not `(0, 0, 0)` and `(0, 1, 0)`); `from` `point` or `axis`, for an attraction or a radial only; `space` `local` or `world`, for a directional only, which has no `center` (only when not `local`); `strength` (`min`,`max`); `over_lifetime` (only when not a constant 1)), `mesh_angular_damping` (v8, only when not 0), `mesh_angular_velocity_over_lifetime` (v8, only when not a constant 1) |
| `collision` | optional; `ground_height` (required finite world Y, including zero), `restitution` and `tangential_retention` in `[0,1]` (defaults 0 and 1), `contact_limit` (non-negative integer, default 0), `jitter` (optional signed `x`, `y`, `z` grids; omitted axes add zero), `rest_speed` (optional finite non-negative world m/s, v4 only; omit for the automatic threshold), `angular_retention` (v8, in `[0,1]`, only when not 1) |
| `subemitters` | optional ordered array; each rule has `event` (`Birth`, `Contact` or `Death`), `target_emitter_id` (GUID of a dedicated `World` emitter in the asset), and `count` (positive 32-bit integer) |
| `renderer` | `render_mode`, `model_asset_id` (static model GUID for `Mesh`), `texture_asset_id`, `flipbook` (`columns`, `rows`, `frame_count`, `random_start_frame`, `frames_per_second`, `frame_over_lifetime`; v6: `animation` `whole_sheet` or `single_row`, `row_mode` `fixed` or `random`, `row`, written only when not at their default, `row_mode` and `row` refused outside `single_row` and `row` refused with `random`), `blend_mode`, `sort_mode`, `depth_test`, `depth_write`, `render_queue`, `layer`, `always_visible`, `camera_offset` (only when not 0), `billboard_pivot` (v5; finite numeric `x` and `y`, omitted at `(0, 0)`), `mesh_alignment` (v8: `emitter`, `velocity` or `camera_plane`, only when not `emitter`), `length_scale`, `speed_scale`, `stretch_front_color` and `stretch_back_color` (v8, with `StretchedBillboard` only, written when not 1, 0 and white) |
| `flip` | `x_probability`, `y_probability` (the object is written only when one is above 0) |
| `trail` | optional (v8); `lifetime_seconds` and `width` (always written), then only when not at their default: `min_vertex_distance`, `max_points`, `width_over_trail`, `color_over_trail`, `texture_asset_id`, `texture_mode` (`stretch`, `repeat_per_segment`), `alignment` (`camera`, `axis`), `width_axis` (`x`,`y`,`z`), `jitter`, `jitter_interval_seconds`, `inherit_particle_color`, `die_with_particle`, `draw_particle`, `smoothing` (`max_segment_length`, `max_subdivisions`) |

A gradient is `color_keys` (`time`, `color` as `r`,`g`,`b`,`a`, `intensity` written only when not 1, v7) and `alpha_keys` (`time`, `alpha`). Enums are written by name. Textures are referenced by asset GUID (`texture_asset_id`), never by object. The keys `seed`, `flip` and `camera_offset` (ADR-0351) and the keys `arc_degrees`, `rotation_degrees`, `direction_from_angle`, `velocity_add`, `uniform_size` and `damping` (ADR-0356) are additive: a `.particle` that does not use them is read and written back with no new key and no changed value.

A discrete range is an object such as `{ "origin": -0.5, "step": 0.25, "count": 5 }`: it samples `-0.5`, `-0.25`, `0`, `0.25` or `0.5` with equal probability. The origin and positive step must be finite, the count a positive 32-bit integer, and the resulting points finite and distinct in single precision. An omitted axis keeps its continuous range. A singleton still configures an override (even at zero), but draws nothing. These keys require a v3 header in an older file.

## Editor

- **Billboard Pivot (size fractions)** in **Draw** is available for `Billboard` and `Sprite`. Set signed X/Y, or use the row reset to center. Switching to Mesh clears the pivot in the same undoable edit. See the [catalogued pivot demo](demos-check-notes.md#catalogued-billboard-pivots) for a comparison at a contact.
- **Content Browser**: `.particle` items open in `ParticleAssetInspectorPanel`; folders offer `Create Particle Preset` entries (Default, Fire Loop, Smoke Puff, Spark Burst, built in `CasaEngine.Editor/ParticleEmitterPresets.cs`). Assets get a thumbnail rendered by `ParticleSceneThumbnailRenderer` from a real preview scene, on a light background when an enabled emitter is `Subtractive` or `Multiply`.
- **Inspector** (`ParticleAssetInspectorPanel`): set the effect name and seed, add, remove or move emitters, add, duplicate, move, switch off and remove the modules of an emitter, and edit every setting of the selected module. **Add Velocity** has the discrete birth velocity grids; turn an axis grid off to use that axis's continuous velocity range. The emitter has its simulation space. The **Draw** module lets you select Mesh and a catalogued static model; mesh textures come from the model. In Mesh mode, the **Mesh Alignment** and the angular retention of a contact appear; leaving Mesh clears them in the same undoable edit. Each force is a module with the unit of its strength; the preview marks the centre, the axis and the turn of the selected one, or the direction of a directional force. **Render Mode** StretchedBillboard shows the length, speed and end colour rows; leaving it clears them in the same undoable edit. **Ribbon** shows its settings and its total of points against the budget; the preview says when **Max Points** shortens a ribbon. **Ground Collision** has the world-Y plane, restitution, tangential retention, contact limit and discrete bounce jitter. **Override Rest Speed** reveals a non-negative **Rest Speed (m/s)**; zero preserves positive rebounds, while switching the override off removes the field and restores the gravity-per-step threshold. **Sub Emitters** lists event rules and lets you choose a dedicated World emitter in the same asset. Names and ordering do not change links; removing an emitter also removes, in the same undoable edit, the rules of the other emitters that targeted it, and the status line says how many and from which emitters. Incomplete combinations remain undoable drafts; Save refuses a draft the asset loader cannot reopen. Every edit goes through the document history. Curve and gradient editors still offer key edits and presets.
- **Parameters** are declared in the Inspector of the effect and linked on each module; the component of an entity and a `particles` element of a visual effect give their values. See the [editor guide](../editor/particles-editor.md#parameters).
- **HDR colour keys ([ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md)).** Each colour key of a gradient is edited with the HDR picker with an intensity: it shows the colour times the intensity of the key, and an edited value is split back by its largest channel (intensity `max(1, largest channel)`, colour the value divided by it and rounded to the nearest 8-bit level, the alpha of the key kept). This is the one form of a value, as an HDR picker derives the intensity from the value: a key whose colour times its intensity stays at 1 or less comes back with the intensity 1 and the same light, for instance (96, 64, 24) × 2 as (192, 128, 48), and its file then needs no `intensity`. Moving a key or **Add Color** (a copy of the last key) keeps the intensity. The picker bounds a channel to 100; the format has no bound.
- **Flipbook rows (ADR-0384).** The **Flipbook** module has **Flipbook Animation** (Whole Sheet or Single Row), **Flipbook Row Mode** (Fixed or Random, Single Row only) and **Flipbook Row** (Fixed only, bounded to the rows minus one). Single Row is refused, with its reason, while **Flipbook Frames** exceeds the columns; going back to Whole Sheet clears the row mode and the row in the same undoable edit.
- Loading or reloading a `.particle` clears its document undo history. Committing an emitter name rebuilds the Inspector to refresh its headings, so the name field may lose focus.
- **System Overview (ADR-0364, ADR-0656).** Next to Preview, each emitter is a stack of its modules in the sections Emission, Birth, Update and Drawing, with a check box, a summary and **+ Add Module** per section. Select an emitter or a module in the graph, Hierarchy, Inspector or Particle Timeline to see the corresponding selection in the other views. A burst selected in the timeline highlights its bursts module. Middle-drag to pan, scroll to zoom, or use **Frame** (or **F** with graph focus). The layout is automatic. Navigation does not edit the asset; values use the same Inspector and undo history as before.
- **Particle Timeline.** The seconds ruler includes each emitter's start delay. The bar shows the first emission cycle; `Cycle (repeats)` is not a finite end for a looping emitter. Drag the right edge to change the cycle duration, or drag a burst diamond to change its time within that cycle. Each bursts module has its own track. Right-click a burst row to add a burst, or select a diamond to edit its counts in the Inspector or delete it. Invalid edits report a reason without changing other bursts. Right-click the emitter row to open the Size curve of its first Size over Life module: lifetime curves and gradients stay in the Inspector on the normalized 0–1 axis.
- **Transport.** The [playback bar](../editor/timeline-playback.md) of the particle timeline and its seconds ruler drive the same seeded preview at 60 steps per second. Clicking or dragging the ruler seeks to the nearest step. Backward seek replays from the seed; long seeks advance in batches, report the actual step and can be replaced or cancelled at that step. The speed of the bar (x0.25 to x2) changes only the playback rate. Preview follows authored looping until Loop of the bar explicitly overrides it for the preview. Neither transport nor selection changes the asset or creates undo entries.
- **Preview** (`ParticlePreviewViewport`, ADR-0307, ADR-0364): opening the tab plays from the asset seed for at most two seconds at 60 Hz, then frames and pauses on the first visible particles. If no visible particles turn up, it frames the emitter bounds or the origin; the viewport and Problems distinguish this from a failed texture load. Frame effect is above the viewport; playback is in the timeline. The Inspector shows particle metrics. A repaired texture is checked again on Reload or on the next edit, without closing the editor; failed loads are not retried on every frame.
- **Scene**: dropping a `.particle` item on an entity in `EntitiesPanel` creates or updates its `ParticleSystemComponent` (undoable, through `EditorParticleSystemComponentService`). `EditorParticleWireOverlayRenderer` draws the emission shape gizmos (cross, circle, box, sphere, cone) and the runtime bounds.
- **Hot reload**: saving a `.particle` asset triggers `CasaEngineGame.ReloadParticleAsset`, which rebuilds the runtime of every `ParticleSystemComponent` using the asset and invalidates the views (`ParticleHotReloadMetrics`).
- **Remote control**: the `casa-editor` remote exposes `particle.create`, `particle.get`, `particle.set_property`, `particle.add_parameter`, `particle.remove_parameter`, `particle.set_entity_parameter`, `particle.add_module`, `particle.remove_module`, `particle.move_module`, `particle.save` and `particle.drop` (`EditorRemoteParticleCommands`).

## Demo and tests

`ParticleSystemDemo` (title "Particle system demo", `CasaEngine.Demos/Demos/ParticleSystemDemo.cs`) shows an additive looping fire, recurring spark bursts, alpha smoke puffs and a dust trail behind an emitter that runs along the scene (the arc, orientation, per-axis start velocity, damping and uniform size of ADR-0356). The same dust trail is the sample file `Projects/SampleProject/Particles/DustTrail_Minimal.particle`. `ParticleModulesDemo`, state 10, plays `CasaEngine.Demos/Content/Particles/parameter_fountain.particle` on two entities with different parameter values. Tests are in `CasaEngine.Tests/Particles/` (curves, gradients, ranges, emission, playback, simulation, flipbook, shape sampler, bounds, buffers, stability, packet extractor and sorter, serializer, asset, component, for the ADR-0351 additions `ParticleStepPlaybackTests` and `ParticleEffectAdditionsTests`, for the ADR-0384 rows `ParticleFlipbookRowFormatTests`, `ParticleFlipbookRowTests` and `ParticleProjectFilesFormatTests` (every `.particle` of `Projects/` written back as the serializer of the base commit wrote it), and for the ADR-0356 additions `ParticlePlaybackIdentityTests` (the playback read identity of an emitter that does not use them), `ParticleShapeSamplerTests`, `ParticleStartVelocityTests`, `ParticleSimulationTests` and `ParticleSampleDustTrailTests`).

## Limits

- `ParticleRenderMode.Sprite` uses the billboard path. No skeletal meshes and no ribbon between particles.
- Collision is point-to-ground only. Sub-emission is one level within the same effect, with no public callbacks. No vector fields, soft particles, lighting, GPU simulation or instancing.
- Modules are fixed properties; curves and gradients are linear and normalized to 0..1. An HDR colour is an 8-bit colour and an intensity per key, not a float colour; the tint of a `ParticleSystemComponent` has no intensity.
- No prewarm. A value of a parameter is a number, a vector or a colour: no texture, model, boolean or formula; a visual effect ([visual-effects.md](visual-effects.md)) passes a seed and a camera offset per play. The `Seed` of a `.particle` is used when a `ParticleSystemComponent` plays the asset alone.
- Batching is per texture, blend and depth state, not per custom material.
- The preview uses an isolated world and does not guarantee identical results in every game world.
