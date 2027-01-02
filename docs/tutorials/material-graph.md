# Build an energy shield material graph

> **Status:** Implemented
> **Verified against:** `6bb9736ca`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** Build a transparent, animated shield as a material graph, save it, correct an error, undo, make three materials of the generated type and publish the project.
> **Code:** `CasaEngine.Editor/Controls/MaterialGraphPanel.cs`, `CasaEngine.Editor/Controls/MaterialGraphInspector.cs`, `CasaEngine.EditorServices/MaterialGraphs/MaterialGraphBuild.cs`, `CasaEngine.EditorServices/MaterialGraphs/MaterialGraphFiles.cs`, `Projects/MaterialGraphSample`

## Final objective

An `EnergyShield.materialgraph` that draws moving blue patches with a bright rim, three materials of the type it generates (red, gold, green), and a published copy of the project that holds the compiled effect and not the graph.

## Difficulty

Intermediate, about 30 minutes.

## Prerequisites

- Windows, the .NET 9 SDK, and both solutions built: `dotnet build CasaEngine.MonoGame.sln` and `dotnet build CasaEngine.Editor.MonoGame.sln`.
- The publishing tool: `dotnet build Tools/CasaEngine.Publish/CasaEngine.Publish.csproj`.
- No earlier tutorial. [materials.md](materials.md) explains what a material is.

## Starting project or scene

Copy `Projects/MaterialGraphSample` to a folder outside the repository and open the copy:

```
dotnet CasaEngine.Editor.dll --project <copy>/MaterialGraphSample.json
```

The sample already holds a `Shield` graph. Leave it: you build your own, `EnergyShield`, and can compare the two.

## Ordered steps

1. In the Content Browser, right-click the `Materials` folder and pick `Create Material Graph`, then give the file the name `EnergyShield`. Not replayed as written: the graph was created with the remote command `material_graph.create` (`{"name":"EnergyShield","folder":"Materials"}`), which needs the editor started with `--remote`.
2. Double-click `EnergyShield.materialgraph`. The graph holds the `Surface` node only.
3. Turn the mouse wheel down four notches to see more of the graph, and drag the `Surface` node to the lower right.
4. Add sixteen nodes: right-click an empty place and pick the entry. Keep them apart, since a right-click on a node opens the menu of the node.

   | Entry | Count | Role in this tutorial |
   |---|---|---|
   | `Settings / Color` | 1 | the colour of the shield |
   | `Settings / Number` | 2 | `Edge width`, `Flow speed` |
   | `Inputs / Fresnel` | 1 | the rim |
   | `Patterns / Panner` | 2 | slow and fast scroll |
   | `Patterns / Noise` | 2 | slow and fast noise |
   | `Math / Multiply` | 3 | `speed`, `glow`, `tone` |
   | `Math / Lerp` | 2 | `mix`, `base` |
   | `Math / Smoothstep` | 1 | `cells` |
   | `Math / Add` | 1 | `energy` |
   | `Math / Saturate` | 1 | `clamped` |

5. Select each node and set these rows in the Inspector. Type a value, then press Enter.

   | Node | Row | Value |
   |---|---|---|
   | `Color` | `Name` | `Shield color` |
   | `Color` | `Default` | a blue; click the swatch, pick it, press Enter (the replay picked `#4099FAFF`) |
   | first `Number` | `Name`, `Default`, `Minimum`, `Maximum` | `Edge width`, `3`, `0.5`, `8` |
   | second `Number` | `Name`, `Default`, `Minimum`, `Maximum` | `Flow speed`, `0.15`, `0`, `2` |
   | slow `Noise` | `Scale` | `6` |
   | fast `Noise` | `Scale` | `11` |
   | `speed` | `B` | `-1.7` |
   | `base` | `A` | `0.25` |
   | `cells` | `Min`, `Max` | `0.45`, `0.7` |

6. Drag from each output port to the input port.

   | From | To |
   |---|---|
   | `Flow speed` | slow `Panner` › `Speed` |
   | `Flow speed` | `speed` › `A` |
   | `speed` | fast `Panner` › `Speed` |
   | slow `Panner` › `UV` | slow `Noise` › `UV` |
   | fast `Panner` › `UV` | fast `Noise` › `UV` |
   | slow `Noise` | `mix` › `A` |
   | fast `Noise` | `mix` › `B` |
   | `mix` | `cells` › `Value` |
   | `Edge width` | `Fresnel` › `Power` |
   | `cells` | `energy` › `A` |
   | `Fresnel` | `energy` › `B` |
   | `energy` | `clamped` › `Value` |
   | `clamped` | `base` › `T` |
   | `base` | `tone` › `A` |
   | `Shield color` | `tone` › `B` |
   | `Fresnel` | `glow` › `A` |
   | `Shield color` | `glow` › `B` |
   | `tone` | `Surface` › `Color` |
   | `glow` | `Surface` › `Emissive` |
   | `clamped` | `Surface` › `Opacity` |

7. Click an empty place, so that the Inspector shows the surface, and set `Surface` to `Transparent`.
8. Press Ctrl+S. The editor writes the graph, then `EnergyShield.fx` and `EnergyShield.matdef` next to it.
9. Make an error: select `Edge width` and set `Default` to `20`. The node is bordered in red and the line under the graph reads `Error: Edge width: The default is outside the bounds.` Set it back to `3`.
10. Clear `Auto apply`, set `Surface` to `Opaque`: the preview does not change. Press `Apply`: it does. Set `Surface` to `Transparent` again, press `Apply`, and check `Auto apply`.
11. In the shape list of the toolbar, pick `Plane`, then `Sphere` again.
12. Click an empty place of the graph and press Ctrl+Z until only the `Surface` node is left, then Ctrl+Y until the graph is back. The history keeps 100 steps. Press Ctrl+S.
13. Right-click `EnergyShield.matdef` and pick `Create Material`, three times, and set the parameters of each material, then save it. Not replayed as written: the materials were created, edited and saved with the remote commands `material.create` (`definition` = `Materials/EnergyShield.matdef`), `material.set_property` and `material.save`.

    | Material | `Shield color` | `Edge width` | `Flow speed` |
    |---|---|---|---|
    | `ThinRed` | 255, 70, 60 | 6 | 0.15 |
    | `WideGold` | 255, 190, 60 | 1.5 | 0.15 |
    | `FastGreen` | 80, 230, 120 | 3 | 0.8 |

14. Publish the copy. The replay used the command line, without running the game:

    ```
    dotnet casa-publish.dll <copy>/MaterialGraphSample.json <output> --no-run --engine <repository>
    ```

    `File > Publish Game…` was not replayed.

Replayed by another means: steps 1 and 13 by remote commands, step 14 by the command line. The clicks, drags, keys and typed values of steps 3 to 12 were sent with the remote command `input.replay`. The menus of the Content Browser and of the menu bar do not open through it.

## Editor actions

Add, wire, edit, apply, save, undo and redo a graph: [material-graph-editor.md](../editor/material-graph-editor.md). Create and edit a material of a project type: [materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md).

## Required C#

Not applicable: a material graph needs no code.

## Expected result

![The finished graph and its shield](../images/tutorials/material-graph-shield.png)

The saved graph: `Added instructions: 123`, no texture, three settings, and the shield on the sphere.

![The error of step 9](../images/tutorials/material-graph-error.png)

![The gold material](../images/tutorials/material-graph-variant.png)

## Verification method

- The toolbar of the graph reads `Settings: 3`, and no line appears under the graph.
- Each material shows the parameters `Shield color`, `Edge width` and `Flow speed`, and the line `Set by the type: surface Transparent, one-sided`.
- The published folder holds `Game/Materials/EnergyShield.mgfxc`, `EnergyShield.matdef` and the three materials, and no `.materialgraph` file.

## Screenshots

The three images above; their lines are in [../images/README.md](../images/README.md).

## Links

- [material-graphs.md](../engine/material-graphs.md), [material-definitions.md](../engine/material-definitions.md)
- [material-graph-editor.md](../editor/material-graph-editor.md)
- `Projects/MaterialGraphSample`
- [ADR-0659](../decisions/0659-a-material-graph-fills-an-engine-template.md)
