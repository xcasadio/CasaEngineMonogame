# First scene in code

> **Status:** Implemented
> **Verified against:** `766750000`
> **Verification:** code, demo, manual check missing
> **Summary:** Run the `Hello world` demo, then read `HelloWorldDemo.cs` step by step: a world, an entity with a mesh component and a material, a light entity, a camera entity, and a component that turns every frame.
> **Code:** `CasaEngine.Demos/Demos/HelloWorldDemo.cs`, `CasaEngine.Demos/DemosGame.cs` (`ChangeDemo`), `CasaEngine/Framework/Scene/World/World.cs` (`AddEntity`), `CasaEngine/Framework/Scene/Entities/Entity.cs` (`RootComponent`, `AddComponent`, `SetGameplayProxy`), `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`

This tutorial builds nothing new: it explains the smallest scene of the repository, written in C#. The demo file is the reference; every excerpt below is copied from it.

## Final objective

You know how a 3D scene is put together in code: a `World` holds entities, an `Entity` is a name and a tree of components, a component draws or lights or views, and the camera and the light are entities too. You have seen the demo run: an orange cube that turns, lit by one directional light.

## Difficulty

Beginner, about 15 minutes to run the demo and read the code once. The optional change in step 9 adds a rebuild.

## Prerequisites

- The repository, with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- `CasaEngine.Demos` built: `dotnet build CasaEngine.MonoGame.sln` builds it with the engine. After a Debug build the executable is `CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe`.
- Basic C#. No other tutorial is needed.

## Starting project or scene

`CasaEngine.Demos/Demos/HelloWorldDemo.cs`, the first demo of the `Getting started` theme of the demos app ([demos-main-menu.md](../engine/demos-main-menu.md)). It uses no project of `Projects/` and no asset file: the cube is a primitive built in code. The demos app gives each demo a new, empty `World` (`Demo.CreateWorld`, called by `DemosGame.ChangeDemo`), then calls the demo's hooks in this order: `Initialize`, `ConfigureSceneLighting`, `CreateCamera`, and, once the world is loaded, `InitializeCamera`; `Update` runs every frame.

## Ordered steps

1. Run the demo directly on its title, from the repository root, in a POSIX shell.

   ```bash
   cd CasaEngine.Demos/bin/Debug/net9.0-windows
   CASAENGINE_START_DEMO="Hello world" ./CasaEngine.Demos.exe
   ```

   A window titled `Hello world` opens on an orange cube over a blue background. A demo does not close by itself: close the window. (`CASAENGINE_START_DEMO` accepts a title, a part of a title, or an index: `DemosGame.ResolveStartupDemoIndex`.)
2. Look at the cube for a few seconds. It turns around the vertical axis. Its faces are shaded: one face is lit, the side face is darker. See [Expected result](#expected-result).
3. Open `CasaEngine.Demos/Demos/HelloWorldDemo.cs`. The class derives from `Demo`; `Title` is `Hello world`, the title you passed in step 1.
4. Read `Initialize`. The first line takes the world of the demo: `game.GameManager.CurrentWorld`. It is empty, and not loaded yet. Entities added to it with `AddEntity` are queued and enter the world when it loads.
5. Read the mesh and its material, in `Initialize`: a `StaticModel` built from a `BoxPrimitive`, its only mesh uploaded to the graphics card, and a `LitDiffuseMaterial` with an orange `DiffuseColor` and an `AmbientColor`. Both colours are needed: the ambient light a face shows is the material's `AmbientColor` times the world's ambient colour, and a face that no light reaches stays black without it.
6. Read the entity, still in `Initialize`: `new Entity { Name = "cube" }`, a `StaticModelComponent` that takes the model, the component set as the entity's `RootComponent`, then its `Position` and `Scale`. The root component places the entity in the world; `world.AddEntity(cubeEntity)` queues it.
7. Read `ConfigureSceneLighting`: a second entity, `sun`, whose root component is a `LightComponent` of type `Directional`, turned by `LocalOrientation`. The method also sets the ambient colour and intensity of `world.EnvironmentSettings` and calls `MarkDirty()`.
8. Read `CreateCamera` and `InitializeCamera`: a third entity, `camera`, whose root component is a `PerspectiveCameraComponent`, with an `OrbitCameraComponent` in its component list and the engine script `ScriptArcBallCamera` as gameplay proxy (`SetGameplayProxy`); `InitializeCamera` then places it with `DemoCameraFraming.Frame`. Read `Update`: every frame the demo adds `SpinSpeed` times the elapsed seconds to an angle and writes it as the `Orientation` of the cube's component.
9. Optional, to see the code act: change `SpinSpeed` (radians per second) at the top of the class, rebuild with `dotnet build CasaEngine.Demos/CasaEngine.Demos.csproj`, and run step 1 again. The cube turns faster or slower. Not replayed: it needs a rebuild of `CasaEngine.Demos`, which was not allowed while this tutorial was checked.

Replay: step 1 was run with the two screenshot variables of [Verification method](#verification-method) added to the command, so the window closed itself after the screenshot instead of staying open, and the window title was not read on screen (it comes from `DemosGame.ChangeDemo`), and the mouse orbit of the camera was not tried. Steps 2 to 8 are reading steps, checked against the file at `Verified against`; step 2 was checked on three screenshots (see [Verification method](#verification-method)). Step 9: not replayed.

## Editor actions

Not applicable: this scene is built in code and the tutorial does not open the editor. The editor shows the same entities and components in a world; the tool for the asset form of an entity is [world-and-entities-editor.md](../editor/world-and-entities-editor.md).

## Required C#

All excerpts come from `CasaEngine.Demos/Demos/HelloWorldDemo.cs`, which compiles in `CasaEngine.Demos` (built before the replay). The usings of the file are `System.Collections.Generic`, `CasaEngine.Engine.Primitives.ThreeD`, `CasaEngine.Framework.Application`, `CasaEngine.Framework.Rendering.Models`, `CasaEngine.Framework.Scene.Entities`, `CasaEngine.Framework.Scene.Entities.Components`, `CasaEngine.Framework.Scene.World`, `CasaEngine.Framework.Scripting` and `Microsoft.Xna.Framework`.

The mesh, its material and the entity (`Initialize`):

```csharp
World world = game.GameManager.CurrentWorld;

StaticModel cubeModel = StaticModel.CreateFromPrimitive(new BoxPrimitive());
cubeModel.Meshes[0].Initialize(game.GraphicsDevice);

cubeModel.Meshes[0].Material = new LitDiffuseMaterial
{
    DiffuseColor = new Color(230, 140, 60),
    AmbientColor = new Vector3(0.9f, 0.55f, 0.24f),
};

var cubeEntity = new Entity { Name = "cube" };
_cube = new StaticModelComponent { StaticModel = cubeModel };
cubeEntity.RootComponent = _cube;
_cube.Position = new Vector3(0f, 1f, 0f);
_cube.Scale = new Vector3(2f);

world.AddEntity(cubeEntity);
```

The light (`ConfigureSceneLighting`):

```csharp
var lightEntity = new Entity { Name = "sun" };
lightEntity.RootComponent = new LightComponent
{
    Type = LightType.Directional,
    LocalOrientation = Quaternion.CreateFromYawPitchRoll(MathHelper.ToRadians(25f), MathHelper.ToRadians(-40f), 0f),
    Color = Color.White,
    SpecularColor = Color.White,
    Intensity = 1f,
};

world.AddEntity(lightEntity);

world.EnvironmentSettings.AmbientColor = new Vector3(0.35f, 0.35f, 0.4f);
world.EnvironmentSettings.AmbientIntensity = 1f;
world.EnvironmentSettings.MarkDirty();
```

The camera (`CreateCamera`, `InitializeCamera`):

```csharp
var cameraEntity = new Entity { Name = "camera" };
var camera = new PerspectiveCameraComponent();
cameraEntity.RootComponent = camera;
cameraEntity.AddComponent(new OrbitCameraComponent());
cameraEntity.SetGameplayProxy(new ScriptArcBallCamera());
cameraEntity.Initialize();
game.GameManager.CurrentWorld.AddEntity(cameraEntity);

return camera;

// InitializeCamera:
DemoCameraFraming.Frame(camera, new Vector3(5f, 4f, 7f), new Vector3(0f, 1f, 0f));
```

The turning (`Update`):

```csharp
_angle += SpinSpeed * (float)gameTime.ElapsedGameTime.TotalSeconds;
_cube.Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, _angle);
```

Where a component hangs in the entity matters. The root component is the one set with `RootComponent`; other components go in the entity's component list with `AddComponent`. The `Position`, `Orientation` and `Scale` of a component under a rotated or scaled parent do not give the composed values: the demo avoids the case, because its cube is a root component with no parent. See [the review](../audits/retrodoc-review-world-and-entities.md), defects D1, D2 and D3.

## Expected result

An orange cube on a blue background, 1024 by 768 in the screenshots below (the size of the demo window), seen from above and to the side. It turns around the vertical axis at about 0.8 radian per second, so a full turn takes about 8 seconds. Its faces are lit from the upper right, behind the camera: the face turned to the light is bright orange, the others are darker. With the mouse, the camera orbits the cube; the scene itself does not change ("The camera is an entity too" in the demo's highlights).

## Verification method

The cube turns: take two screenshots a little apart and compare the orientation of the cube. The demo takes one itself, with two variables (`DemosGame`, `ResolveAutomationScreenshotPath` and `ResolveAutomationScreenshotDelay`):

```bash
cd CasaEngine.Demos/bin/Debug/net9.0-windows
CASAENGINE_START_DEMO="Hello world" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/hello.png CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=3000 ./CasaEngine.Demos.exe
```

The demo writes the PNG at the given path, then closes. On replay, with delays of 3000, 5000 and 4000 ms, the three PNGs were different files; the 3000 and 5000 ms views were almost the same (the cube turns by 1.6 radian in 2 seconds, close to a quarter turn, which a cube shows as the same shape), and the 4000 ms view shows another face to the camera.

## Screenshots

![The Hello world demo: an orange cube, lit from the upper right, over a blue background](../images/tutorials/world-and-entities-hello-world.png)

The file `docs/images/tutorials/world-and-entities-hello-world.png` is the 3000 ms capture of the command above: an orange cube seen from above, a bright front face, a dark left face and a slightly darker top face, centred in a 1024 by 768 blue window. Replaying the row of `docs/images/README.md` takes it again, with a different angle of the cube each time.

## Links

- Engine guide: [world-and-entities.md](../engine/world-and-entities.md), [entity-component-lifecycle.md](../engine/entity-component-lifecycle.md), [light-component.md](../engine/light-component.md), [perspective-camera-component.md](../engine/perspective-camera-component.md)
- Architecture: [world-and-entities.md](../architecture/world-and-entities.md)
- Editor guide: [world-and-entities-editor.md](../editor/world-and-entities-editor.md)
- The demo: `CasaEngine.Demos/Demos/HelloWorldDemo.cs`; the demos app: [demos-main-menu.md](../engine/demos-main-menu.md)
