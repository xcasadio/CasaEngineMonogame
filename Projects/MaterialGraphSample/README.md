# MaterialGraphSample

Materials declared without C# code. `Materials/Bands.matdef` declares a material type, `Effects/Bands.fx` is its effect, written by hand, and three `.material` files set it differently. `MaterialWorld` shows them on three boxes.

| File | Content |
|---|---|
| `Effects/Bands.fx` | Coloured bands that climb the surface, animated by `MaterialTime`. |
| `Materials/Bands.matdef` | The type: a transparent surface with three settings. |
| `Materials/BlueBands.material` | The defaults of the type. |
| `Materials/OrangeBands.material`, `Materials/GreenBands.material` | Other color, band count and speed. |

Open the project in the editor: the effect is compiled into `.cache/effects/`, and **Create Material** on `Bands.matdef` makes a new material of the type. The time of a world does not advance in the editor outside Play, so the bands move in Play and in the material preview only.

A material of a project type casts the solid shadow of its model and fills the scene depth. These materials have `cast_shadows` set to `false`, because their surface lets the scene through.

## Material graphs

`GraphWorld` shows three energy shields and a dissolve. Their effects come from graphs: nothing of them is written by hand.

| File | Content |
|---|---|
| `Materials/Shield.materialgraph` | An energy shield: a bright rim, two drifting noises and three settings. |
| `Materials/Shield.fx`, `Materials/Shield.matdef` | Generated from the graph. |
| `Materials/ShieldBlue.material`, `ShieldRed.material`, `ShieldGold.material` | Three materials that share one effect. |
| `Materials/Dissolve.materialgraph` | A dissolve with a glowing edge: holes that open with a setting, drawn on both faces. |
| `Materials/Dissolve.fx`, `Materials/Dissolve.matdef`, `Materials/Dissolve.material` | Its generated files and its material. |

Open a `.materialgraph` file in the editor to see and change its graph: [material-graph-editor.md](../../docs/editor/material-graph-editor.md), and [the tutorial](../../docs/tutorials/material-graph.md) builds an energy shield like `Shield`. Comments in `Shield.materialgraph` name the nodes that share a title. Saving a graph writes its generated files again. The files of this sample are written by the test `TheGeneratedFiles_AreTheOnesOfTheirGraph` with `CASAENGINE_UPDATE_SAMPLE=1`, from the graphs of the tests.

**Shadows.** A material graph has no shadow of its own yet: a masked or transparent surface would cast the solid shadow of its model, holes included. The materials of this sample have `cast_shadows` set to `false`.

See [material-definitions.md](../../docs/engine/material-definitions.md).
