# Particles

> **Status:** Partial
> **Verified against:** `bbb01da66`; format version 7 and the HDR colour keys against `ee5e82177`; the presets and the start gradients against `6f76fd28f`; the loading of an invalid effect against `76fc251fb` + this change; the warning of a missing particle texture against `59674e243` + this change; the loading of an unreadable effect against `2c0093922` + this change; the loop of a particle component against `3ecfed651` + this change (tests); the disabled emitter against `c2f9c54ca` + this change (tests); Always Visible against `31d5ba755` + this change (tests); the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests); the module stack and the demo state 9 against `94a190943` + this change; the effect parameters (ADR-0657) against `b261046c0` + this change (tests, demo, editor)
> **Verification:** code, manual check missing
> **Summary:** How to make a game play CPU billboard particle effects: the `.particle` asset (emitters, modules, curves, gradients, bursts, flipbook), the simulation space, `ParticleSystemComponent`, and the `.particle` file format with its versions. Several authored fields are stored but have no effect at runtime; they are listed under Limitations.
> **Code:** `CasaEngine/Framework/Particles/` (`Authoring/`, `Runtime/`, `Rendering/`, `Serialization/`), `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs`, `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs`, `CasaEngine/Framework/Assets/Loaders/ParticleEffectAssetLoader.cs`

**Limitation first.** The `Fire`, `Smoke` and `MagicBlue` gradients, used as `StartColor`, make every particle transparent for its whole life. Put them in `ColorOverLifetime` and leave `StartColor` white, as the editor presets do (see [Limitations](#limitations)).

## Objective

Play short visual effects (fire, sparks, smoke, magic) made of camera-facing textured quads. An effect is authored once as a `.particle` asset and played by any number of entities through a `ParticleSystemComponent`.

This guide is for people who make a game. The internals (runtime pools, packet extraction, sorting, serialization code) are in [../architecture/particles.md](../architecture/particles.md). The editor tool is in [../editor/particles-editor.md](../editor/particles-editor.md). The older feature reference, with the full member tables, is [particle-system-features.md](particle-system-features.md).

## Concepts

- **Effect asset** (`ParticleEffectAsset`, `CasaEngine/Framework/Particles/Authoring/ParticleEffectAsset.cs`): a named list of emitters. It holds no live particle.
- **Emitter** (`ParticleEmitterDefinition`): one source of particles with a duration, a looping flag, a start delay, a pool size (`MaxParticles`), a simulation space and a stack of modules.
- **Modules**:
  - The module stack (`Modules`, [features](particle-system-features.md#the-module-stack)):
    - `RateModule` and `BurstsModule`: when particles are emitted. An emitter without a rate emits only its bursts.
    - `ShapeModule`: where particles are born and in which direction (`Point`, `Circle`, `Box`, `Sphere`, `Cone`).
    - `ParticleModule`: starting lifetime, speed, rotation, angular velocity, size (each a min/max range) and start colour.
    - Added velocity, mirroring, mesh rotation, gravity, drag, forces, ground collision, damping and the curves and gradient over life.
    - `DrawModule`: texture, blend mode, sort mode, depth state, render queue and layer. `FlipbookModule`: sprite sheets. `RibbonModule`: a ribbon behind each particle.
- **Curve** (`FloatCurve`) and **gradient** (`ColorGradient`): values over a particle's normalized life (0 at birth, 1 at death), applied from the birth on ([ADR-0460](../decisions/0460-a-particle-is-born-with-its-curves.md)). Linear between keys; the first and last key are held outside them. A curve with no key evaluates to 0.
- **Simulation space** (`ParticleSimulationSpace`): `Local` or `World`. See [Simulation space](#simulation-space).
- **Burst** (`ParticleBurst`): a one-shot emission of `CountMin` to `CountMax` particles at a given time of the emitter cycle.
- **Component** (`ParticleSystemComponent`): puts an effect on an entity and drives playback.

## Features

- Several emitters per effect, each with its own pool, timing and render state.
- Each emitter is a stack of modules: some can be used several times, most can be switched off, and the forces act in the order of the stack ([the module stack](particle-system-features.md#the-module-stack)).
- Continuous emission by rate and one-shot bursts, with a fractional accumulator so a low frame rate loses no particle.
- Five emission shapes, optionally from the shell (surface) only.
- Random start values from ranges; gravity, drag, and curves for size, alpha and velocity over life; a colour gradient over life, whose colour keys may have an intensity above 1 (HDR colour, [ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md), see [particle-system-features.md](particle-system-features.md#hdr-colour)).
- Flipbook (sprite sheet) animation: a grid of `Columns` by `Rows`, `FrameCount` frames, optional random start frame, either a fixed `FramesPerSecond` or a `FrameOverLifetime` curve.
- Four blend modes (`Alpha`, `Additive`, `Multiply`, `Subtractive`), depth test and depth write per emitter, and ordering by render queue, layer and (optionally) distance to the camera.
- Playback control (`Play`, `Pause`, `Stop`, `Restart`), manual `Emit(count)`, a simulation speed and an emission scale, and a colour tint on the component.
- Shared assets: several components can use one asset; each builds its own runtime.
- Parameters: an effect declares named numbers, vectors and colours that its modules read; an entity, the game, a visual effect or a cutscene gives them values without copying the file (see [Parameters](#parameters)).
- Hot reload: saving a `.particle` asset in the editor rebuilds the runtime of every `ParticleSystemComponent` that uses it (`CasaEngineGame.ReloadParticleAsset`).

All time values are in seconds of elapsed time, never in frames, except for the step playback below.

The code also has features that this guide does not cover: mesh particles and [their rotation](particle-system-features.md#mesh-rotation), [stretched billboards](particle-system-features.md#stretched-billboards), [ribbons](particle-system-features.md#ribbons), forces ([attraction, vortex, orbit, radial, directional](particle-system-features.md#forces)), ground collision and sub-emitters, a seed per asset, extra shape, start velocity, damping, flip, pivot, camera offset and flipbook row settings, and playback driven by an owner or by whole steps. They are described in [particle-system-features.md](particle-system-features.md), and the effects that compose particle assets in [visual-effects.md](visual-effects.md).

## Prerequisites

- The game uses `CasaEngineGame`, which creates the `ParticleRendererComponent` (`CasaEngineGame.cs`) and registers it in the render pipeline. A component that cannot find it extracts nothing.
- The effect asset is catalogued in the project (extension `.particle`, `Constants.FileNameExtensions.Particle`) and loaded by `ParticleEffectAssetLoader`, registered in `AssetLoaderRegistry`. A component built from code can take an asset directly (`SetParticleEffectAsset`).
- A texture is optional. Without `texture_asset_id` the quads use a built-in 2x2 magenta and white fallback texture, so a textured look needs a texture asset in the catalog.

## Configuration

### The effect asset

Defaults and validation of every module are listed in [particle-system-features.md](particle-system-features.md). The values a game author sets most often:

| Setting | Meaning | Default |
|---|---|---|
| `Duration` | Length of one emitter cycle, seconds | 5 |
| `Looping` | Cycle again at the end of the duration | true |
| `StartDelay` | Seconds before the emitter starts | 0 |
| `MaxParticles` | Fixed pool size; spawning stops silently when it is full | 1000 |
| `RateModule.Rate` | Particles per second; without the module, none | 10 |
| `BurstsModule.Bursts` | `Time` (seconds in the cycle), `CountMin`, `CountMax` | none |
| `ShapeModule.ShapeType` | `Point`, `Circle`, `Box`, `Sphere`, `Cone`; without the module, a point | `Point` |
| `SimulationSpace` | `Local` or `World` | `Local` |
| `DrawModule.BlendMode` | `Alpha`, `Additive`, `Multiply`, `Subtractive` (takes its colour away from what is behind) | `Alpha` |
| `DrawModule.SortMode` | `None` or `Distance` (far to near) | `None` |
| `DrawModule.RenderQueue` | Orders the emitters of one effect against each other (lower first); no effect on the order of two effects | 3000 |

### Simulation space

- `World`: the position and direction of a new particle are transformed by the entity's world matrix at birth, then the particle moves in world coordinates. It does not follow the entity afterwards.
- `Local` (default): the particle is simulated relative to the emitter, and its position is transformed by the entity's current world matrix each time it is drawn, so living particles follow the entity. Gravity and damping apply in the axes of the emitter; a [directional force](particle-system-features.md#directional-force) can push in those of the world.

The editor presets and the demo use `World`.

### Bursts

`ParticleBurst.Time` is in seconds inside the emitter cycle, and must be between 0 and `Duration` to fire. A burst fires once per cycle when the playback crosses its time. A burst at time 0 fires on the first active update. The count is drawn between `CountMin` and `CountMax` and multiplied by the component's `EmissionScale`.

### The component

`ParticleSystemComponent` (`[DisplayName("Particle System")]`, a `SceneComponent`). Serialized keys of the entity file:

| Property | Key | Default |
|---|---|---|
| `ParticleEffectAssetId` | `particle_effect_asset_id` | empty GUID |
| `PlayOnStart` | `play_on_start` | true |
| `Looping` | `looping` | true |
| `SimulateInEditor` | `simulate_in_editor` | true |
| `SimulationSpeed` | `simulation_speed` | 1 (finite, not negative) |
| `EmissionScale` | `emission_scale` | 1 (finite, not negative) |
| `ColorTint` | `color_tint` | white |
| `DrawOrder` | `draw_order` | 0 (an integer; written only when it is not 0) |
| `ParameterOverrides` | `parameters` | empty; written only when it holds a value (see [Parameters](#parameters)) |

`LoopingOverride` of the component, when set, replaces `Looping` of every emitter when the runtime is built (ADR-0584). The asset also has a `Seed` (default 1), used to build the runtime.

## Parameters

An effect declares named parameters, and a setting of a module reads one of them ([ADR-0657](../decisions/0657-a-particle-effect-declares-typed-parameters.md)). Two entities can then play the same file with different values.

- A parameter has a name (ASCII letters, digits, `-` and `_`), a type (`number`, `vector` or `color`) and a default. A number may have a `min` and a `max`; every value it receives is brought back between them.
- A link either **multiplies** the setting (a range, a curve or a gradient included) or, for a plain setting of the same type, **replaces** it. Which settings can be linked is listed in [particle-system-features.md](particle-system-features.md#parameters).
- The values live in the component, never in the asset. The last write wins, among: the default of the effect, the value of the entity (`ParameterOverrides`, saved with the entity), the game code, the `particles` element of a [visual effect](visual-effects.md#particle-parameters) and the cutscene action [`SetParticleParameter`](cutscene_commandes_sequentielles_async_coroutine.md#setparticleparameter-adr-0657).
- A value is read once per emitter at the start of each step. A setting of the birth changes the particles born afterwards; a setting of the update changes all the living ones.

From C#, on a `ParticleSystemComponent` whose effect is loaded:

```csharp
bool known = component.SetParameter("density", 2f);          // float, Vector3 or Color
component.SetParameter("tint", new Color(90, 170, 255));
component.ResetParameter("density");                          // back to the entity value, or the default
component.TryGetParameter("density", out float density);
```

`SetParameter` returns false, without a log, when no effect is loaded or it has no parameter of that name and type. It allocates nothing; a value that is not finite throws. The value survives `Restart`, and a reload of the same asset as long as the name and type still exist. `ParameterOverrides` is what the entity keeps: a value given there before the effect is loaded applies when it loads, and one that does not fit the effect is kept, not used, and warned about.

A parameter is found by its name: renaming one in the effect does not follow into entities, visual effects, cutscenes or code. An entity and a visual effect report it when they load or start; **a cutscene reports it only when the action is played**.

`ParticleModulesDemo`, state 10, plays one file on two entities: one keeps its own density and tint, and the game changes the density of the other.

### The `.particle` file

A JSON file: `id`, `name`, `type` (`ParticleEffectAsset`), `version`, `schema_version`, `seed` (only when it is not 1), `emitters`. Each emitter has `name`, `enabled`, `duration`, `looping`, `start_delay`, `max_particles`, `simulation_space` and `modules`, the list of its [modules](particle-system-features.md#the-module-stack). Keys are snake_case and enums are written by name. The complete key table, and the fixed objects of the versions up to 10, are in [particle-system-features.md](particle-system-features.md#serialization); `Projects/SampleProject/Particles/SparkBurst_Additive.particle` is an example of an older file.

Every missing key falls back to the default of the matching property, silently.

#### Versions

`ParticleEffectAsset.CurrentVersion` is 12. Saving writes 12 for an effect that declares a parameter or a link, and 11 (the module stack) for any other, so that an effect without parameters is written as before. Only `version` is read; `schema_version` is written with the same value and never read. Loading:

- a file with `version` from 1 to 12 loads. The `parameters` array and the `bindings` of a module need version 12. A version up to 10 is converted into a stack, in memory. A version 1 file is read as 2, and gets no flipbook, which is the same as one cell. A key that needs a higher version than the file declares is refused;
- an entry of `emitters` that is not an object is refused with its rank (`emitters[1]: expected an object.`), so that saving cannot remove it;
- in a version up to 10, an entry of `bursts` or of a curve or gradient key list that is not an object is ignored with a warning that names it, and the next save drops it; version 11 [refuses](particle-system-features.md#serialization) what it would drop;
- a file with no `version` key is read as version 2 (`ParticleEffectAsset.LegacyWriteVersion`);
- a file with a `version` above 12 is refused with `InvalidOperationException` "Particle effect asset version N is newer than supported version 12.", and a version of 0 or below with "Particle effect asset version N is not valid: versions start at 1.". That message only reaches the log, wrapped with the file name by the loader; the entity then fails to enter the world with a different exception (D15, see [Limitations](#limitations));
- nothing is logged when a version 1 file is read. `Projects/SampleProject/Particles/SmokePuff_Minimal.particle` and `SparkBurst_Additive.particle` are version 1 files that load this way.

In memory every loaded asset reports version 12, whatever a save then writes. See D12 in [the review](../audits/retrodoc-review-particles.md) (written before the version-less case changed).

## Required components

- An entity with a `ParticleSystemComponent`. It is a `SceneComponent`: its position, rotation and scale place the emitters (the world matrix includes scale). It can be the root or a child component.
- The game-level `ParticleRendererComponent`, one per game, which draws the packets of all particle systems. No component to add by hand.

## Visible lifecycle

1. The entity enters the world: `InitializeWithWorld` finds the renderer and, if `ParticleEffectAssetId` is set, acquires the asset and builds the runtime. It does not play.
2. `OnEnable` restarts the effect from the beginning when `PlayOnStart` is true (ADR-0257, see [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md)). Without `PlayOnStart` the effect stays stopped until your code calls `Play` or `Restart`.
3. Each world update, an active component advances its runtime (at most once per world update), unless it is owner-driven (`OwnerDriven`). In an editor preview world nothing advances when `SimulateInEditor` is false.
4. Each draw, the component extracts one packet per living particle and submits them; the renderer sorts each effect as one object and draws all of them once per view.
5. Disabling the entity stops the effect and clears its particles. Detaching the component releases the asset.

A non-looping emitter goes to `Stopped` once its duration is over; living particles keep fading out. `Stop` resets the playback and re-seeds the random generator, so a restart replays the same sequence.

## C# usage

Namespaces: `CasaEngine.Framework.Particles`, `CasaEngine.Framework.Particles.Authoring`, `CasaEngine.Framework.Scene.Entities.Components`.

From `CasaEngine.Demos/Demos/ParticleSystemDemo.cs` (`CreateSparkBurst`, a one-shot burst, trimmed to the main settings):

```csharp
var asset = new ParticleEffectAsset { Name = "Demo_SparkBurst" };
var emitter = new ParticleEmitterDefinition
{
    Name = "Spark Burst",
    Duration = 0.8f,
    Looping = false,
    MaxParticles = 96,
};

// The demo keeps a rate of 10 per second beside the burst; without this module the emitter only bursts.
emitter.Modules.Add(new RateModule());
emitter.Modules.Add(new BurstsModule { Bursts = { new ParticleBurst { Time = 0.0f, CountMin = 28, CountMax = 40 } } });
emitter.Modules.Add(new ShapeModule { ShapeType = ParticleShapeType.Cone, AngleDegrees = 38.0f });
emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.25f, 0.65f);
emitter.FindModule<ParticleModule>().Speed = new FloatRange(2.0f, 4.5f);
emitter.SimulationSpace = ParticleSimulationSpace.World;
emitter.Modules.Add(new SizeOverLifeModule { Curve = FloatCurve.FadeOut() });
DrawModule draw = emitter.FindModule<DrawModule>();
draw.BlendMode = ParticleBlendMode.Additive;
draw.SortMode = ParticleSortMode.Distance;
asset.Emitters.Add(emitter);
```

And how the demo puts it on an entity (`AddParticleEntity`):

```csharp
var entity = new Entity { Name = name };
component = new ParticleSystemComponent
{
    PlayOnStart = playOnStart,
    SimulateInEditor = true,
};
entity.RootComponent = component;
component.LocalPosition = position;
component.SetParticleEffectAsset(asset);
world.AddEntity(entity);
```

Each emitter loops as its effect says. `ParticleSystemComponent.LoopingOverride` is `null` by default; set it to `true` or `false` before `SetParticleEffectAsset` to impose that choice on every emitter when the runtime is built. The component writes it to the file as `looping_override`, only when set. A file with the former key `looping` set to `false` still gives a one-shot component; `true`, which was the default, is read as no choice (ADR-0584). To fire a one-shot effect again, call `Restart(clearParticles: true)`; to spawn particles by hand, `Emit(count)`.

## Verified examples

- `ParticleSystemDemo` (`CasaEngine.Demos/Demos/ParticleSystemDemo.cs`, title "Particle system demo"): a looping additive fire, a spark burst and a smoke puff restarted every 1.35 s, and a dust trail behind a moving entity. Before the merge of `main`, when it had no dust trail and no particle texture, it was launched from a temporary copy of the built `CasaEngine.Demos` output, with `CASAENGINE_START_DEMO="Particle system demo"` and a capture path (see [../images/README.md](../images/README.md)). The snippets above come from this file as it is now. The demo was built and launched again after the particle gradients were corrected, for the capture below.

  ![Particle system demo: sparks and dust trail at the left, the fire at the centre, a smoke puff at the right edge](../images/engine/particles-demo.png)

  The capture was taken 1.5 s after the start: the sparks and the dust trail at the left, the additive fire at the centre of a dark ground under a blue background, and the white smoke puff at the right edge.
- `ParticleModulesDemo` (title "Particle modules"), state 9: one spiral with its orbit and radial forces in both orders, with a second orbit module, and with the radial module switched off; the same emitters are in `Projects/SampleProject/Particles/Spiral_ModuleStack.particle` ([what to check](demos-check-notes.md#particle-modules-demo)).
- Tests: before the merge of `main`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Particles"` gave 105 passed, 0 failed. The tests of `CasaEngine.Tests/Particles/` have changed since and were not run again.

## Editor integration

`.particle` assets open in the Particle Inspector with a live preview, and a `.particle` item can be dropped on an entity to create or update its `ParticleSystemComponent`. The editor shows the module stack and one row per setting. See [../editor/particles-editor.md](../editor/particles-editor.md).

## Constraints

- `DrawModule.RenderMode`: `Billboard` and `Sprite` draw camera-facing quads; `Mesh` draws a static model per particle (see [particle-system-features.md](particle-system-features.md#drawing)).
- The pool of an emitter has a fixed size (`MaxParticles`, greater than zero); when it is full, new particles are dropped without a message.
- Curve and gradient times are normalized to 0..1.
- Bursts and rates scale with `EmissionScale`; the whole simulation scales with `SimulationSpeed` (0 freezes it).
- Rotation and angular velocity are authored in degrees in the file, stored in radians at spawn. A start `Lifetime` is floored at 0.0001 s.
- An effect is one object among the translucent sprites and meshes of the view: see [Order among the translucent objects](#order-among-the-translucent-objects).

## Order among the translucent objects

[ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md). A `ParticleSystemComponent`, with all its emitters and ribbons, is drawn as one object, sorted with the translucent sprites, the transparent meshes and the other effects of the view.

- **The order**: the smaller `DrawOrder` first, then the farthest in the view. The distance is that of the middle of the particles drawn in the view, not that of the entity. At equal values a mesh comes first, then a sprite, then an effect.
- **Inside an effect** nothing else changes the order: `RenderQueue`, then `Layer`, then the distance for `SortMode.Distance`. These settings do not order two effects against each other: two effects of `SortMode.None`, the default, are drawn from the farthest to the nearest too, not in the order they were created in.
- **`DrawOrder`** forces the place of the whole effect. An aura of 1 always stays over the translucent model it surrounds, and one of -1 behind it. Set it in the **Properties** of the component in the Inspector; for a visual effect, set the **Draw order** of the [`.vfx`](visual-effects.md#asset). Around an opaque model it is not needed: the depth hides the particles behind the model.
- **From code**, one call to `ParticleRendererComponent.Submit` is one object of `DrawOrder` 0. Submit a list in one call to keep it together.

```json
{ "type": "ParticleSystemComponent", "particle_effect_asset_id": "…", "draw_order": 1 }
```

Limits:

- An effect is wholly in front of another object or wholly behind it. For a rain or a fog around an object, use two effects or `DrawOrder`.
- The middle moves with the births and the deaths, and the death of a single particle can move it far when few are left: the whole effect then jumps in front of a near object, or behind it, from one frame to the next. Two objects at the same distance can swap too. Use `DrawOrder` for an effect that must keep its side.
- Two particle elements of one [`.vfx`](visual-effects.md) cannot be ordered against each other: its `draw_order` is that of the whole effect. Put their emitters in one `.particle`, where `RenderQueue` and `Layer` order them.
- A translucent sprite with a sort key above the default one, which a default `DepthSortable2DComponent` gives, covers every effect, even a nearer one of a large `DrawOrder`.
- In front of a film, see [render-pipeline.md](render-pipeline.md#limitations).

## Limitations

- **A `.particle` with problems still loads.** The loader calls `Validate` and logs one warning with the file and the problems; most missing keys take their default silently (some settings of the newer modules are checked and refused with their path), and an unknown enum name or a non-finite number fails the loading without naming the key. An effect that cannot be read (damaged JSON, unknown enum name) or built (for example `max_particles: 0`) is not shown: one error names the asset and the entity, and the world goes on loading.
- **A texture that fails to load is not retried (D3).** `ParticleRendererComponent` logs one warning with the texture id and the cause, draws the magenta and white fallback and remembers the failure for the life of the component.
- **Version 1 files are read silently (D12).** See [Versions](#versions).
- A disabled emitter (`ParticleEmitterDefinition.Enabled` false) keeps its place in the effect, so sub-emitter references do not move, but gives birth to no particle, even when another emitter calls it (ADR-0584). Particles already alive when it is disabled live on.
- An emitter with `DrawModule.AlwaysVisible` makes every view draw the entity of its effect, even out of the view; the entity stays found by `World.QueryEntities` (ADR-0584).
- Stored but without effect at runtime: `ParticleSortMode.Layer` (no behaviour of its own: queue and layer always apply) (D8).
- The `StartColor` gradient is read at time 0 only: keys after 0 change nothing (D13, an open question of the review).
- **The Fire, Smoke and Magic gradients make a particle transparent when used as `StartColor`.** `ColorGradient.Fire`, `Smoke` and `MagicBlue` start with an alpha key of 0 at time 0; with D13 the particle is born with alpha 0 and keeps it: the curves multiply that 0. (In `ColorOverLifetime` the same gradients only make it transparent at its birth, and it appears as it ages.) With `Additive` blending nothing visible is drawn (an older Fire Loop preset); with `Alpha` blending the particle is drawn but occults nothing behind it (an older Smoke Puff preset). The demo and the editor presets put these gradients in `ColorOverLifetime` with a white `StartColor`, and no `AlphaOverLifetime` fade on top. A `.particle` made from an older preset is not repaired: set `StartColor` to white, move the gradient to `ColorOverLifetime` and reset `AlphaOverLifetime` to a constant 1. See [the review](../audits/retrodoc-review-particles.md) and the [editor guide](../editor/particles-editor.md).
- When emitters with `SortMode.Distance` and `None` share a queue and a layer, the order depends on arrival order (D10).
- Collision is against a horizontal ground plane only and sub-emission is one level. No public event callbacks, lighting, soft particles, GPU simulation, prewarm or stop action. The unbuilt specification is in [particle-system-features-design-notes.md](particle-system-features-design-notes.md).
- **A `.particle` that cannot be read, or an id missing from the catalog, makes the entity fail to enter the world (D15).** The loader logs the real cause with the file name and returns `null`; `AssetContentManager` then throws `InvalidOperationException` "IAssetLoader can't load <path>" (or "Asset not found with id" for an unknown id), and `ParticleSystemComponent.InitializeWithWorld` does not catch it. This covers a malformed JSON, a refused version, an unknown enum name and a non-finite number. `SetParticleEffectAsset` is not affected. See [the review](../audits/retrodoc-review-particles.md).
- Not verified: apart from the particle demo above, nothing in this document was built, tested or run again after the merge of `main`; it was checked by reading the code.

## Performance

- Simulation uses fixed pools, arrays and `for` loops; the review, made before the merge of `main`, found no allocation in `Update` of the runtime (see [the architecture document](../architecture/particles.md)).
- Drawing groups consecutive packets that share blend mode, depth state and texture into one draw call, so fewer distinct textures and blend modes mean fewer calls. `ParticleRendererComponent` exposes per-frame counters (`FrameDrawCallCount`, `FrameTextureBindCount`, `FrameStateChangeCount`, `FrameFlushedParticleCount`, `FrameFlushCpuMilliseconds`) and feeds `RenderStats`.
- The packet sort is an insertion sort over the packets of each effect (D10); keep the particle count of an effect moderate and prefer `SortMode.None` when order does not matter. No timing was measured for this document.

## Common errors

- Nothing is drawn: no emitter in the file, `PlayOnStart` false and no `Play` call, or the entity is disabled.
- A `max_particles` of 0 or less in a `.particle` gives no effect and one error in the log. An effect given by code with `SetParticleEffectAsset` still throws `ArgumentOutOfRangeException` "Emitter max particles must be greater than zero.".
- `InvalidOperationException` "IAssetLoader can't load <path>" when the entity enters the world: the loader returned `null` for the `.particle` file. The cause (malformed JSON, a version above 12 such as "Particle effect asset version N is newer than supported version 12.", an unknown enum name) is only in the log, with the file name. An unknown asset id gives "Asset not found with id" instead (D15).
- Magenta and white quads: the texture id is empty or the texture failed to load (D3).
- A non-looping burst emitter keeps looping: the component has `LoopingOverride` set to `true` ("Loop" in the inspector).
- `ArgumentOutOfRangeException` from `SimulationSpeed` or `EmissionScale`: the value is not finite or is negative.

## Links

- Architecture: [../architecture/particles.md](../architecture/particles.md)
- Editor guide: [../editor/particles-editor.md](../editor/particles-editor.md)
- Tutorial: [../tutorials/particles.md](../tutorials/particles.md)
- Feature reference: [particle-system-features.md](particle-system-features.md); unbuilt specification: [particle-system-features-design-notes.md](particle-system-features-design-notes.md)
- Review: [../audits/retrodoc-review-particles.md](../audits/retrodoc-review-particles.md)
- ADR: [0037](../decisions/0037-counted-handles-replace-load-and-categories.md) (asset handles), [0257](../decisions/0257-components-register-in-onenable-and-ondisable.md) (enable and disable)
