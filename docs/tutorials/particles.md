# Particles

> **Status:** Implemented
> **Verified against:** `bbb01da66`
> **Verification:** code, manual check missing
> **Summary:** Run `ParticleSystemDemo` (a looping fire, spark bursts and smoke puffs) from a temporary copy of its output folder and read how it builds an effect in code; then, in the editor on a temporary copy of `SpriteCutsceneSample`, create a fire effect from a preset, change it, undo, save it and put it on an entity.
> **Code:** `CasaEngine.Demos/Demos/ParticleSystemDemo.cs`, `CasaEngine.Demos/DemosGame.cs` (`CASAENGINE_START_DEMO`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`), `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs`, `CasaEngine/Framework/Particles/Authoring/ParticleEffectAsset.cs`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs`, `Projects/SpriteCutsceneSample`

> **Limitation first.** The **Fire Loop** preset used in part B draws no visible particle: its start gradient has an alpha of 0 (D17, [the review](../audits/retrodoc-review-particles.md)). The same holds for the spark burst of the demo.

The steps were replayed before the merge of `main`. After the merge they were only checked against the code, and the screenshots were not taken again.

## Final objective

You have seen the demo play (the fire and the smoke are drawn; the spark burst is not, see D17 in [Expected result](#expected-result)), with the code that builds the fire. You have also made your own fire effect as a `.particle` asset: created from a preset, changed, undone and redone, saved, and placed on an entity of a world.

## Difficulty

Intermediate. About 20 minutes for part A, the demo, and 30 minutes for part B, the editor. Part B needs a built editor and a first look at the Inspector.

## Prerequisites

- The repository with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- The demos built (`CasaEngine.MonoGame.sln` builds `CasaEngine.Demos`) and the editor built (`CasaEngine.Editor.MonoGame.sln`). The replay used the Debug output, `CasaEngine.Demos/bin/Debug/net9.0-windows` and `CasaEngine.Editor/bin/Debug/net9.0-windows`.
- A POSIX shell for the commands below. `<copy>` is an empty folder outside the repository; `<out>` is a folder for the screenshots.
- For the remote steps of part B, the command line `casa-editor` (`Tools/CasaEngine.Editor.Cli`, built with the solution of the editor). The clicks of the editor guide do the same; see [Editor actions](#editor-actions).
- No other tutorial is needed. The meaning of the fields is in the [engine guide](../engine/particles.md).

## Starting project or scene

- Part A: the demo `Particle system demo` (`CasaEngine.Demos/Demos/ParticleSystemDemo.cs`). It uses no project. The game reads `Content/DemosGame.json` from its current directory, so it is started from a copy of its output folder, with that folder as the current directory.
- Part B: `Projects/SpriteCutsceneSample` (it holds `Particles/Sparks.particle` and the world `SpriteWorld`, which has 16 entities, among them `orb-left`). Work on a copy; the editor writes into the project it opens.

```bash
mkdir -p <copy>
cp -r CasaEngine.Demos/bin/Debug/net9.0-windows <copy>/demos
cp -r Projects/SpriteCutsceneSample <copy>/
```

## Ordered steps

### Part A: the demo

1. Run the demo from the copy, as the current directory. The two variables start the demo by its title and save one capture of the window, after a delay in milliseconds, then the game closes by itself:

   ```bash
   cd <copy>/demos
   CASAENGINE_START_DEMO="Particle system demo" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/particles-demo.png CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=3300 ./CasaEngine.Demos.exe
   ```

   Without the two capture variables the window stays open until you close it; that form, and the choice of the demo in the main screen, were not replayed.
2. Look at the window (see [Expected result](#expected-result)). Four effects play: a looping additive fire at the centre, a spark burst on the left, a smoke puff on the right and a dust trail behind an entity that runs across the front (see [particle-system-features.md](../engine/particle-system-features.md#demo-and-tests)). Of the first three, only the fire and the smoke are visible: the spark burst is not drawn (D17, see [Expected result](#expected-result)). The sparks and the smoke restart every 1.35 seconds (`BurstIntervalSeconds`).
3. To look around, orbit the camera: the demo camera is driven by `ScriptArcBallCamera`, where Alt + left drag orbits around the pivot and the wheel moves toward it. Not replayed: no mouse input was sent.
4. Open `CasaEngine.Demos/Demos/ParticleSystemDemo.cs`. `CreateFireLoop` builds the fire: an emitter of `Duration` 1.2 s, `Looping`, 128 particles at most, a rate of 23 particles per second, a `Point` shape, a lifetime of 0.55 to 0.95 s, a start colour gradient, curves for size, alpha and velocity over the life, a colour gradient over the life, a soft particle texture, `Additive` blending and `SortMode` `Distance`.
5. Find `CreateSparkBurst`: no rate, but one burst at time 0 of 28 to 40 particles, `Looping` false, shape `Cone`. In the same way `CreateSmokePuff` has one burst of 12 to 18 particles and `Alpha` blending.
6. Find `AddParticleEntity`: an entity, a `ParticleSystemComponent` as its root component, `component.LocalPosition` to place it, `SetParticleEffectAsset(asset)` to give it the effect. See [Required C#](#required-c).

### Part B: the editor

7. Start the editor on the copy of the sample, with remote control on:

   ```bash
   CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --remote --project <copy>/SpriteCutsceneSample/SpriteCutsceneSample.json
   ```

   The editor opens on `SpriteWorld`. Find its process id with `casa-editor editors`; every `casa-editor` call below takes `--pid <pid>`.
8. In the Content Browser, right-click the `Particles` folder and choose **Create Particle Preset - Fire Loop**. The asset `FireLoop.particle` is created and opens in a tab. The rest of this tutorial names the asset `TutFire`, the name given by the remote replay: if you created it from the menu, read `FireLoop` wherever `TutFire` is written. Remote replay of this step: `casa-editor call particle.create '{"name":"TutFire","folder":"Particles","preset":"fire"}' --pid <pid>`, which answered the asset id and `Particles/TutFire.particle`, then `casa-editor call asset.open '{"asset":"Particles/TutFire.particle"}' --pid <pid>`, which opened the panel `TutFire`. A second `particle.create` with the same name was refused: `The asset catalog already has an asset named 'TutFire'.`
9. Look at the tab: the **Play**, **Pause**, **Stop**, **Restart** and **Frame effect** buttons, the preview, and in the Inspector the metrics line, **Loop**, **Sim Speed**, and the group `1. Fire Loop`. The preview stops with "No visible particles within the opening preview. Play to continue from the start." (D17).
10. In the group `1. Fire Loop`, set **Rate** to 40. The tab title becomes `TutFire *` and the status line `Modified Particles\TutFire.particle`. Remote replay: `casa-editor call particle.set_property '{"asset":"Particles/TutFire.particle","property":"rate","value":40}' --pid <pid>`; `particle.get` then answered `rate: 40`.
11. Undo with `Edit > Undo` or `Ctrl+Z`: **Rate** goes back to 24. Redo with `Edit > Redo` or `Ctrl+Y`. Remote replay: `casa-editor call history.undo '{"context":"<asset id>"}' --pid <pid>` answered `Set Rate` and `particle.get` showed `rate: 24`; `history.redo` answered `Set Rate`.
12. Change two more values: **Blend** to `Alpha`, and, in the **Size Curve** group, click **Fade Out**. Remote replay: `particle.set_property` with `emitter0.blend` = `Alpha`, and with `sizecurvepreset` = `FadeOut` (the saved size curve then held two keys, (0, 1) and (1, 0)).
13. Save with `File > Save`, `Ctrl+S` or the **Save** button of the Inspector. The ` *` leaves the tab title. Remote replay: `casa-editor call particle.save '{"asset":"Particles/TutFire.particle"}' --pid <pid>` answered `{"saved": true}`, the panel list showed `TutFire` not modified, and the copy of the file held `"rate_over_time": 40.0` and `"blend_mode": "Alpha"`.
14. Put the effect on an entity: first activate the **World Viewport** tab (while the `TutFire` tab is active, the **Hierarchy** panel lists the emitters, not the entities). Then drag `TutFire.particle` from the Content Browser onto the name of `orb-left` in the **Hierarchy** panel. The entity gets a component `Particle System`, as a child of its root component (a `Static Sprite`). Remote replay: `casa-editor call particle.drop '{"entity_id":"<id of orb-left>","asset":"Particles/TutFire.particle"}' --pid <pid>`; `entity.get` then listed the component `Particle System` with `ParticleEffectAssetId` equal to the id of the asset, `PlayOnStart` true, `Looping` true, `SimulateInEditor` true. `history.undo` (world, no context) answered `Add Particle System Component` and removed it. Both the drag and the drop were not replayed by mouse.
15. Close the editor. The replay ended the process by its id. The copy is thrown away: the saved `TutFire.particle` is in the copy only.

What the replay did not see: the effect running in the world viewport. The world of the sample has a 2D camera and the fire preset is a few tenths of a unit wide, so the drop was checked by the component list only, not on screen. Steps 8 (the folder menu), 10 to 14 by hand (typing, clicking, dragging) and the Edit menu were not replayed by a person or by mouse input.

## Editor actions

The operations used, by their real labels, are described in [particles-editor.md](../editor/particles-editor.md): the folder menu **Create Particle Preset - Fire Loop**, the **Particle Inspector** with its **Save** and **Reload** buttons, the rows **Rate**, **Blend** and the **Size Curve** group with its **Fade Out** preset, `Edit > Undo`, `Edit > Redo`, `File > Save`, and the drag onto an entity in the **Hierarchy** panel (history entry **Add Particle System Component**).

Remote commands used in place of clicks: `particle.create`, `asset.open`, `particle.get`, `particle.set_property`, `history.undo`, `history.redo`, `particle.save`, `particle.drop`, `entity.get`, `capture.window`. See [editor-remote-control.md](../editor/editor-remote-control.md).

## Required C#

The demo builds its effects in code. The method that gives an effect to an entity, from `CasaEngine.Demos/Demos/ParticleSystemDemo.cs` (`AddParticleEntity`; the file compiles in `CasaEngine.Demos`, this excerpt is the whole method, comment lines omitted):

```csharp
private static void AddParticleEntity(
    CasaEngine.Framework.Scene.World.World world,
    string name,
    Vector3 position,
    ParticleEffectAsset asset,
    bool playOnStart,
    out ParticleSystemComponent component)
{
    var entity = new Entity { Name = name };
    component = new ParticleSystemComponent
    {
        PlayOnStart = playOnStart,
        Looping = asset.Emitters[0].Looping,
        SimulateInEditor = true,
    };
    entity.RootComponent = component;
    component.LocalPosition = position;
    component.SetParticleEffectAsset(asset);
    world.AddEntity(entity);
}
```

The demo's own comment explains the order: `Looping` is copied from the first emitter because the component writes its own `Looping` into every emitter when the effect is set (D7 in [the review](../audits/retrodoc-review-particles.md)), so the properties are assigned before `SetParticleEffectAsset`.

A burst emitter, from `CreateSparkBurst` in the same file (excerpt, the other lines of the method are not shown; not compiled alone):

```csharp
var emitter = new ParticleEmitterDefinition
{
    Name = "Spark Burst",
    Duration = 0.8f,
    Looping = false,
    MaxParticles = 96,
};

emitter.Emission.Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 28, CountMax = 40 });
emitter.Shape.ShapeType = ParticleShapeType.Cone;
emitter.Simulation.SimulationSpace = ParticleSimulationSpace.World;
emitter.Renderer.BlendMode = ParticleBlendMode.Additive;
```

The `SimulationSpace` line makes the sparks stay where they are born; without it the emitter is `Local` and its particles follow the entity.

## Expected result

Part A, the capture of the replay, made before the merge of `main`, when the demo had no dust trail and no particle texture (1024x768, 3.3 s after the start): the fire is the yellow and orange flame at the centre, and the smoke puff is the white and pale blue cloud at the right edge. The spark burst, which should appear at the left, is not visible: in the captures at delays from 1.2 s to 4 s, no spark was seen. The code explains it (D17, [the review](../audits/retrodoc-review-particles.md)): the sparks use `ColorGradient.Fire()` as start gradient (`ParticleSystemDemo.CreateSparkBurst`), whose alpha is 0 at time 0, the only time read (D13); each spark is born with alpha 0 and keeps it, and the blend mode is `Additive`, with which nothing visible is drawn. The fire is visible because its own start gradient has an alpha of 0.9 at time 0. The smoke uses `ColorGradient.Smoke()`, also alpha 0 at time 0, with `Alpha` blending: it is drawn, but as a white cloud that occults nothing behind it. The blend formulas of MonoGame were not checked in the repository; the text gives what was observed. The demo was not looked at in any other way. The background is blue above a horizontal line and dark grey below it.

![The Particle system demo 3.3 seconds after the start: the fire flame at the centre and the smoke puff at the right edge; no spark visible](../images/tutorials/particles-demo.png)

Part B, the capture after step 8 (the preset just opened, before any edit), made before the merge of `main`. It no longer matches the editor: the preview now opens stopped, and the tab has the System Overview and new rows. It shows: tab `TutFire` beside `World Viewport` and `Sparks *`, the playback buttons, a view with the grid, large yellow circle arcs and thin lines, and white arrows around a sun icon (what these lines belong to was not established: they are not attributed to the emitter), and no particle quad. The **Fire Loop** preset draws no visible particle: its start gradient is `ColorGradient.Fire()` (alpha 0 at time 0) with `Additive` blending (`GameEditor.cs` preset builder), the same cause as the missing sparks (D17, [the review](../audits/retrodoc-review-particles.md)); in that capture the metrics show 17 particles alive. Step 12, which sets **Blend** to `Alpha`, followed by **Play**, is expected to make the particles drawn without occulting what is behind them, by analogy with the smoke of the demo (same `Alpha` blending on a gradient that starts at alpha 0); the preview was not looked at after step 12. The Inspector shows `Source: Particles\TutFire.particle`, the metrics `Alive: 17  Dead: 111  Emit/Kill: 0/1`, `Max: 23`, the **Loop** and **Sim Speed** controls, the **Asset** category with the name `TutFire` and the group `1. Fire Loop`. The tab `Sparks *` is modified because the replay had edited that other asset first.

![The TutFire effect just created from the Fire Loop preset: playback buttons, preview view with lines and a sun icon, Particle Inspector with metrics and the group 1. Fire Loop](../images/tutorials/particles-fire-preset-document.png)

At the end of part B: the file `Particles/TutFire.particle` of the copy holds the rate 40, the blend mode `Alpha` and a two-key size curve; the entity `orb-left` can carry a `Particle System` component.

## Verification method

- Part A: compare the window with the picture above; the fire flickers, so its exact shape differs from one capture to the next.
- Step 10: the tab title ends with ` *` and `particle.get` (or the Inspector) reads 40.
- Step 11: after the undo, **Rate** reads 24 again.
- Step 13: read the saved file: `jq '.emitters[0] | {rate: .emission.rate_over_time, blend: .renderer.blend_mode}' <copy>/SpriteCutsceneSample/Particles/TutFire.particle` gives `{"rate":40.0,"blend":"Alpha"}`.
- Step 14: `casa-editor call entity.get '{"entity_id":"<id>"}' --pid <pid>` lists the component `Particle System`; `casa-editor call world.entities --pid <pid>` shows it with the placement `child`.

## Screenshots

- `particles-demo.png`: the demo window after 3.3 s. Replaying the command of step 1 takes it again (the capture is made by the demo itself; the flame and the smoke differ slightly from one run to the next).
- `particles-fire-preset-document.png`: the editor window after step 8. Replaying the row of [docs/images/README.md](../images/README.md) takes it again, with the remote commands `particle.create`, `asset.open` and `capture.window`.

Not taken, to do by hand: new captures of the demo and of the editor after the merge of `main`; the effect running in the world viewport on an entity; the **Size Curve** and **Color Lifetime** editors in the Inspector; a spark burst visible in the demo (not drawn, D17; see Expected result).

## Links

- Engine guide: [particles.md](../engine/particles.md)
- Editor guide: [particles-editor.md](../editor/particles-editor.md); remote control: [editor-remote-control.md](../editor/editor-remote-control.md)
- Architecture: [particles.md](../architecture/particles.md)
- Demo: `CasaEngine.Demos/Demos/ParticleSystemDemo.cs`; sample: `Projects/SpriteCutsceneSample`
- Defects of [the review](../audits/retrodoc-review-particles.md) that touch a step: D7 (the component's `Looping` overwrites each emitter's; the C# excerpt), D17 (the Fire, Smoke and Magic gradients make particles transparent; Expected result, part B).
