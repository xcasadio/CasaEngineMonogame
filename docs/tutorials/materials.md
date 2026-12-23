# Materials: read the material demo

> **Status:** Implemented
> **Verified against:** `de39d5746`
> **Verification:** code, build, demo, manual check missing
> **Summary:** Run `MaterialDemo` ("Material system demo") from a temporary copy of the built `CasaEngine.Demos` output, take a capture of its ring of 13 objects (12 are told apart on the capture of this replay), and tie each object you see to the lines of the demo that build its material.
> **Code:** `CasaEngine.Demos/Demos/MaterialDemo.cs`, `CasaEngine.Demos/Demos/MaterialDemo.Procedural.cs`, `CasaEngine.Demos/DemosGame.cs` (`ResolveStartupDemoIndex`, `ResolveAutomationScreenshotPath`), `CasaEngine.Demos/Content/demos-input.buttonsMapping`, `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs`, `CasaEngine/Framework/Materials/Runtime/MaterialInstancePropertyBlockMapper.cs`

## Final objective

You have the Material system demo running, a picture of it, and a table that links the objects of the picture to the code that gives them their look: a lit colour, a texture, a per-instance tint, a normal map or a reflection. The demo also builds a cutout panel and a transparent cube; the table gives their code, but the capture of this replay shows neither effect (see "Expected result", D24).

## Difficulty

Beginner, about 10 minutes.

## Prerequisites

- The repository, with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- `CasaEngine.Demos` built: `dotnet build CasaEngine.MonoGame.sln` builds it. The output folder used here is `CasaEngine.Demos/bin/Debug/net9.0-windows`. This replay did not build: the folder already existed (see "Ordered steps").
- A POSIX shell for the copy, and a way to set three environment variables for one process.
- No other tutorial is needed. The vocabulary (definition, asset, property, override) is in the [materials workflow](../engine/materials-workflow.md).

## Starting project or scene

No project: the demo builds its world and its materials in code, and loads no `.material` file (`MaterialDemo.Initialize`). It runs on the editor project of the demos, `CasaEngine.Demos/Content/DemosGame.json`, which `DemosGame` reads from the current directory (`Path.Combine(Environment.CurrentDirectory, "Content", "DemosGame.json")`). So the executable must be started from its own folder.

Work on a copy of the output folder, outside the repository, so that the build output stays as it is. In a POSIX shell, from the repository root (`<copy>` is the folder that receives the copy):

```bash
mkdir -p <copy>
cp -r CasaEngine.Demos/bin/Debug/net9.0-windows <copy>/demos
```

## Ordered steps

1. Start the demo from the copy, from the folder of the copy, with the three variables set:

   ```bash
   cd <copy>/demos
   CASAENGINE_START_DEMO="Material system demo" \
   CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/material-demo.png \
   CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=5000 \
   ./CasaEngine.Demos.exe
   ```

   `CASAENGINE_START_DEMO` takes the exact title of the demo, an index, or a part of the title (`ResolveStartupDemoIndex`); the title is the `Title` of `MaterialDemo`, "Material system demo". Without it the game opens on its main screen. With the two capture variables the demo writes the picture after 5 seconds and closes by itself; without them it runs until you close the window.
2. Look at the window or at the picture (see "Expected result"). The camera looks down at a sandy square from the front, over a sky gradient. The code puts thirteen objects on a ring of radius 6 around the middle, plus the ground; the capture of this replay lets you tell apart twelve (see "Expected result").
3. Match each object to the code with the table below.
4. Open `CasaEngine.Demos/Demos/MaterialDemo.cs` and read `Initialize`, from the first `MaterialCompiler` line to the last `SpawnStaticModel` call, then `ApplyTints`.
5. Optional: with the window focused, press `T`. The two spheres change colour, from blue and green to orange-red and cyan, then yellow and magenta, then back (`Update`, `TintCycles`).

| Object in the picture | Where | Built in `MaterialDemo.Initialize` as |
|---|---|---|
| Red cube | back, centre | `redMat`: a `LitDiffuseMaterial` with `DiffuseColor` (200, 50, 50), specular colour 0.8, power 32. |
| Checker cube | back, right of the red one | `whiteMat`: white `DiffuseColor`, procedural checker texture as `BasColor` (`CreateCheckerTexture`). |
| Blue sphere, green sphere | far right | `sphereMat`: one material compiled once from a `MaterialAsset` (`"lit-diffuse"`) with `diffuse_color`, `specular_color` and `specular_power` set; each sphere gets its own colour through a `MaterialPropertyBlock` filled by `ApplyTints`. |
| Large box with a pattern | front, centre right | `normalMapMat`: checker texture plus a generated wave normal map (`CreateWaveNormalMap`) on a mesh with tangents (`useTangents: true`). |
| Grey-green boxes | front left and left | `ambientOnlyMat` (strong `ambient_color`) and `namedOpaqueMat` (a `LitDiffuseMaterial` whose queue comes from `NeutralLegacyMaterialImportProfile.Interpret`). |
| Tan box | back left | `emissiveOnlyMat`: `emissive_color` (0.35, 0.22, 0.08) added to the lit colour. |
| White sphere | front, left of the centre | `reflectiveMat`: `UseSceneReflectionCube`, specular colour 1, power 96, with the reflection cube of `StudioSky` set on the world. |

The placement of each object comes from `GetDemoRingPosition(index, 13, height)`: the index runs around the ring from the back of the scene, to the right, and back. The table matches the picture by that position, not by a label, because the demo draws none (see "Expected result").

The other objects of the demo, which the table does not match with certainty on the capture, with what the code builds for them:

| Object (ring index) | Built in `MaterialDemo.Initialize` as |
|---|---|
| Alpha-test panel (4) | `alphaTestMat`: a `lit-diffuse` asset on the `AlphaTest` queue, `alpha_cutoff` 0.5, with a procedural texture (`CreateAlphaCutoutTexture`) that is a green disc with a soft edge on a transparent background. A plane of 2.3 by 2.3, rotated 90 degrees in pitch, with no rasterizer state set. |
| Glass cube (5) | `glassMat`: an `UnlitTextureMaterial`, tint (200, 230, 255, 160), `Alpha` 0.55, `IsTransparent`, `Transparent` queue, `BlendState.AlphaBlend`. |
| Box with an explicit reflection (10) | `explicitReflectionMat`: `UseSceneReflectionCube` taken from `NeutralLegacyMaterialImportProfile.Interpret`, specular colour 0.9, power 72. |
| Plane of imported hints (11) | `sharedImportedPresentationMat`: the same disc texture as the alpha-test panel, with queue, cutoff and rasterizer state taken from `LegacyImportedMaterialPresentationResolver.Resolve`. |

Replay of the steps: 1 and 2 were replayed, on a fresh copy of the built output (a folder that existed already; no build was run, as the task forbids a build that other agents could disturb). The command of step 1 was not typed in a POSIX shell: PowerShell started the same executable with the same three variables set for the process and the copy as working directory (`Start-Process -WorkingDirectory`). The process exited by itself, with code 0, and wrote the picture. Steps 3 and 4 were done by reading the picture and `MaterialDemo.cs`. Not replayed: step 5, the `T` key: a key sent to a window reaches whichever window has the focus on a shared machine, so it was not tried.

## Editor actions

Not applicable: the demo loads no `.material` and the tutorial uses no editor; the editor tool that edits the same properties of a `.material` is in [materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md).

## Required C#

Nothing to write. The code to read is in the demo; these are two excerpts of it, copied unchanged from `MaterialDemo.Initialize` and `MaterialDemo.ApplyTints`.

The shared sphere material: an authoring asset, compiled once into a runtime material (`MaterialDemo.cs`, `Initialize`):

```csharp
_sphereMaterialAsset = new MaterialAsset("lit-diffuse")
{
    Name = "LitSphereBase",
};
_sphereMaterialAsset.SetPropertyValue("diffuse_color", MaterialValue.FromColor(Color.White));
_sphereMaterialAsset.SetPropertyValue("specular_color", MaterialValue.FromVector3(new Vector3(1.0f)));
_sphereMaterialAsset.SetPropertyValue("specular_power", MaterialValue.FromFloat(64f));
var sphereMat = (LitDiffuseMaterial)materialCompiler.CompileRuntimeMaterial(_sphereMaterialAsset, game.AssetContentManager);
```

The per-instance tint: a `MaterialInstanceData` carries one override, and the mapper writes it into the property block of each sphere (`MaterialDemo.cs`, `ApplyTints`):

```csharp
var (a, b) = TintCycles[_tintIndex];

_sphereInstanceDataA.SetPropertyOverride("diffuse_color", MaterialValue.FromColor(a));
_sphereInstanceDataB.SetPropertyOverride("diffuse_color", MaterialValue.FromColor(b));

MaterialInstancePropertyBlockMapper.Apply(_propBlockA, _sphereMaterialAsset, _sphereInstanceDataA);
MaterialInstancePropertyBlockMapper.Apply(_propBlockB, _sphereMaterialAsset, _sphereInstanceDataB);
```

Both excerpts are part of the demo project, built with the solution. The key that runs `ApplyTints` is the action `Material.Tint`, bound to `T` on the keyboard and to the button A of the first game pad in `CasaEngine.Demos/Content/demos-input.buttonsMapping`.

## Expected result

The capture of the replay, 1024 by 768 pixels, five seconds after the start:

![The material demo: a sandy ground under a sky gradient; a red cube, a checker cube, a blue and a green sphere at the back; a large patterned box in front; two grey boxes and a tan box on the left; several flat white objects](../images/tutorials/materials-material-demo.png)

What the picture shows, read as it is:

- The red cube, the checker cube, the blue and the green spheres, the large patterned box, the two grey-green boxes and the tan box are where the table puts them, with the look the code gives them. The sphere colours are the first pair of `TintCycles`, `CornflowerBlue` and `LimeGreen`.
- Three objects are flat white in this capture: the sphere in front, a block at the right and a square at the back left. By position they would be the reflection sphere, one object of the right side of the ring (indices 4 and 5, the alpha-test panel and the glass cube, are both on that side, so the capture does not say which) and the box with the explicit reflection. The code explains the white sphere and the white box: the scene reflection is added with a weight of 1 (`LitDiffuseMaterial`, `LitForward.fx`), multiplied by a specular colour of 1.0 or 0.9, on a diffuse colour that is almost white; the sum is expected to saturate towards white. The exact values were not computed. The two tinted spheres of the demo (`sphereMat`) have no reflection.
- At the left, a small olive shape is the plane of imported hints: it uses the same disc texture as the alpha-test panel, and its cutout is visible there.
- Limitation (D24, [the review](../audits/retrodoc-review-materials-and-shaders.md)): on this capture the green disc of the alpha-test panel (a plane of 2.3 on the right of the ring) is not visible, nor is the translucent glass cube; only one white block is on the right. The cause is not established, from one run. Do not expect to see a cutout or a transparency on these two objects.
- The texts that the demo itself shows (`MaterialDemo.Description`, `MaterialDemo.Highlights`) do not match its code (D25, [the review](../audits/retrodoc-review-materials-and-shaders.md)): they speak of "a row of spheres and panels" while the demo builds a ring of 13 objects, of "cutout and transparent panels" while the transparent object is a cube, and of a reflection "on the glossy spheres" while only the reflection sphere has one.
- No label names the objects, and no text is drawn over the scene. `DemosGame` has a debug overlay behind `CASAENGINE_SHOW_DEBUG_OVERLAY`; the variable was not set.

## Verification method

- Compare the window with the picture above.
- To check the per-instance tint (step 5, not replayed): the two spheres must take different colours at each press of `T`, and the red cube, which has its own material, must not change. The spheres share `sphereMat`, so the change comes from the property blocks and not from the material.
- To check that the demo ran from the copy and not from the build folder: the capture file exists at `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, written by the process started in `<copy>/demos`.

## Screenshots

`materials-material-demo.png` is a real capture, taken by the demo itself from the environment variables of step 1: replaying the row of [../images/README.md](../images/README.md) takes it again. Only one run was captured; a second run was not compared with it. No picture was taken after a press of `T`.

## Links

- Editor guide: [materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md)
- Architecture: [materials-and-shaders.md](../architecture/materials-and-shaders.md)
- Engine guides: [materials-and-shaders.md](../engine/materials-and-shaders.md), [materials-workflow.md](../engine/materials-workflow.md) (the demo's own documentation path), [materials-sources-of-truth.md](../engine/materials-sources-of-truth.md)
- Review of the system: [retrodoc-review-materials-and-shaders.md](../audits/retrodoc-review-materials-and-shaders.md). D24 and D25 concern what the capture and the demo's own texts show (see "Expected result"); no defect changes a step. D1 and D2 (allocations and log of the per-draw shader lookup) concern the draw path that every object of the picture goes through.
- Demo source: `CasaEngine.Demos/Demos/MaterialDemo.cs`, `MaterialDemo.Procedural.cs`
